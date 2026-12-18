//
// OptionsDialogModelTests.cs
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

using System.Linq;
using MonoDevelop.Components;
using MonoDevelop.Ide.Extensions;
using NUnit.Framework;

namespace MonoDevelop.Ide.Gui.Dialogs
{
	[TestFixture]
	public class OptionsDialogModelTests : IdeTestBase
	{
		[Test]
		public void SectionWithoutVisiblePanelsIsDropped ()
		{
			using var model = new OptionsDialogModel (new[] { new OptionsDialogSection (typeof (HiddenPanel)) }, null);

			Assert.That (model.Roots, Is.Empty);
		}

		[Test]
		public void VisiblePanelGetsTheModelAsItsDialog ()
		{
			var data = new object ();
			using var model = new OptionsDialogModel (new[] { new OptionsDialogSection (typeof (RecordingPanel)) }, data);

			var panel = (RecordingPanel)model.Roots.Single ().Panels.Single ().Panel;

			Assert.That (panel.Dialog, Is.SameAs (model));
			Assert.That (panel.Data, Is.SameAs (data));
		}

		[Test]
		public void SelectingAPageRaisesPageSelected ()
		{
			using var model = new OptionsDialogModel (new[] { new OptionsDialogSection (typeof (RecordingPanel)) }, null);
			OptionsPage selected = null;
			model.PageSelected += (sender, page) => selected = page;

			model.Select (model.DefaultPage ());

			Assert.That (selected, Is.SameAs (model.Roots.Single ()));
			Assert.That (model.SelectedPage, Is.SameAs (selected));
		}

		[Test]
		public void AcceptAppliesOnlyPanelsThatWereShown ()
		{
			var data = new object ();
			using var model = new OptionsDialogModel (new[] {
				new OptionsDialogSection (typeof (RecordingPanel)),
				new OptionsDialogSection (typeof (RecordingPanel)),
			}, data);
			var shown = model.Roots[0].Panels.Single ();
			var hidden = (RecordingPanel)model.Roots[1].Panels.Single ().Panel;

			Assert.That (model.GetWidget (shown), Is.Not.Null);
			Assert.That (model.Accept (), Is.True);

			Assert.That (((RecordingPanel)shown.Panel).Applied, Is.EqualTo (1));
			Assert.That (hidden.Applied, Is.Zero);
			Assert.That (model.ModifiedObjects, Does.Contain (data));
		}

		[Test]
		public void InvalidPanelBlocksAccept ()
		{
			using var model = new OptionsDialogModel (new[] {
				new OptionsDialogSection (typeof (RecordingPanel)),
				new OptionsDialogSection (typeof (InvalidPanel)),
			}, null);
			foreach (var instance in model.AllPages.SelectMany (page => page.Panels))
				model.GetWidget (instance);

			Assert.That (model.Accept (), Is.False);
			Assert.That (((RecordingPanel)model.Roots[0].Panels.Single ().Panel).Applied, Is.Zero);
		}

		class RecordingPanel : OptionsPanel
		{
			public IOptionsDialog Dialog { get; private set; }

			public object Data { get; private set; }

			public int Applied { get; private set; }

			public override void Initialize (IOptionsDialog dialog, object dataObject)
			{
				base.Initialize (dialog, dataObject);
				Dialog = dialog;
				Data = dataObject;
			}

			public override Control CreatePanelWidget () => Control.CreateForNativeWidget (new object ());

			public override void ApplyChanges () => Applied++;
		}

		sealed class InvalidPanel : RecordingPanel
		{
			public override bool ValidateChanges () => false;
		}

		sealed class HiddenPanel : RecordingPanel
		{
			public override bool IsVisible () => false;
		}
	}
}
