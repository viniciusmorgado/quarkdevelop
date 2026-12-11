//
// PropertiesPad.cs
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
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Mono.Addins;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Hosting;
using MonoDevelop.Projects;

namespace Quark.Modern.Pads
{
	sealed class PropertiesPad : PadContent
	{
		const string ProvidersPath = "/MonoDevelop/DesignerSupport/PropertyProviders";

		readonly DockPanel root = new DockPanel ();
		readonly TextBlock title = new TextBlock { Classes = { "strong" }, Margin = new Thickness (12, 10, 12, 2), TextTrimming = TextTrimming.CharacterEllipsis };
		readonly TextBlock subtitle = new TextBlock { Classes = { "small", "tertiary" }, Margin = new Thickness (12, 0, 12, 8), TextTrimming = TextTrimming.CharacterEllipsis };
		readonly StackPanel rows = new StackPanel ();
		IDisposable currentDescriptor;
		SolutionExplorerPad trackedPad;

		public PropertiesPad ()
		{
			var header = new StackPanel { Children = { title, subtitle } };
			DockPanel.SetDock (header, Dock.Top);
			root.Children.Add (header);
			root.Children.Add (new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
			IdeApp.Workbench.ActiveDocumentChanged += (sender, args) => Refresh ();
			root.AttachedToVisualTree += (sender, args) => Refresh ();
			Refresh ();
		}

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public IReadOnlyList<(string Name, string Value)> Values { get; private set; } = Array.Empty<(string, string)> ();

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			window.Title = GettextCatalog.GetString ("Properties");
		}

		public override void Dispose ()
		{
			Track (null);
			currentDescriptor?.Dispose ();
			base.Dispose ();
		}

		void Track (SolutionExplorerPad pad)
		{
			if (trackedPad == pad)
				return;
			if (trackedPad != null)
				trackedPad.Model.SelectionChanged -= OnSelectionChanged;
			trackedPad = pad;
			if (trackedPad != null)
				trackedPad.Model.SelectionChanged += OnSelectionChanged;
		}

		void OnSelectionChanged (object sender, EventArgs e) => Refresh ();

		void Refresh ()
		{
			Track (SolutionExplorerPad.Current);
			var target = trackedPad?.Model.SelectedNode?.DataItem ?? (object)ActiveDocumentItem ();
			Show (target);
		}

		static ProjectFile ActiveDocumentItem ()
		{
			var document = IdeApp.Workbench.ActiveDocument;
			if (document == null)
				return null;
			return (document.Owner as Project)?.GetProjectFile (document.FileName);
		}

		void Show (object target)
		{
			currentDescriptor?.Dispose ();
			currentDescriptor = null;
			rows.Children.Clear ();
			var descriptor = DescriptorFor (target);
			currentDescriptor = descriptor as IDisposable;
			title.Text = NameOf (target);
			subtitle.Text = KindOf (target);
			var values = new List<(string, string)> ();
			if (descriptor != null) {
				var properties = TypeDescriptor.GetProperties (descriptor)
					.Cast<PropertyDescriptor> ()
					.Where (p => p.IsBrowsable)
					.GroupBy (p => string.IsNullOrEmpty (p.Category) ? GettextCatalog.GetString ("Misc") : p.Category)
					.OrderBy (g => g.Key, StringComparer.CurrentCulture);
				foreach (var category in properties) {
					rows.Children.Add (new TextBlock { Text = category.Key, Classes = { "small", "secondary", "strong" }, Margin = new Thickness (12, 10, 12, 4) });
					foreach (var property in category.OrderBy (p => p.DisplayName, StringComparer.CurrentCulture)) {
						var value = ValueOf (property, descriptor);
						values.Add ((property.DisplayName, value));
						rows.Children.Add (Row (property.DisplayName, value, property.Description));
					}
				}
			}
			if (values.Count == 0)
				rows.Children.Add (new TextBlock {
					Text = target == null ? GettextCatalog.GetString ("Select an item in the Solution Explorer to see its properties.") : GettextCatalog.GetString ("This item has no properties."),
					Classes = { "tertiary" },
					Margin = new Thickness (12, 4),
					TextWrapping = TextWrapping.Wrap,
				});
			Values = values;
		}

		static object DescriptorFor (object target)
		{
			if (target == null)
				return null;
			try {
				foreach (var provider in AddinManager.GetExtensionObjects (ProvidersPath, false)) {
					var type = provider.GetType ();
					var supports = type.GetMethod ("SupportsObject", new[] { typeof (object) });
					var create = type.GetMethod ("CreateProvider", new[] { typeof (object) });
					if (supports != null && create != null && supports.Invoke (provider, new[] { target }) is true)
						return create.Invoke (provider, new[] { target });
				}
			} catch (Exception ex) {
				LoggingService.LogError ("Could not get the properties of " + target.GetType (), ex);
			}
			return null;
		}

		static string ValueOf (PropertyDescriptor property, object descriptor)
		{
			try {
				var value = property.GetValue (descriptor);
				if (value == null)
					return "";
				var converter = property.Converter;
				if (converter != null && converter.CanConvertTo (typeof (string)))
					return converter.ConvertToString (null, CultureInfo.CurrentCulture, value) ?? "";
				return Convert.ToString (value, CultureInfo.CurrentCulture) ?? "";
			} catch (Exception ex) {
				LoggingService.LogError ("Could not read property " + property.Name, ex);
				return "";
			}
		}

		static Grid Row (string name, string value, string description)
		{
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("2*,3*"), MinHeight = 24, Margin = new Thickness (12, 0) };
			var label = new TextBlock { Text = name, Classes = { "secondary" }, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness (0, 0, 8, 0) };
			var content = new SelectableTextBlock { Text = value, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
			Grid.SetColumn (content, 1);
			grid.Children.Add (label);
			grid.Children.Add (content);
			if (!string.IsNullOrEmpty (description))
				ToolTip.SetTip (label, description);
			ToolTip.SetTip (content, value);
			return grid;
		}

		static string NameOf (object target) => target switch {
			null => GettextCatalog.GetString ("No selection"),
			ProjectFile file => file.FilePath.FileName,
			WorkspaceObject item => item.Name,
			ProjectReference reference => reference.Include,
			_ => target.ToString (),
		};

		static string KindOf (object target) => target switch {
			null => "",
			ProjectFile => GettextCatalog.GetString ("File"),
			Project => GettextCatalog.GetString ("Project"),
			Solution => GettextCatalog.GetString ("Solution"),
			ProjectReference => GettextCatalog.GetString ("Reference"),
			_ => target.GetType ().Name,
		};
	}
}
