//
// OptionsPanelTests.cs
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

using System.Collections.Generic;
using Mono.Addins;
using MonoDevelop.Components;
using MonoDevelop.Ide.Extensions;
using MonoDevelop.Projects;
using NUnit.Framework;

namespace MonoDevelop.Ide.Gui.Dialogs
{
	[TestFixture]
	public class OptionsPanelTests : IdeTestBase
	{
		[Test]
		public void ItemPanelOfASolutionUsesTheSolutionConfigurations ()
		{
			using var solution = new Solution ();
			solution.AddConfiguration ("Debug", false);
			var panel = new TestItemPanel ();

			panel.Initialize (new TestDialog (solution), solution);

			Assert.That (panel.ConfiguredSolution, Is.SameAs (solution));
			Assert.That (panel.ConfiguredSolutionItem, Is.Null);
			Assert.That (panel.ItemConfigurations, Is.EquivalentTo (solution.Configurations));
		}

		[Test]
		public void ItemPanelInAMultiConfigDialogUsesTheDialogConfigurations ()
		{
			using var solution = new Solution ();
			solution.AddConfiguration ("Debug", false);
			var dialog = new TestMultiConfigDialog (solution);
			dialog.Configurations.Add (new SolutionConfiguration ("Edited"));
			var panel = new TestItemPanel ();

			panel.Initialize (dialog, solution);

			Assert.That (panel.ItemConfigurations, Is.EquivalentTo (dialog.Configurations));
			Assert.That (panel.Dialog, Is.SameAs (dialog));
		}

		[Test]
		public void PanelNodeCreatesThePanelOfItsType ()
		{
			var node = new OptionsPanelNode (typeof (TestItemPanel));

			Assert.That (node.CreatePanel (), Is.InstanceOf<TestItemPanel> ());
		}

		sealed class TestItemPanel : ItemOptionsPanel
		{
			public IOptionsDialog Dialog => ParentDialog;

			public override Control CreatePanelWidget () => null;

			public override void ApplyChanges ()
			{
			}
		}

		class TestDialog : IOptionsDialog
		{
			public TestDialog (object dataObject) => DataObject = dataObject;

			public object DataObject { get; }

			public ExtensionContext ExtensionContext => null;

			public HashSet<object> ModifiedObjects { get; } = new HashSet<object> ();

			public T GetPanel<T> (string id) where T : class, IOptionsPanel => null;

			public void SelectPanel (string id)
			{
			}
		}

		sealed class TestMultiConfigDialog : TestDialog, IMultiConfigOptionsDialog
		{
			public TestMultiConfigDialog (object dataObject) : base (dataObject)
			{
			}

			public ItemConfigurationCollection<ItemConfiguration> Configurations { get; } = new ItemConfigurationCollection<ItemConfiguration> ();

			public string CurrentConfig { get; set; }

			public string CurrentPlatform { get; set; }
		}
	}
}
