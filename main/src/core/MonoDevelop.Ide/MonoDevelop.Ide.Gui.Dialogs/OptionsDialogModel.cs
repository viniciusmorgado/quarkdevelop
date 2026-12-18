//
// OptionsDialogModel.cs
//
// Copyright (c) 2026 MonoDevelop contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.

using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Addins;
using MonoDevelop.Components;
using MonoDevelop.Core;
using MonoDevelop.Ide.Extensions;

namespace MonoDevelop.Ide.Gui.Dialogs
{
	sealed class OptionsPanelInstance
	{
		public OptionsPanelInstance (OptionsPanelNode node, IOptionsPanel panel)
		{
			Node = node;
			Panel = panel;
		}

		public OptionsPanelNode Node { get; }

		public IOptionsPanel Panel { get; }

		public Control Widget { get; set; }

		public bool HasWidget => Widget != null;
	}

	sealed class OptionsPage
	{
		public OptionsPage (OptionsDialogSection section, OptionsPage parent)
		{
			Section = section;
			Parent = parent;
		}

		public OptionsDialogSection Section { get; }

		public OptionsPage Parent { get; }

		public string Id => Section.Id;

		public string Label => Section.Label;

		public List<OptionsPage> Children { get; } = new List<OptionsPage> ();

		public List<OptionsPanelInstance> Panels { get; } = new List<OptionsPanelInstance> ();

		public bool IsEmpty => Panels.Count == 0 && Children.Count == 0;
	}

	sealed class OptionsDialogModel : IOptionsDialog, IDisposable
	{
		readonly List<OptionsPage> roots = new List<OptionsPage> ();

		public OptionsDialogModel (string extensionPath, object dataObject)
			: this (AddinManager.AddinEngine, extensionPath, dataObject)
		{
		}

		public OptionsDialogModel (ExtensionContext extensionContext, string extensionPath, object dataObject)
		{
			ExtensionContext = extensionContext;
			ExtensionPath = extensionPath;
			DataObject = dataObject;
			foreach (var section in extensionContext.GetExtensionNodes (extensionPath).OfType<OptionsDialogSection> ())
				AddPage (section, null, roots);
		}

		public OptionsDialogModel (IEnumerable<OptionsDialogSection> sections, object dataObject)
		{
			DataObject = dataObject;
			foreach (var section in sections)
				AddPage (section, null, roots);
		}

		public event EventHandler<OptionsPage> PageSelected;

		public string ExtensionPath { get; }

		public object DataObject { get; }

		public ExtensionContext ExtensionContext { get; }

		public HashSet<object> ModifiedObjects { get; } = new HashSet<object> ();

		public IReadOnlyList<OptionsPage> Roots => roots;

		public IEnumerable<OptionsPage> AllPages => roots.SelectMany (Flatten);

		public OptionsPage SelectedPage { get; private set; }

		string LastPanelKey => (ExtensionPath ?? "") + "-lastPanel";

		static IEnumerable<OptionsPage> Flatten (OptionsPage page) => new[] { page }.Concat (page.Children.SelectMany (Flatten));

		void AddPage (OptionsDialogSection section, OptionsPage parent, List<OptionsPage> siblings)
		{
			var page = new OptionsPage (section, parent);
			if (!section.CustomNode) {
				foreach (var child in section.ChildNodes.OfType<OptionsDialogSection> ())
					AddPage (child, page, page.Children);
			}
			foreach (var node in PanelNodes (section))
				AddPanel (page, node);
			if (!page.IsEmpty)
				siblings.Add (page);
			else
				DisposePanels (page);
		}

		static List<OptionsPanelNode> PanelNodes (OptionsDialogSection section)
		{
			var nodes = new List<OptionsPanelNode> ();
			if (!string.IsNullOrEmpty (section.TypeName) || section.CustomNode)
				nodes.Add (section);
			if (!section.CustomNode)
				nodes.AddRange (section.ChildNodes.OfType<OptionsPanelNode> ().Where (node => node is not OptionsDialogSection));
			foreach (var node in nodes.ToArray ()) {
				if (string.IsNullOrEmpty (node.Replaces))
					continue;
				if (!nodes.Exists (n => n.Id == node.Replaces))
					continue;
				nodes.Remove (node);
				nodes[nodes.FindIndex (n => n.Id == node.Replaces)] = node;
			}
			return nodes;
		}

		void AddPanel (OptionsPage page, OptionsPanelNode node)
		{
			IOptionsPanel panel;
			try {
				panel = node.CreatePanel ();
			} catch (Exception e) {
				LoggingService.LogInternalError ("Error while creating options panel: " + node.Id, e);
				return;
			}
			if (panel == null)
				return;
			panel.Initialize (this, DataObject);
			if (panel.IsVisible ())
				page.Panels.Add (new OptionsPanelInstance (node, panel));
			else
				(panel as IDisposable)?.Dispose ();
		}

		public Control GetWidget (OptionsPanelInstance instance)
		{
			if (instance.Widget == null) {
				try {
					instance.Widget = instance.Panel.CreatePanelWidget ();
				} catch (Exception e) {
					LoggingService.LogInternalError ("Error while creating panel widget for: " + instance.Node.Id, e);
				}
			}
			return instance.Widget;
		}

		public OptionsPage FindPage (string id) => AllPages.FirstOrDefault (page => page.Id == id);

		public OptionsPage DefaultPage ()
		{
			var last = ExtensionPath == null ? null : PropertyService.Get<string> (LastPanelKey);
			return (string.IsNullOrEmpty (last) ? null : FindPage (last))
				?? AllPages.FirstOrDefault (page => page.Panels.Count > 0);
		}

		public void Select (OptionsPage page)
		{
			if (page == null || page == SelectedPage)
				return;
			SelectedPage = page;
			PageSelected?.Invoke (this, page);
		}

		public void SelectPanel (string id) => Select (FindPage (id));

		public T GetPanel<T> (string id) where T : class, IOptionsPanel
		{
			return FindPage (id)?.Panels.Select (instance => instance.Panel).OfType<T> ().FirstOrDefault ();
		}

		IEnumerable<OptionsPanelInstance> ShownPanels => AllPages.SelectMany (page => page.Panels).Where (instance => instance.HasWidget);

		public bool ValidateChanges () => ShownPanels.All (instance => instance.Panel.ValidateChanges ());

		public bool Accept ()
		{
			if (!ValidateChanges ())
				return false;
			try {
				foreach (var instance in ShownPanels)
					instance.Panel.ApplyChanges ();
			} catch (Exception e) {
				LoggingService.LogError ("Error saving options changes", e);
				MessageService.ShowError (null, GettextCatalog.GetString ("There was an error saving the changes"), null, null, false);
			}
			if (ExtensionPath != null && SelectedPage != null)
				PropertyService.Set (LastPanelKey, SelectedPage.Id);
			if (DataObject != null)
				ModifiedObjects.Add (DataObject);
			return true;
		}

		static void DisposePanels (OptionsPage page)
		{
			foreach (var instance in page.Panels)
				(instance.Panel as IDisposable)?.Dispose ();
			page.Panels.Clear ();
		}

		public void Dispose ()
		{
			foreach (var page in AllPages.ToList ())
				DisposePanels (page);
		}
	}
}
