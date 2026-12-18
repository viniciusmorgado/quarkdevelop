//
// ModernIntelliSenseTests.cs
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

#pragma warning disable CS0612, CS0618, CA1861

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.Presentation;
using NUnit.Framework;
using Quark.Modern.Editor;
using Quark.Modern.Hosting;
using Control = Avalonia.Controls.Control;
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernIntelliSenseTests
	{
		[OneTimeSetUp]
		public async Task ComposeAsync ()
		{
			ModernEditorComposition.EnsureComposed ();
			NativeCompletion.Initialize (ModernCompletionHost.Instance);
			await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				await MonoDevelop.Core.Runtime.GetService<MonoDevelop.Ide.DesktopService> ();
				return true;
			});
		}

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, Task<T>> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/IntelliSense.cs", "text/x-csharp"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				window.UpdateLayout ();
				try {
					await Task.Delay (20);
					return await action (editor, view);
				} finally {
					CompletionWindowManager.HideWindow ();
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		[Test]
		public void MarkupKeepsTheStylesColorsAndEntities ()
		{
			var runs = TooltipMarkup.Parse ("<b>int</b> <span foreground=\"#ff0000\" font_style=\"italic\">x</span> &lt;T&gt;<small><tt>y</tt></small>");

			Assert.AreEqual ("int x <T>y", string.Concat (runs.Select (run => run.Text)));
			Assert.IsTrue (runs[0].Bold);
			var x = runs.Single (run => run.Text == "x");
			Assert.IsTrue (x.Italic);
			Assert.AreEqual ((255, 0, 0, 255), ((int, int, int, int))x.Foreground.Value.ToRgba ());
			var y = runs.Single (run => run.Text == "y");
			Assert.IsTrue (y.Monospace);
			Assert.Less (y.Scale, 1);
		}

		[Test]
		public void MarkupSurvivesUnbalancedTags ()
		{
			Assert.AreEqual ("a b & c", TooltipMarkup.ToPlainText ("a <b>b</i></b> &amp; c"));
			Assert.AreEqual ("open <", TooltipMarkup.ToPlainText ("open <"));
			Assert.AreEqual ("x & y", TooltipMarkup.ToPlainText ("x & y"));
		}

		[Test]
		public async Task CompletionTextReplacesThePartialWordAndPlacesTheCaretAsync ()
		{
			var states = await WithEditorAsync ("var x = Con;", (editor, view) => {
				var widget = editor.GetContent<ICompletionWidget> ();
				editor.CaretOffset = 11;
				var context = widget.CreateCodeCompletionContext (8);
				var partial = widget.GetCompletionText (context);
				widget.SetCompletionText (context, partial, "Console.Write(|)");
				var typed = (editor.Text, editor.CaretOffset);
				((MonoDevelop.Ide.Gui.Content.IUndoHandler)view).Undo ();
				return Task.FromResult ((partial, typed, undone: editor.Text));
			});

			Assert.AreEqual ("Con", states.partial);
			Assert.AreEqual (("var x = Console.Write();", 22), states.typed);
			Assert.AreEqual ("var x = Con;", states.undone);
		}

		[Test]
		public async Task CompletionCoordinatesPointBelowTheCaretAsync ()
		{
			var coordinates = await WithEditorAsync ("a\nbb", async (editor, view) => {
				editor.CaretOffset = 4;
				var first = await editor.GetContent<ICompletionWidget> ().CreateCodeCompletionContext (0).GetCoordinatesAsync ();
				editor.CaretOffset = 0;
				var second = await editor.GetContent<ICompletionWidget> ().CreateCodeCompletionContext (0).GetCoordinatesAsync ();
				return (first, second);
			});

			Assert.Greater (coordinates.first.textHeight, 0);
			Assert.Greater (coordinates.first.x, coordinates.second.x);
			Assert.Greater (coordinates.first.y, coordinates.second.y);
		}

		[Test]
		public async Task TheCompletionWindowFiltersSelectsAndCompletesAsync ()
		{
			var states = await WithEditorAsync ("Co", (editor, view) => {
				editor.CaretOffset = 2;
				var widget = editor.GetContent<ICompletionWidget> ();
				var list = new CompletionDataList { new CompletionData ("Console"), new CompletionData ("Convert"), new CompletionData ("Math") };
				var context = widget.CreateCodeCompletionContext (0);
				context.TriggerWordLength = 2;
				var shown = CompletionWindowManager.ShowWindow (null, '\0', list, widget, context);
				var listView = ModernCompletionHost.Instance.LastCompletionView;
				var visible = listView.Visible;
				var rows = listView.Rows.Select (row => list[row.Item].DisplayText).ToArray ();
				CompletionWindowManager.PreProcessKeyEvent (KeyDescriptor.Create (SpecialKey.Down, '\0', ModifierKeys.None, null));
				var selected = list[listView.SelectedItemIndex].DisplayText;
				CompletionWindowManager.PreProcessKeyEvent (KeyDescriptor.Create (SpecialKey.Return, '\n', ModifierKeys.None, null));
				return Task.FromResult ((shown, visible, rows, selected, editor.Text, hidden: !listView.Visible, attached: listView.Editor == view));
			});

			Assert.IsTrue (states.shown);
			Assert.IsTrue (states.visible);
			Assert.IsTrue (states.attached);
			CollectionAssert.AreEqual (new[] { "Console", "Convert" }, states.rows);
			Assert.AreEqual ("Convert", states.selected);
			Assert.AreEqual ("Convert", states.Text);
			Assert.IsTrue (states.hidden);
		}

		[Test]
		public void CategoryModeAddsAHeaderPerCategory ()
		{
			var view = new ModernCompletionListView ();
			var types = new CategorizedCompletionItems { CompletionCategory = new TestCategory ("Types") };
			types.Items.AddRange (new[] { 0, 1 });
			var members = new CategorizedCompletionItems { CompletionCategory = new TestCategory ("Members") };
			members.Items.Add (2);
			view.ShowFilteredItems (new CompletionListFilterResult (new System.Collections.Generic.List<int> { 0, 1, 2 }, new System.Collections.Generic.List<CategorizedCompletionItems> { types, members }));
			var flat = view.Rows.Count;
			view.InCategoryMode = true;
			var headers = view.Rows.Where (row => row.IsHeader).Select (row => row.Header).ToArray ();
			view.SelectedItemIndex = 1;
			view.MoveCursor (1);

			Assert.AreEqual (3, flat);
			CollectionAssert.AreEqual (new[] { "Types", "Members" }, headers);
			Assert.AreEqual (2, view.SelectedItemIndex);
		}

		[Test]
		public async Task TheDeclarationViewShowsTheOverloadsAsync ()
		{
			var states = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var declaration = new ModernDeclarationView ();
				await declaration.AddOverload (new TooltipData ("<b>void</b> M ()", "First"), CancellationToken.None);
				await declaration.AddOverload (new TooltipData ("void M (int x)", "Second"), CancellationToken.None);
				declaration.OverloadRight ();
				var current = declaration.CurrentOverload;
				declaration.OverloadRight ();
				return (declaration.Overloads, declaration.Multiple, current, wrapped: declaration.CurrentOverload, sections: declaration.Content.Sections.Count);
			});

			Assert.AreEqual ((2, true, 1, 0), (states.Overloads, states.Multiple, states.current, states.wrapped));
			Assert.AreEqual (2, states.sections);
		}

		[Test]
		public async Task QuickInfoShowsTheItemOfAProviderAsync ()
		{
			var states = await WithEditorAsync ("Console.WriteLine ();", async (editor, view) => {
				view.AddTooltipProvider (new TestTooltipProvider ());
				var item = await view.ShowQuickInfoAsync (2);
				var shown = view.QuickInfoContent?.Sections.Count ?? 0;
				view.HideQuickInfo ();
				return (item?.Offset, item?.Length, shown, after: view.QuickInfoItem);
			});

			Assert.AreEqual ((0, 7), (states.Offset, states.Length));
			Assert.AreEqual (2, states.shown);
			Assert.IsNull (states.after);
		}

		sealed class TestCategory : CompletionCategory
		{
			public TestCategory (string name) => DisplayText = name;

			public override int CompareTo (CompletionCategory other) => string.CompareOrdinal (DisplayText, other?.DisplayText);
		}

		sealed class TooltipData : CompletionData
		{
			readonly string signature;
			readonly string summary;

			public TooltipData (string signature, string summary) : base ("M")
			{
				this.signature = signature;
				this.summary = summary;
			}

			public override Task<TooltipInformation> CreateTooltipInformation (bool smartWrap, CancellationToken cancelToken)
			{
				var information = new TooltipInformation { SignatureMarkup = signature, SummaryMarkup = summary };
				return Task.FromResult (information);
			}
		}

		sealed class TestTooltipProvider : TooltipItemProvider
		{
			public override Task<TooltipItem> GetItem (TextEditor editor, DocumentContext ctx, int offset, CancellationToken token = default)
			{
				var information = new TooltipInformation { SignatureMarkup = "<b>class</b> System.Console", SummaryMarkup = "Represents the console." };
				return Task.FromResult (new TooltipItem (information, 0, 7));
			}
		}
	}
}
