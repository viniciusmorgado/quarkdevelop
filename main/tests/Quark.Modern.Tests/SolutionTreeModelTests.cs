//
// SolutionTreeModelTests.cs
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
using MonoDevelop.Ide.Gui.Components;
using NUnit.Framework;
using Quark.Modern.Pads.Tree;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class SolutionTreeModelTests
	{
		const string ShowHidden = "ShowHidden";

		static readonly List<string> activated = new List<string> ();
		static readonly List<string> selected = new List<string> ();

		Folder root;
		Folder sources;
		Leaf readme;
		Leaf program;

		[SetUp]
		public void CreateItems ()
		{
			activated.Clear ();
			selected.Clear ();
			root = new Folder ("Root", null);
			readme = new Leaf ("readme & notes.md", root);
			sources = new Folder ("src", root);
			program = new Leaf ("Program.cs", sources);
			_ = new Leaf ("app.cs", sources);
			_ = new Leaf (".hidden", sources);
		}

		static SolutionTreeModel CreateModel ()
		{
			var model = new SolutionTreeModel ();
			model.Initialize (new NodeBuilder[] { new FolderBuilder (), new LeafBuilder (), new LeafExtension () },
				new[] { new TreePadOption (ShowHidden, "Show hidden items", false) });
			return model;
		}

		static string Names (IEnumerable<TreeNode> nodes) => string.Join (", ", nodes.Select (node => node.IsPlaceholder ? "…" : node.Name));

		[Test]
		public void FoldersStartCollapsedWithAPlaceholderAndFillWhenExpanded ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var rootNode = model.Roots.Single ();

			Assert.AreEqual ("…", Names (rootNode.Children));
			Assert.IsFalse (rootNode.Filled);

			rootNode.IsExpanded = true;

			Assert.IsTrue (rootNode.Filled);
			Assert.AreEqual ("src, readme & notes.md", Names (rootNode.Children));
		}

		[Test]
		public void ChildrenAreSortedByNameAndHiddenItemsStayOut ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var navigator = model.GetNodeAtObject (program, true);

			Assert.IsNotNull (navigator);
			Assert.AreEqual ("app.cs, Program.cs", Names (model.FindFirst (sources).Children));
		}

		[Test]
		public void ATreeOptionRebuildsTheTreeWithTheItemsItShows ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			model.GetNodeAtObject (program, true);
			model.Roots[0].IsExpanded = true;
			model.FindFirst (sources).IsExpanded = true;

			model.Options[ShowHidden] = true;
			var sourcesNode = model.FindFirst (sources);
			model.EnsureFilled (sourcesNode);

			Assert.AreEqual (".hidden, app.cs, Program.cs", Names (sourcesNode.Children));
		}

		[Test]
		public void NodesShowTheLabelsOfTheirBuilderAndItsExtensions ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			model.Roots[0].IsExpanded = true;
			var node = model.FindFirst (readme);

			Assert.AreEqual ("readme & notes.md", node.Label);
			Assert.AreEqual ("leaf", node.SecondaryLabel);
			Assert.AreEqual ("Root", model.Roots[0].Label);
		}

		[Test]
		public void NavigatorsWalkTheTree ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var navigator = model.GetNodeAtObject (program, true);

			Assert.AreEqual ("Program.cs", navigator.NodeName);
			Assert.AreSame (sources, navigator.GetParentDataItem<Folder> (false));
			Assert.IsTrue (navigator.MoveToParent ());
			Assert.AreSame (sources, navigator.DataItem);
			Assert.IsTrue (navigator.MoveToFirstChild ());
			Assert.AreEqual ("app.cs", navigator.NodeName);
			Assert.IsTrue (navigator.MoveNext ());
			Assert.AreEqual ("Program.cs", navigator.NodeName);
			Assert.IsFalse (navigator.MoveNext ());
			Assert.IsTrue (navigator.MoveToRoot ());
			Assert.AreSame (root, navigator.DataItem);
			Assert.IsTrue (navigator.HasChild ("src", typeof (Folder)));
			Assert.IsTrue (navigator.MoveToChild ("src", typeof (Folder)));
			Assert.IsTrue (navigator.FindChild (program));
			Assert.AreSame (program, navigator.DataItem);
		}

		[Test]
		public void SelectingANodeNotifiesItsHandlerAndActivatingRunsIt ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var changes = 0;
			model.SelectionChanged += (sender, args) => changes++;
			var navigator = model.GetNodeAtObject (program, true);

			navigator.Selected = true;
			model.ActivateSelected ();

			Assert.AreSame (program, model.SelectedNode.DataItem);
			Assert.IsTrue (model.SelectedNode.IsSelected);
			Assert.AreEqual (1, changes);
			Assert.AreEqual ("Program.cs", string.Join (", ", selected));
			Assert.AreEqual ("Program.cs", string.Join (", ", activated));
			Assert.IsNotNull (model.GetDelegatedCommandTarget ());
		}

		[Test]
		public void TheTreeStateRestoresExpandedAndSelectedNodes ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			model.GetNodeAtObject (program, true).Selected = true;
			model.FindFirst (sources).IsExpanded = true;
			model.Options[ShowHidden] = true;
			var state = model.SaveTreeState ();

			model.Clear ();
			model.Options.SetSilently (ShowHidden, false);
			model.AddRoot (root);
			model.RestoreTreeState (state);

			Assert.IsTrue (model.FindFirst (sources)?.IsExpanded);
			Assert.AreSame (program, model.SelectedNode?.DataItem);
			Assert.IsTrue (model.Options[ShowHidden]);
		}

		[Test]
		public void ChangesInTheDataAppearWhenTheChildrenAreUpdated ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var navigator = (TreeNavigator)model.GetNodeAtObject (sources, true);
			model.Roots[0].IsExpanded = true;
			model.FindFirst (sources).IsExpanded = true;

			var added = new Leaf ("Added.cs", sources);
			navigator.UpdateChildren ();

			Assert.AreEqual ("Added.cs, app.cs, Program.cs", Names (model.FindFirst (sources).Children));
			Assert.IsNotNull (model.FindFirst (added));
		}

		[Test]
		public void RemovedNodesAreForgotten ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var navigator = (TreeNavigator)model.GetNodeAtObject (program, true);
			navigator.Selected = true;

			navigator.Remove ();

			Assert.IsNull (model.FindFirst (program));
			Assert.IsNull (model.SelectedNode);
			model.RemoveRoot (root);
			Assert.IsEmpty (model.Roots);
			Assert.IsNull (model.FindFirst (sources));
		}

		[Test]
		public void InsertCallbacksRunWhenTheNodeAppears ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			var seen = new List<string> ();

			model.AddNodeInsertCallback (program, navigator => seen.Add (navigator.NodeName));
			Assert.IsEmpty (seen);
			model.GetNodeAtObject (program, true);
			model.AddNodeInsertCallback (program, navigator => seen.Add ("again " + navigator.NodeName));

			Assert.AreEqual ("Program.cs, again Program.cs", string.Join (", ", seen));
		}

		[Test]
		public void UpdatingTheBuildersKeepsTheRootsAndTheirState ()
		{
			var model = CreateModel ();
			model.AddRoot (root);
			model.FindFirst (sources);
			model.GetNodeAtObject (program, true);
			model.FindFirst (sources).IsExpanded = true;

			model.UpdateBuilders (new NodeBuilder[] { new FolderBuilder (), new LeafBuilder () }, null);

			Assert.AreSame (root, model.Roots.Single ().DataItem);
			Assert.IsTrue (model.FindFirst (sources)?.IsExpanded);
			Assert.AreEqual ("", model.FindFirst (program)?.SecondaryLabel ?? "");
		}

		[Test]
		public void DestroyingTheTreeDisposesItsBuilders ()
		{
			var model = new SolutionTreeModel ();
			var builder = new FolderBuilder ();
			model.Initialize (new NodeBuilder[] { builder }, null);
			model.AddRoot (root);

			model.Destroy ();

			Assert.IsTrue (model.IsDestroyed);
			Assert.IsTrue (builder.Disposed);
			Assert.IsEmpty (model.Roots);
		}

		[TestCase ("Program.cs", "Program.cs")]
		[TestCase ("<b>Main</b> <span foreground='grey'>(2)</span>", "Main (2)")]
		[TestCase ("a &amp; b", "a & b")]
		[TestCase ("<i>x &lt; y</i>", "x < y")]
		[TestCase ("", "")]
		[TestCase (null, "")]
		public void MarkupBecomesPlainText (string markup, string plain)
		{
			Assert.AreEqual (plain, NodeText.ToPlain (markup));
		}

		[Test]
		public async Task NodesGetAnIconControlAsync ()
		{
			var kinds = await ModernTestSession.OnUiThreadAsync (() => {
				var model = CreateModel ();
				model.AddRoot (root);
				model.Roots[0].IsExpanded = true;
				return string.Join (", ", new[] { model.Roots[0], model.FindFirst (readme) }.Select (node => NodeIcons.For (node)?.GetType ().Name));
			});

			Assert.That (kinds, Does.Not.Contain ("null"));
			Assert.AreEqual (2, kinds.Split (", ").Length);
		}

		sealed class Folder
		{
			public Folder (string name, Folder parent)
			{
				Name = name;
				Parent = parent;
				parent?.Children.Add (this);
			}

			public string Name { get; }

			public Folder Parent { get; }

			public List<object> Children { get; } = new List<object> ();
		}

		sealed class Leaf
		{
			public Leaf (string name, Folder parent)
			{
				Name = name;
				Parent = parent;
				parent.Children.Add (this);
			}

			public string Name { get; }

			public Folder Parent { get; }
		}

		sealed class RecordingHandler : NodeCommandHandler
		{
			static string NameOf (object item) => item switch {
				Leaf leaf => leaf.Name,
				Folder folder => folder.Name,
				_ => "",
			};

			public override void ActivateItem () => activated.Add (NameOf (CurrentNode.DataItem));

			public override void OnItemSelected () => selected.Add (NameOf (CurrentNode.DataItem));
		}

		sealed class FolderBuilder : TypeNodeBuilder
		{
			public bool Disposed { get; private set; }

			public override Type NodeDataType => typeof (Folder);

			public override Type CommandHandlerType => typeof (RecordingHandler);

			public override string GetNodeName (ITreeNavigator thisNode, object dataObject) => ((Folder)dataObject).Name;

			public override object GetParentObject (object dataObject) => ((Folder)dataObject).Parent;

			public override void BuildNode (ITreeBuilder treeBuilder, object dataObject, NodeInfo nodeInfo) => nodeInfo.Label = "<b>" + ((Folder)dataObject).Name + "</b>";

			public override bool HasChildNodes (ITreeBuilder builder, object dataObject) => ((Folder)dataObject).Children.Count > 0;

			public override void BuildChildNodes (ITreeBuilder treeBuilder, object dataObject) => treeBuilder.AddChildren (((Folder)dataObject).Children);

			public override int GetSortIndex (ITreeNavigator node) => -100;

			public override void Dispose ()
			{
				Disposed = true;
				base.Dispose ();
			}
		}

		sealed class LeafBuilder : TypeNodeBuilder
		{
			public override Type NodeDataType => typeof (Leaf);

			public override Type CommandHandlerType => typeof (RecordingHandler);

			public override string GetNodeName (ITreeNavigator thisNode, object dataObject) => ((Leaf)dataObject).Name;

			public override object GetParentObject (object dataObject) => ((Leaf)dataObject).Parent;

			public override void BuildNode (ITreeBuilder treeBuilder, object dataObject, NodeInfo nodeInfo) => nodeInfo.Label = ((Leaf)dataObject).Name.Replace ("&", "&amp;", StringComparison.Ordinal);

			public override void GetNodeAttributes (ITreeNavigator parentNode, object dataObject, ref NodeAttributes attributes)
			{
				if (((Leaf)dataObject).Name.StartsWith ('.') && !parentNode.Options[ShowHidden])
					attributes |= NodeAttributes.Hidden;
			}
		}

		sealed class LeafExtension : NodeBuilderExtension
		{
			public override bool CanBuildNode (Type dataType) => dataType == typeof (Leaf);

			public override void BuildNode (ITreeBuilder treeBuilder, object dataObject, NodeInfo nodeInfo) => nodeInfo.SecondaryLabel = "leaf";
		}
	}
}
