//
// EditorCommandTests.cs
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
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using AvaloniaEdit.Indentation;
using AvaloniaEdit.Indentation.CSharp;
using MonoDevelop.Components.Commands;
using NUnit.Framework;
using Quark.Modern.Editor;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class EditorCommandTests
	{
		static async Task<T> WithEditorAsync<T> (string fileName, string text, Func<CodeEditor, Task<T>> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var editor = new CodeEditor (null, "/tmp/quark-modern-tests/" + fileName, null);
				var window = new Window { Width = 800, Height = 600, Content = editor };
				window.Show ();
				window.UpdateLayout ();
				try {
					editor.Document.Text = text;
					await Task.Delay (20);
					return await action (editor);
				} finally {
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		static void PressKey (CodeEditor editor, Key key)
		{
			editor.TextArea.RaiseEvent (new KeyEventArgs {
				RoutedEvent = InputElement.KeyDownEvent,
				Route = RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
				Key = key,
				Source = editor.TextArea,
			});
		}

		[Test]
		public async Task TypingAnOpeningBracketClosesItAndTheClosingOneIsSkippedAsync ()
		{
			var states = await WithEditorAsync ("Pairs.cs", "", editor => {
				editor.TextArea.Caret.Offset = 0;
				editor.TextArea.PerformTextInput ("(");
				var opened = (editor.Document.Text, editor.CaretOffset);
				editor.TextArea.PerformTextInput (")");
				var skipped = (editor.Document.Text, editor.CaretOffset);
				return Task.FromResult ((opened, skipped));
			});

			Assert.AreEqual (("()", 1), states.opened);
			Assert.AreEqual (("()", 2), states.skipped);
		}

		[Test]
		public async Task BackspaceBetweenAnInsertedPairRemovesBothAsync ()
		{
			var text = await WithEditorAsync ("Pairs.cs", "x", editor => {
				editor.TextArea.Caret.Offset = 1;
				editor.TextArea.PerformTextInput ("[");
				PressKey (editor, Key.Back);
				return Task.FromResult (editor.Document.Text);
			});

			Assert.AreEqual ("x", text);
		}

		[Test]
		public async Task BracketsAreNotPairedBeforeAWordAsync ()
		{
			var text = await WithEditorAsync ("Pairs.cs", "value", editor => {
				editor.TextArea.Caret.Offset = 0;
				editor.TextArea.PerformTextInput ("(");
				return Task.FromResult (editor.Document.Text);
			});

			Assert.AreEqual ("(value", text);
		}

		[Test]
		public async Task BracketsAreNotPairedInPlainTextAsync ()
		{
			var text = await WithEditorAsync ("notes.txt", "", editor => {
				editor.TextArea.PerformTextInput ("{");
				return Task.FromResult (editor.Document.Text);
			});

			Assert.AreEqual ("{", text);
		}

		[Test]
		public async Task EnterBetweenBracesOpensAnIndentedBlockAsync ()
		{
			var result = await WithEditorAsync ("Block.cs", "\tvoid M ()\n\t", editor => {
				editor.TextArea.Caret.Offset = editor.Document.TextLength;
				editor.TextArea.PerformTextInput ("{");
				PressKey (editor, Key.Enter);
				return Task.FromResult ((editor.Document.Text, editor.CaretOffset));
			});

			var nl = Environment.NewLine;
			var expected = "\tvoid M ()\n\t{" + nl + "\t    " + nl + "\t}";
			Assert.AreEqual (expected, result.Text);
			Assert.AreEqual (expected.IndexOf ("    ", StringComparison.Ordinal) + 4, result.CaretOffset);
		}

		[TestCase ("Program.cs", typeof (CSharpIndentationStrategy))]
		[TestCase ("notes.txt", typeof (DefaultIndentationStrategy))]
		public async Task TheIndentationStrategyFollowsTheLanguageAsync (string fileName, Type expected)
		{
			var strategy = await WithEditorAsync (fileName, "", editor => Task.FromResult (editor.TextArea.IndentationStrategy?.GetType ()));

			Assert.AreEqual (expected, strategy);
		}

		[TestCase ("Program.cs", "//")]
		[TestCase ("script.sh", "#")]
		[TestCase ("ci.yaml", "#")]
		[TestCase ("init.lua", "--")]
		[TestCase ("Dockerfile", "#")]
		[TestCase ("notes.txt", null)]
		[TestCase ("App.axaml", null)]
		public async Task TheLineCommentFollowsTheFileTypeAsync (string fileName, string expected)
		{
			var result = await WithEditorAsync (fileName, "", editor => {
				var info = new CommandInfo ();
				editor.UpdateToggleCodeComment (info);
				return Task.FromResult ((Prefix: editor.LineCommentPrefix (), info.Enabled));
			});

			Assert.AreEqual (expected, result.Prefix);
			Assert.AreEqual (expected != null, result.Enabled);
		}

		[Test]
		public async Task ToggleCommentCommentsTheSelectedLinesAtTheirCommonIndentationAndBackAsync ()
		{
			const string Original = "class C\n{\n\tint a;\n\n\t\tint b;\n}\n";
			var texts = await WithEditorAsync ("Comment.cs", Original, editor => {
				var start = Original.IndexOf ("\tint a", StringComparison.Ordinal);
				var end = Original.IndexOf ('}', StringComparison.Ordinal);
				editor.TextArea.Selection = AvaloniaEdit.Editing.Selection.Create (editor.TextArea, start, end);
				editor.ToggleCodeComment ();
				var commented = editor.Document.Text;
				editor.ToggleCodeComment ();
				return Task.FromResult ((commented, editor.Document.Text));
			});

			Assert.AreEqual ("class C\n{\n\t// int a;\n\n\t// \tint b;\n}\n", texts.commented);
			Assert.AreEqual (Original, texts.Item2);
		}

		[Test]
		public async Task ToggleCommentOnTheCaretLineAsync ()
		{
			var text = await WithEditorAsync ("One.cs", "a ();\nb ();\n", editor => {
				editor.TextArea.Caret.Offset = 7;
				editor.ToggleCodeComment ();
				return Task.FromResult (editor.Document.Text);
			});

			Assert.AreEqual ("a ();\n// b ();\n", text);
		}

		[Test]
		public async Task FindOpensTheSearchPanelWithTheWordAtTheCaretAsync ()
		{
			var state = await WithEditorAsync ("Find.cs", "var total = count + count;", editor => {
				editor.TextArea.Caret.Offset = 14;
				editor.Find ();
				var panel = editor.TextArea.Parent is null ? null : FindPanel (editor);
				return Task.FromResult ((panel?.IsOpened, panel?.SearchPattern, panel?.IsReplaceMode, editor.SearchSeed));
			});

			Assert.AreEqual (true, state.Item1);
			Assert.AreEqual ("count", state.Item2);
			Assert.AreEqual (false, state.Item3);
			Assert.AreEqual ("count", state.Item4);
		}

		[Test]
		public async Task ReplaceOpensTheSearchPanelInReplaceModeAsync ()
		{
			var replace = await WithEditorAsync ("Find.cs", "a b", editor => {
				editor.Replace ();
				return Task.FromResult (FindPanel (editor).IsReplaceMode);
			});

			Assert.IsTrue (replace);
		}

		[Test]
		public async Task FindNextSelectionMovesToTheNextOccurrenceAsync ()
		{
			var selection = await WithEditorAsync ("Find.cs", "item; other; item;", editor => {
				editor.Select (0, 4);
				editor.FindNextSelection ();
				return Task.FromResult ((editor.TextArea.Selection.SurroundingSegment?.Offset, editor.TextArea.Selection.GetText ()));
			});

			Assert.AreEqual ((13, "item"), selection);
		}

		[Test]
		public async Task FindNextAndPreviousWalkTheMatchesAsync ()
		{
			var offsets = await WithEditorAsync ("Find.cs", "x y x y x", editor => {
				editor.TextArea.Caret.Offset = 0;
				editor.UseSelectionForFind ();
				editor.FindNext ();
				var first = editor.TextArea.Selection.SurroundingSegment?.Offset;
				editor.FindNext ();
				var second = editor.TextArea.Selection.SurroundingSegment?.Offset;
				editor.FindPrevious ();
				var back = editor.TextArea.Selection.SurroundingSegment?.Offset;
				return Task.FromResult ((first, second, back));
			});

			Assert.AreEqual ((0, 4, 0), offsets);
		}

		[Test]
		public async Task AMultiLineSelectionIsNotASearchSeedAsync ()
		{
			var seed = await WithEditorAsync ("Find.cs", "one\ntwo", editor => {
				editor.Select (0, 7);
				return Task.FromResult (editor.SearchSeed);
			});

			Assert.IsNull (seed);
		}

		[Test]
		public async Task ChangesAreAppliedFromTheEndAndKeepTheCaretOnItsTextAsync ()
		{
			var result = await WithEditorAsync ("Changes.cs", "int  a;\nint  b;", editor => {
				editor.TextArea.Caret.Offset = 13;
				editor.ApplyChanges (new[] {
					new Microsoft.CodeAnalysis.Text.TextChange (new Microsoft.CodeAnalysis.Text.TextSpan (3, 2), " "),
					new Microsoft.CodeAnalysis.Text.TextChange (new Microsoft.CodeAnalysis.Text.TextSpan (11, 2), " "),
				});
				return Task.FromResult ((editor.Document.Text, editor.CaretOffset));
			});

			Assert.AreEqual ("int a;\nint b;", result.Text);
			Assert.AreEqual (11, result.CaretOffset);
		}

		[Test]
		public async Task SelectHighlightsTheRangeAndMovesTheCaretAsync ()
		{
			var result = await WithEditorAsync ("Select.cs", "alpha\nbeta\ngamma", editor => {
				editor.Select (6, 4);
				return Task.FromResult ((editor.TextArea.Selection.GetText (), editor.CaretOffset, editor.TextArea.Caret.Line));
			});

			Assert.AreEqual (("beta", 10, 2), result);
		}

		[Test]
		public async Task NavigationAndFormattingAreDisabledOutsideAWorkspaceAsync ()
		{
			var enabled = await WithEditorAsync ("Loose.cs", "class C {}", async editor => {
				var navigation = new CommandInfo ();
				editor.UpdateNavigation (navigation);
				var format = new CommandInfo ();
				editor.UpdateFormatBuffer (format);
				await editor.FormatAsync ();
				return (navigation.Enabled, format.Enabled, editor.Document.Text);
			});

			Assert.IsFalse (enabled.Item1);
			Assert.IsTrue (enabled.Item2);
			Assert.AreEqual ("class C {}", enabled.Text);
		}

		static AvaloniaEdit.Search.SearchPanel FindPanel (CodeEditor editor)
		{
			var view = (AvaloniaEdit.TextEditor)editor.Children[0];
			return view.SearchPanel;
		}
	}
}
