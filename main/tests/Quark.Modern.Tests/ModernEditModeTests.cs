//
// ModernEditModeTests.cs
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
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.CodeTemplates;
using MonoDevelop.Ide.Editor;
using NUnit.Framework;
using Quark.Modern.Editor;
using Control = Avalonia.Controls.Control;
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernEditModeTests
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

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, T> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/EditModes.cs", "text/x-csharp"), true);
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

		static TextLink Link (string name, string text, string word, bool editable = true)
		{
			var link = new TextLink (name) { IsEditable = editable, IsIdentifier = true };
			for (int offset = text.IndexOf (word, StringComparison.Ordinal); offset >= 0; offset = text.IndexOf (word, offset + word.Length, StringComparison.Ordinal))
				link.AddLink (new TextSegment (offset, word.Length));
			return link;
		}

		[Test]
		public async Task TypingInALinkRenamesEveryOccurrenceInOneUndoStepAsync ()
		{
			const string text = "int foo = 1; foo++; return foo;";
			var states = await WithEditorAsync (text, (editor, view) => {
				var results = new List<bool> ();
				editor.StartTextLinkMode (new TextLinkModeOptions (new List<TextLink> { Link ("name", text, "foo") }, args => results.Add (args.Success)) { TextLinkPurpose = TextLinkPurpose.Rename });
				var mode = editor.EditMode;
				var selected = editor.SelectedText;
				Type (view, "bar");
				var renamed = editor.Text;
				Type (view, " ");
				var afterSpace = editor.Text;
				Press (view, Key.Return);
				var exitMode = editor.EditMode;
				((MonoDevelop.Ide.Gui.Content.IUndoHandler)view).Undo ();
				return (mode, selected, renamed, afterSpace, exitMode, results, undone: editor.Text);
			});

			Assert.AreEqual (EditMode.TextLink, states.mode);
			Assert.AreEqual ("foo", states.selected);
			Assert.AreEqual ("int bar = 1; bar++; return bar;", states.renamed);
			Assert.AreEqual (states.renamed, states.afterSpace, "space is not part of an identifier link");
			Assert.AreEqual (EditMode.Edit, states.exitMode);
			CollectionAssert.AreEqual (new[] { true }, states.results);
			Assert.AreEqual (text, states.undone);
		}

		[Test]
		public async Task TabMovesBetweenLinksAndEscapeCancelsAsync ()
		{
			const string text = "a(x, y)";
			var states = await WithEditorAsync (text, (editor, view) => {
				var results = new List<bool> ();
				var links = new List<TextLink> { Link ("first", text, "x"), Link ("second", text, "y") };
				editor.StartTextLinkMode (new TextLinkModeOptions (links, args => results.Add (args.Success)));
				var first = editor.SelectedText;
				Press (view, Key.Tab);
				var second = editor.SelectedText;
				Press (view, Key.Tab);
				var wrapped = editor.SelectedText;
				Press (view, Key.Tab, KeyModifiers.Shift);
				var back = editor.SelectedText;
				Press (view, Key.Escape);
				return (first, second, wrapped, back, results, mode: editor.EditMode);
			});

			Assert.AreEqual (("x", "y", "x", "y"), (states.first, states.second, states.wrapped, states.back));
			CollectionAssert.AreEqual (new[] { false }, states.results);
			Assert.AreEqual (EditMode.Edit, states.mode);
		}

		[Test]
		public async Task DependentLinksFollowTheEditedOneAsync ()
		{
			const string text = "T value; U other;";
			var states = await WithEditorAsync (text, (editor, view) => {
				var type = Link ("type", text, "T");
				var echo = new TextLink ("echo") { IsEditable = false };
				echo.AddLink (new TextSegment (text.IndexOf ('U'), 1));
				echo.GetStringFunc = resolve => new ListDataProvider (resolve ("type") + "List");
				editor.StartTextLinkMode (new TextLinkModeOptions (new List<TextLink> { type, echo }));
				var initial = editor.Text;
				Type (view, "Item");
				return (initial, edited: editor.Text);
			});

			Assert.AreEqual ("T value; TList other;", states.initial);
			Assert.AreEqual ("Item value; ItemList other;", states.edited);
		}

		[Test]
		public async Task EditingOutsideTheLinksLeavesTheModeAsync ()
		{
			const string text = "foo + foo";
			var states = await WithEditorAsync (text, (editor, view) => {
				var results = new List<bool> ();
				editor.StartTextLinkMode (new TextLinkModeOptions (new List<TextLink> { Link ("name", text, "foo") }, args => results.Add (args.Success)));
				editor.ClearSelection ();
				editor.CaretOffset = 4;
				Type (view, "-");
				return (mode: editor.EditMode, results, editor.Text);
			});

			Assert.AreEqual (EditMode.Edit, states.mode);
			CollectionAssert.AreEqual (new[] { true }, states.results);
			Assert.AreEqual ("foo -+ foo", states.Text);
		}

		[Test]
		public async Task ATemplateStartsTheLinkModeAndReturnsToItsEndAsync ()
		{
			var states = await WithEditorAsync ("", (editor, view) => {
				var template = new CodeTemplate { Shortcut = "for", Code = "for (int $i$ = 0; $i$ < $max$; $i$++) {$end$}" };
				template.AddVariable (new CodeTemplateVariable ("i") { Default = "i", IsEditable = true, IsIdentifier = true });
				template.AddVariable (new CodeTemplateVariable ("max") { Default = "n", IsEditable = true, IsIdentifier = true });
				using (editor.OpenUndoGroup ())
					view.InsertTemplate (template, editor, null);
				var mode = editor.EditMode;
				var selected = editor.SelectedText;
				Type (view, "k");
				Press (view, Key.Tab);
				var next = editor.SelectedText;
				Press (view, Key.Return);
				return (mode, selected, next, editor.Text, editor.CaretOffset, after: editor.EditMode);
			});

			Assert.AreEqual (EditMode.TextLink, states.mode);
			Assert.AreEqual ("i", states.selected);
			Assert.AreEqual ("n", states.next);
			Assert.AreEqual ("for (int k = 0; k < n; k++) {}", states.Text);
			Assert.AreEqual (states.Text.Length - 1, states.CaretOffset);
			Assert.AreEqual (EditMode.Edit, states.after);
		}

		[Test]
		public async Task InsertionModeChoosesAPointWithTheArrowsAsync ()
		{
			var states = await WithEditorAsync ("class C\n{\n\tint a;\n\tint b;\n}\n", (editor, view) => {
				var chosen = new List<InsertionCursorEventArgs> ();
				var points = new List<InsertionPoint> {
					new InsertionPoint (new DocumentLocation (3, 1), NewLineInsertion.None, NewLineInsertion.Eol),
					new InsertionPoint (new DocumentLocation (4, 1), NewLineInsertion.None, NewLineInsertion.Eol),
					new InsertionPoint (new DocumentLocation (5, 1), NewLineInsertion.Eol, NewLineInsertion.None),
				};
				editor.StartInsertionMode (new InsertionModeOptions ("Create method", points, args => chosen.Add (args)) { FirstSelectedInsertionPoint = 0 });
				var mode = editor.EditMode;
				var help = view.CurrentInsertionMode?.HelpPanel;
				var shown = help?.Parent != null;
				Press (view, Key.Down);
				Press (view, Key.Down);
				Press (view, Key.Down);
				Press (view, Key.Up);
				Type (view, "x");
				Press (view, Key.Return);
				var cancelled = new List<InsertionCursorEventArgs> ();
				editor.StartInsertionMode (new InsertionModeOptions ("Create field", points, args => cancelled.Add (args)));
				Press (view, Key.Escape);
				return (mode, shown, hidden: help?.Parent == null, chosen, cancelled, editor.Text, after: editor.EditMode);
			});

			Assert.AreEqual (EditMode.CursorInsertion, states.mode);
			Assert.IsTrue (states.shown);
			Assert.IsTrue (states.hidden);
			Assert.AreEqual (1, states.chosen.Count);
			Assert.IsTrue (states.chosen[0].Success);
			Assert.AreEqual (4, states.chosen[0].InsertionPoint.Location.Line);
			Assert.AreEqual ("class C\n{\n\tint a;\n\tint b;\n}\n", states.Text);
			Assert.AreEqual (1, states.cancelled.Count);
			Assert.IsFalse (states.cancelled[0].Success);
			Assert.IsNull (states.cancelled[0].InsertionPoint);
			Assert.AreEqual (EditMode.Edit, states.after);
		}

		sealed class ListDataProvider : IListDataProvider<string>
		{
			readonly string value;

			public ListDataProvider (string value) => this.value = value;

			public int Count => 1;

			public string this[int n] => value;

			public string GetText (int n) => value;

			public Xwt.Drawing.Image GetIcon (int n) => null;
		}
	}
}
