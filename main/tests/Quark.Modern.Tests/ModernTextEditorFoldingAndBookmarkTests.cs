//
// ModernTextEditorFoldingAndBookmarkTests.cs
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
using System.Threading.Tasks;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Gui.Content;
using NUnit.Framework;
using Quark.Modern.Editor;
using Control = Avalonia.Controls.Control;
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernTextEditorFoldingAndBookmarkTests
	{
		const string Code = "class A\n{\n\tvoid M ()\n\t{\n\t}\n\n\tvoid N ()\n\t{\n\t}\n}\n";

		[OneTimeSetUp]
		public async Task ComposeAsync ()
		{
			ModernEditorComposition.EnsureComposed ();
			await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				await MonoDevelop.Core.Runtime.GetService<MonoDevelop.Ide.DesktopService> ();
				return true;
			});
		}

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, T> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/Folding.txt", "text/plain"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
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

		static void Fold (TextEditor editor)
		{
			var type = editor.CreateFoldSegment (Code.IndexOf ('{'), Code.LastIndexOf ('}') - Code.IndexOf ('{') + 1);
			type.FoldingType = FoldingType.TypeDefinition;
			var first = editor.CreateFoldSegment (Code.IndexOf ("\t{", StringComparison.Ordinal), 5);
			first.FoldingType = FoldingType.TypeMember;
			var second = editor.CreateFoldSegment (Code.LastIndexOf ("\t{", StringComparison.Ordinal), 5);
			second.FoldingType = FoldingType.TypeMember;
			editor.SetFoldings (new[] { type, first, second });
		}

		static bool[] Collapsed (TextEditor editor) => editor.GetFoldingsIn (new MonoDevelop.Core.Text.TextSegment (0, editor.Length)).OrderBy (f => f.Offset).Select (f => f.IsCollapsed).ToArray ();

		[Test]
		public async Task ToggleAllFoldingsCollapsesThenExpandsAsync ()
		{
			var states = await WithEditorAsync (Code, (editor, view) => {
				Fold (editor);
				var foldable = editor.GetContent<IFoldable> ();
				foldable.ToggleAllFoldings ();
				var collapsed = Collapsed (editor);
				foldable.ToggleAllFoldings ();
				return (collapsed, expanded: Collapsed (editor));
			});

			CollectionAssert.AreEqual (new[] { true, true, true }, states.collapsed);
			CollectionAssert.AreEqual (new[] { false, false, false }, states.expanded);
		}

		[Test]
		public async Task FoldDefinitionsCollapsesTheMembersOnlyAsync ()
		{
			var states = await WithEditorAsync (Code, (editor, view) => {
				Fold (editor);
				((IFoldable)view).FoldDefinitions ();
				var folded = Collapsed (editor);
				var types = editor.GetFoldingsIn (new MonoDevelop.Core.Text.TextSegment (0, editor.Length)).OrderBy (f => f.Offset).Select (f => f.FoldingType).ToArray ();
				((IFoldable)view).FoldDefinitions ();
				return (folded, types, unfolded: Collapsed (editor));
			});

			CollectionAssert.AreEqual (new[] { FoldingType.TypeDefinition, FoldingType.TypeMember, FoldingType.TypeMember }, states.types);
			CollectionAssert.AreEqual (new[] { false, true, true }, states.folded);
			CollectionAssert.AreEqual (new[] { false, false, false }, states.unfolded);
		}

		[Test]
		public async Task ToggleFoldingTogglesTheInnermostFoldAtTheCaretAsync ()
		{
			var states = await WithEditorAsync (Code, (editor, view) => {
				Fold (editor);
				editor.CaretOffset = Code.IndexOf ("\t{", StringComparison.Ordinal);
				((IFoldable)view).ToggleFolding ();
				return Collapsed (editor);
			});

			CollectionAssert.AreEqual (new[] { false, true, false }, states);
		}

		[Test]
		public async Task BookmarksToggleAndCycleThroughTheLinesAsync ()
		{
			var states = await WithEditorAsync ("one\ntwo\nthree\nfour\n", (editor, view) => {
				var buffer = editor.GetContent<IBookmarkBuffer> ();
				buffer.SetBookmarked (editor.GetLine (2).Offset, true);
				buffer.SetBookmarked (editor.GetLine (4).Offset + 1, true);
				buffer.SetBookmarked (editor.GetLine (4).Offset, true);
				var marked = Enumerable.Range (1, 4).Select (line => buffer.IsBookmarked (editor.GetLine (line).Offset)).ToArray ();
				editor.CaretOffset = 0;
				buffer.NextBookmark ();
				var next = editor.CaretLine;
				buffer.NextBookmark ();
				var nextAgain = editor.CaretLine;
				buffer.NextBookmark ();
				var wrapped = editor.CaretLine;
				buffer.PrevBookmark ();
				var previous = editor.CaretLine;
				editor.InsertText (0, "zero\n");
				var moved = view.BookmarkedLines.ToArray ();
				buffer.SetBookmarked (editor.GetLine (3).Offset, false);
				var unmarked = view.BookmarkedLines.ToArray ();
				buffer.ClearBookmarks ();
				return (marked, next, nextAgain, wrapped, previous, moved, unmarked, cleared: view.BookmarkedLines.Count ());
			});

			CollectionAssert.AreEqual (new[] { false, true, false, true }, states.marked);
			Assert.AreEqual ((2, 4, 2, 4), (states.next, states.nextAgain, states.wrapped, states.previous));
			CollectionAssert.AreEqual (new[] { 3, 5 }, states.moved);
			CollectionAssert.AreEqual (new[] { 5 }, states.unmarked);
			Assert.AreEqual (0, states.cleared);
		}
	}
}
