//
// TreeDoubleClickTests.cs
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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using MonoDevelop.Ide.Gui.Components;
using MonoDevelop.Projects;
using NUnit.Framework;
using Quark.Modern.Hosting;
using Quark.Modern.Pads;
using Quark.Modern.Pads.Tree;
using TreeViewItem = Avalonia.Controls.TreeViewItem;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class TreeDoubleClickTests
	{
		static readonly List<string> activated = new List<string> ();
		static readonly Dictionary<ProjectFile, ProjectFile[]> dependents = new Dictionary<ProjectFile, ProjectFile[]> ();
		static readonly Dictionary<object, object> parents = new Dictionary<object, object> ();

		static readonly string[] OpenedSettings = { "appsettings.json" };

		static Folder project;
		static ProjectFile settings;

		[SetUp]
		public void CreateItems ()
		{
			activated.Clear ();
			dependents.Clear ();
			parents.Clear ();
			project = new Folder ("Warden.Api");
			settings = new ProjectFile ("/warden/appsettings.json");
			var development = new ProjectFile ("/warden/appsettings.Development.json");
			project.Children.Add (settings);
			dependents[settings] = new[] { development };
			parents[settings] = project;
			parents[development] = settings;
		}

		static async Task<T> WithTreeAsync<T> (Folder root, Func<Window, SolutionTreeModel, Task<T>> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new SolutionExplorerPad ();
				pad.Model.Initialize (new NodeBuilder[] { new FolderBuilder (), new FileBuilder () }, Array.Empty<TreePadOption> ());
				pad.Model.AddRoot (root);
				pad.Model.Roots[0].IsExpanded = true;
				var window = new Window { Width = 400, Height = 300, Content = pad.Control.ToAvalonia () };
				window.Show ();
				try {
					window.UpdateLayout ();
					await Task.Delay (20);
					return await action (window, pad.Model);
				} finally {
					window.Close ();
					pad.Model.Destroy ();
				}
			});
		}

		static async Task DoubleClickAsync (Window window, TreeNode node)
		{
			var item = window.GetVisualDescendants ().OfType<TreeViewItem> ().First (i => i.DataContext == node);
			var row = item.GetVisualDescendants ().OfType<Border> ().First (b => b.Name == "PART_LayoutRoot");
			var center = row.TranslatePoint (new Point (row.Bounds.Width / 2, row.Bounds.Height / 2), window).Value;
			for (var i = 0; i < 2; i++) {
				window.MouseDown (center, MouseButton.Left);
				window.MouseUp (center, MouseButton.Left);
			}
			window.UpdateLayout ();
			await Task.Delay (20);
		}

		[Test]
		public async Task DoubleClickingAFileWithNestedFilesOpensItAsync ()
		{
			var expanded = await WithTreeAsync (project, async (window, model) => {
				var node = model.FindFirst (settings);
				await DoubleClickAsync (window, node);
				return node.IsExpanded;
			});

			Assert.AreEqual (OpenedSettings, activated);
			Assert.IsFalse (expanded);
		}

		[Test]
		public async Task DoubleClickingAFolderExpandsItWithoutActivatingItAsync ()
		{
			var outer = new Folder ("src");
			outer.Children.Add (project);
			parents[project] = outer;
			var expanded = await WithTreeAsync (outer, async (window, model) => {
				var node = model.FindFirst (project);
				await DoubleClickAsync (window, node);
				return node.IsExpanded;
			});

			Assert.IsEmpty (activated);
			Assert.IsTrue (expanded);
		}

		sealed class Folder
		{
			public Folder (string name) => Name = name;

			public string Name { get; }

			public List<object> Children { get; } = new List<object> ();
		}

		sealed class FileHandler : NodeCommandHandler
		{
			public override void ActivateItem () => activated.Add (((ProjectFile)CurrentNode.DataItem).FilePath.FileName);
		}

		sealed class FolderBuilder : TypeNodeBuilder
		{
			public override Type NodeDataType => typeof (Folder);

			public override string GetNodeName (ITreeNavigator thisNode, object dataObject) => ((Folder)dataObject).Name;

			public override object GetParentObject (object dataObject) => parents.GetValueOrDefault (dataObject);

			public override void BuildNode (ITreeBuilder treeBuilder, object dataObject, NodeInfo nodeInfo) => nodeInfo.Label = ((Folder)dataObject).Name;

			public override bool HasChildNodes (ITreeBuilder builder, object dataObject) => ((Folder)dataObject).Children.Count > 0;

			public override void BuildChildNodes (ITreeBuilder treeBuilder, object dataObject) => treeBuilder.AddChildren (((Folder)dataObject).Children);
		}

		sealed class FileBuilder : TypeNodeBuilder
		{
			public override Type NodeDataType => typeof (ProjectFile);

			public override Type CommandHandlerType => typeof (FileHandler);

			public override string GetNodeName (ITreeNavigator thisNode, object dataObject) => ((ProjectFile)dataObject).FilePath.FileName;

			public override object GetParentObject (object dataObject) => parents.GetValueOrDefault (dataObject);

			public override void BuildNode (ITreeBuilder treeBuilder, object dataObject, NodeInfo nodeInfo) => nodeInfo.Label = ((ProjectFile)dataObject).FilePath.FileName;

			public override bool HasChildNodes (ITreeBuilder builder, object dataObject) => dependents.ContainsKey ((ProjectFile)dataObject);

			public override void BuildChildNodes (ITreeBuilder treeBuilder, object dataObject) => treeBuilder.AddChildren (dependents.GetValueOrDefault ((ProjectFile)dataObject) ?? Array.Empty<ProjectFile> ());
		}
	}
}
