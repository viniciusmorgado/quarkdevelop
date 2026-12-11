//
// ModernTextEditorSearchTests.cs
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

#pragma warning disable CS0618

using System;
using System.Threading.Tasks;
using MonoDevelop.Ide.Editor;
using NUnit.Framework;
using Quark.Modern.Editor;
using Control = Avalonia.Controls.Control;
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernTextEditorSearchTests
	{
		[OneTimeSetUp]
		public void Compose () => ModernEditorComposition.EnsureComposed ();

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, T> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/Find.cs", "text/x-csharp"), true, TextEditorType.Invisible);
				var editor = new TextEditor (view, TextEditorType.Invisible);
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				window.UpdateLayout ();
				try {
					await Task.Delay (20);
					return action (editor, view);
				} finally {
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		[Test]
		public async Task FindOpensTheSearchPanelWithTheWordAtTheCaretAsync ()
		{
			var state = await WithEditorAsync ("var total = count + count;", (editor, view) => {
				editor.CaretOffset = 14;
				view.Find ();
				var panel = view.SearchPanel;
				return (panel.IsOpened, panel.SearchPattern, panel.IsReplaceMode, view.SearchSeed);
			});

			Assert.AreEqual ((true, "count", false, "count"), state);
		}

		[Test]
		public async Task ReplaceOpensTheSearchPanelInReplaceModeAsync ()
		{
			var replace = await WithEditorAsync ("a b", (editor, view) => {
				view.Replace ();
				return view.SearchPanel.IsReplaceMode;
			});

			Assert.IsTrue (replace);
		}

		[Test]
		public async Task FindNextSelectionMovesToTheNextOccurrenceAsync ()
		{
			var selection = await WithEditorAsync ("item; other; item;", (editor, view) => {
				editor.SetSelection (0, 4);
				view.FindNextSelection ();
				return (editor.SelectionRange.Offset, editor.SelectedText);
			});

			Assert.AreEqual ((13, "item"), selection);
		}

		[Test]
		public async Task FindNextAndPreviousWalkTheMatchesAsync ()
		{
			var offsets = await WithEditorAsync ("x y x y x", (editor, view) => {
				editor.CaretOffset = 0;
				view.UseSelectionForFind ();
				view.FindNext ();
				var first = editor.SelectionRange.Offset;
				view.FindNext ();
				var second = editor.SelectionRange.Offset;
				view.FindPrevious ();
				return (first, second, back: editor.SelectionRange.Offset);
			});

			Assert.AreEqual ((0, 4, 0), offsets);
		}

		[Test]
		public async Task AMultiLineSelectionIsNotASearchSeedAsync ()
		{
			var seed = await WithEditorAsync ("one\ntwo", (editor, view) => {
				editor.SetSelection (0, 7);
				return view.SearchSeed;
			});

			Assert.IsNull (seed);
		}

		[Test]
		public async Task SelectHighlightsTheRangeAndMovesTheCaretAsync ()
		{
			var result = await WithEditorAsync ("alpha\nbeta\ngamma", (editor, view) => {
				EditorNavigation.Select (editor, 6, 4);
				return (editor.SelectedText, editor.CaretOffset, editor.CaretLine);
			});

			Assert.AreEqual (("beta", 10, 2), result);
		}
	}
}
