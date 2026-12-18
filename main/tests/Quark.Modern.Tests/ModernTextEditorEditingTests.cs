//
// ModernTextEditorEditingTests.cs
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
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using NUnit.Framework;
using Quark.Modern.Editor;
using Control = Avalonia.Controls.Control;
using IUndoHandler = MonoDevelop.Ide.Gui.Content.IUndoHandler;
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernTextEditorEditingTests
	{
		[OneTimeSetUp]
		public async Task ComposeAsync ()
		{
			ModernEditorComposition.EnsureComposed ();
			await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				await MonoDevelop.Core.Runtime.GetService<MonoDevelop.Ide.DesktopService> ();
				return true;
			});
		}

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, T> action, IndentStyle? style = null)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/Editing.txt", "text/plain"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
				if (style != null)
					editor.Options = new CustomEditorOptions { IndentStyle = style.Value };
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

		static void Press (ModernTextEditorView view, Key key, KeyModifiers modifiers = KeyModifiers.None)
		{
			view.Surface.TextArea.RaiseEvent (new KeyEventArgs {
				RoutedEvent = InputElement.KeyDownEvent,
				Route = RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
				Key = key,
				KeyModifiers = modifiers,
				Source = view.Surface.TextArea,
			});
			Dispatcher.UIThread.RunJobs ();
		}

		static void Type (ModernTextEditorView view, string text)
		{
			view.Surface.TextArea.RaiseEvent (new TextInputEventArgs {
				RoutedEvent = InputElement.TextInputEvent,
				Route = RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
				Text = text,
				Source = view.Surface.TextArea,
			});
			Dispatcher.UIThread.RunJobs ();
		}

		sealed class FixedIndentationTracker : IndentationTracker
		{
			readonly string indentation;

			public FixedIndentationTracker (string indentation) => this.indentation = indentation;

			public override string GetIndentationString (int lineNumber) => indentation;
		}

		[Test]
		public async Task BackspaceDeletesThePreviousCharacterAsync ()
		{
			var result = await WithEditorAsync ("abc", (editor, view) => {
				editor.CaretOffset = 3;
				Press (view, Key.Back);
				return (editor.Text, editor.CaretOffset);
			});

			Assert.AreEqual (("ab", 2), result);
		}

		[Test]
		public async Task BackspaceDeletesTheSelectionAsync ()
		{
			var text = await WithEditorAsync ("abcd", (editor, view) => {
				editor.SetSelection (1, 3);
				Press (view, Key.Back);
				return editor.Text;
			});

			Assert.AreEqual ("ad", text);
		}

		[Test]
		public async Task DeleteRemovesTheNextCharacterAsync ()
		{
			var result = await WithEditorAsync ("abc", (editor, view) => {
				editor.CaretOffset = 0;
				Press (view, Key.Delete);
				return (editor.Text, editor.CaretOffset);
			});

			Assert.AreEqual (("bc", 0), result);
		}

		[Test]
		public async Task TypingReplacesTheSelectionAsync ()
		{
			var result = await WithEditorAsync ("hello world", (editor, view) => {
				editor.SetSelection (0, 5);
				Type (view, "bye");
				return (editor.Text, editor.CaretOffset, editor.IsSomethingSelected);
			});

			Assert.AreEqual (("bye world", 3, false), result);
		}

		[Test]
		public async Task TabThenShiftTabRestoresTheLineAsync ()
		{
			var texts = await WithEditorAsync ("x", (editor, view) => {
				editor.CaretOffset = 0;
				Press (view, Key.Tab);
				var indented = editor.Text;
				Press (view, Key.Tab, KeyModifiers.Shift);
				return (indented, restored: editor.Text);
			});

			Assert.AreNotEqual ("x", texts.indented);
			StringAssert.EndsWith ("x", texts.indented);
			Assert.IsTrue (string.IsNullOrWhiteSpace (texts.indented.Substring (0, texts.indented.Length - 1)));
			Assert.AreEqual ("x", texts.restored);
		}

		[Test]
		public async Task TabIndentsEverySelectedLineAndShiftTabUnindentsThemAsync ()
		{
			var texts = await WithEditorAsync ("a\nb", (editor, view) => {
				editor.SetSelection (0, 3);
				Press (view, Key.Tab);
				var indented = editor.Text;
				Press (view, Key.Tab, KeyModifiers.Shift);
				return (indented, restored: editor.Text);
			});

			var lines = texts.indented.Split ('\n');
			Assert.AreEqual (2, lines.Length);
			Assert.IsTrue (lines[0].Length > 1 && lines[0].EndsWith ('a') && char.IsWhiteSpace (lines[0][0]), texts.indented);
			Assert.IsTrue (lines[1].Length > 1 && lines[1].EndsWith ('b') && char.IsWhiteSpace (lines[1][0]), texts.indented);
			Assert.AreEqual ("a\nb", texts.restored);
		}

		[Test]
		public async Task OneUndoRevertsTheLineBreakAndItsIndentationAsync ()
		{
			var result = await WithEditorAsync ("  a", (editor, view) => {
				editor.CaretOffset = 3;
				Press (view, Key.Return);
				var afterReturn = editor.Text;
				((IUndoHandler)view).Undo ();
				return (afterReturn, undone: editor.Text);
			});

			Assert.AreEqual (("  a\n  ", "  a"), result);
		}

		[Test]
		public async Task ReturnKeepsTheLineEndingsOfTheDocumentAsync ()
		{
			var text = await WithEditorAsync ("  a\r\nb", (editor, view) => {
				editor.CaretOffset = 3;
				Press (view, Key.Return);
				return editor.Text;
			});

			Assert.AreEqual ("  a\r\n  \r\nb", text);
		}

		[Test]
		public async Task ReturnInVirtualStyleUsesTheIndentationTrackerAsync ()
		{
			var text = await WithEditorAsync ("{", (editor, view) => {
				view.IndentationTracker = new FixedIndentationTracker ("\t");
				editor.CaretOffset = 1;
				Press (view, Key.Return);
				return editor.Text;
			}, IndentStyle.Virtual);

			Assert.AreEqual ("{\n\t", text);
		}

		[Test]
		public async Task ReturnInAutoStyleIgnoresTheIndentationTrackerAsync ()
		{
			var text = await WithEditorAsync ("  {", (editor, view) => {
				view.IndentationTracker = new FixedIndentationTracker ("\t\t\t");
				editor.CaretOffset = 3;
				Press (view, Key.Return);
				return editor.Text;
			}, IndentStyle.Auto);

			Assert.AreEqual ("  {\n  ", text);
		}

		[Test]
		public async Task ReturnOnAReadOnlyDocumentChangesNothingAsync ()
		{
			var text = await WithEditorAsync ("  a", (editor, view) => {
				editor.IsReadOnly = true;
				editor.CaretOffset = 3;
				Press (view, Key.Return);
				return editor.Text;
			});

			Assert.AreEqual ("  a", text);
		}

		[Test]
		public async Task TheVirtualIndentationComesFromTheTrackerAsync ()
		{
			var indentations = await WithEditorAsync ("a\nb", (editor, view) => {
				var without = view.GetVirtualIndentationString (2);
				view.IndentationTracker = new FixedIndentationTracker ("    ");
				return (without, with: view.GetVirtualIndentationString (2));
			});

			Assert.AreEqual (("", "    "), indentations);
		}

		[Test]
		public async Task JoinLinesJoinsTheNextLineWithASpaceAsync ()
		{
			var text = await WithEditorAsync ("a\n   b\nc", (editor, view) => {
				editor.CaretOffset = 0;
				view.Actions.JoinLines ();
				return editor.Text;
			});

			Assert.AreEqual ("a b\nc", text);
		}

		[Test]
		public async Task JoinLinesOnTheLastLineChangesNothingAsync ()
		{
			var text = await WithEditorAsync ("a\nb", (editor, view) => {
				editor.CaretOffset = 3;
				view.Actions.JoinLines ();
				return editor.Text;
			});

			Assert.AreEqual ("a\nb", text);
		}

		[Test]
		public async Task MoveBlockDownSwapsTheLineAndKeepsTheColumnAsync ()
		{
			var result = await WithEditorAsync ("one\ntwo\nthree", (editor, view) => {
				editor.CaretOffset = 1;
				view.Actions.MoveBlockDown ();
				return (editor.Text, editor.CaretLine, editor.CaretColumn);
			});

			Assert.AreEqual (("two\none\nthree", 2, 2), result);
		}

		[Test]
		public async Task MoveBlockUpSwapsTheLastLineWithThePreviousAsync ()
		{
			var text = await WithEditorAsync ("one\ntwo\nthree", (editor, view) => {
				editor.CaretOffset = 9;
				view.Actions.MoveBlockUp ();
				return editor.Text;
			});

			Assert.AreEqual ("one\nthree\ntwo", text);
		}

		[Test]
		public async Task MoveBlockUpOnTheFirstLineChangesNothingAsync ()
		{
			var text = await WithEditorAsync ("one\ntwo", (editor, view) => {
				editor.CaretOffset = 0;
				view.Actions.MoveBlockUp ();
				return editor.Text;
			});

			Assert.AreEqual ("one\ntwo", text);
		}

		[Test]
		public async Task DeletePreviousSubwordStopsAtTheCamelCaseHumpAsync ()
		{
			var text = await WithEditorAsync ("fooBar", (editor, view) => {
				editor.CaretOffset = 6;
				view.Actions.DeletePreviousSubword ();
				return editor.Text;
			});

			Assert.AreEqual ("foo", text);
		}

		[Test]
		public async Task DeleteNextSubwordStopsAtTheUnderscoreAsync ()
		{
			var text = await WithEditorAsync ("foo_bar", (editor, view) => {
				editor.CaretOffset = 0;
				view.Actions.DeleteNextSubword ();
				return editor.Text;
			});

			Assert.AreEqual ("_bar", text);
		}

		[Test]
		public async Task MoveToNextSubwordStopsAtEachHumpAsync ()
		{
			var offsets = await WithEditorAsync ("parseJsonText", (editor, view) => {
				editor.CaretOffset = 0;
				view.Actions.MoveToNextSubWord ();
				var first = editor.CaretOffset;
				view.Actions.MoveToNextSubWord ();
				return (first, second: editor.CaretOffset);
			});

			Assert.AreEqual ((5, 9), offsets);
		}

		[Test]
		public async Task MoveToPreviousSubwordStopsAtEachHumpAsync ()
		{
			var offset = await WithEditorAsync ("parseJsonText", (editor, view) => {
				editor.CaretOffset = 13;
				view.Actions.MoveToPrevSubWord ();
				return editor.CaretOffset;
			});

			Assert.AreEqual (9, offset);
		}

		[Test]
		public async Task SwitchCaretModeTogglesOverwriteAsync ()
		{
			var modes = await WithEditorAsync ("abc", (editor, view) => {
				view.Actions.SwitchCaretMode ();
				var on = view.Surface.TextArea.OverstrikeMode;
				view.Actions.SwitchCaretMode ();
				return (on, off: view.Surface.TextArea.OverstrikeMode);
			});

			Assert.AreEqual ((true, false), modes);
		}

		[Test]
		public async Task TheCaretCanBeReadFromABackgroundThreadAsync ()
		{
			var read = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument ("hello world", "/tmp/quark-modern-tests/Caret.txt", "text/plain"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				try {
					editor.CaretOffset = 6;
					return await Task.Run (() => (editor.CaretOffset, editor.CaretLocation.Column));
				} finally {
					window.Close ();
					editor.Dispose ();
				}
			});

			Assert.AreEqual ((6, 7), read);
		}

		[Test]
		public async Task GoToDeclarationMovesTheCaretEvenWithoutAHandlerAsync ()
		{
			var result = await WithEditorAsync ("Hello ();", (editor, view) => {
				var handled = view.GoToDeclarationAt (2);
				return (handled, editor.CaretOffset);
			});

			Assert.AreEqual ((false, 2), result);
		}
	}
}
