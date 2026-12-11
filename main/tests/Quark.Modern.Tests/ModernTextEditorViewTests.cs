//
// ModernTextEditorViewTests.cs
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

#pragma warning disable CS0612, CS0618

using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using MonoDevelop.Components;
using MonoDevelop.Ide.Composition;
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
	public class ModernTextEditorViewTests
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

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, Task<T>> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/View.txt", "text/plain"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				window.UpdateLayout ();
				try {
					await Task.Delay (20);
					return await action (editor, view);
				} finally {
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		static void Type (ModernTextEditorView view, string text)
		{
			view.Surface.TextArea.RaiseEvent (new TextInputEventArgs {
				RoutedEvent = InputElement.TextInputEvent,
				Route = RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
				Text = text,
				Source = view.Surface.TextArea,
			});
		}

		[Test]
		public void TheCompositionCreatesModernTextViews ()
		{
			var service = CompositionManager.Instance.GetExportedValue<ITextEditorInitializationService> ();
			Assert.IsInstanceOf<ModernTextEditorInitializationService> (service);
		}

		[Test]
		public async Task TypedTextReachesTheTextBufferAndUndoesAsync ()
		{
			var states = await WithEditorAsync ("", (editor, view) => {
				Type (view, "abc");
				var typed = (editor.Text, editor.TextView.TextBuffer.CurrentSnapshot.GetText (), editor.CaretOffset);
				((IUndoHandler)view).Undo ();
				var undone = editor.Text;
				((IUndoHandler)view).Redo ();
				return Task.FromResult ((typed, undone, redone: editor.Text));
			});

			Assert.AreEqual (("abc", "abc", 3), states.typed);
			Assert.AreEqual ("", states.undone);
			Assert.AreEqual ("abc", states.redone);
		}

		[Test]
		public async Task BufferEditsReachTheSurfaceAndRaiseLayoutChangedAsync ()
		{
			var states = await WithEditorAsync ("hello", (editor, view) => {
				ITextSnapshot laidOut = null;
				editor.TextView.LayoutChanged += (sender, e) => laidOut = e.NewSnapshot;
				editor.TextView.TextBuffer.Insert (5, " world");
				return Task.FromResult ((view.Surface.Document.Text, laidOut == editor.TextView.TextSnapshot));
			});

			Assert.AreEqual ("hello world", states.Item1);
			Assert.IsTrue (states.Item2, "the layout was not raised for the new snapshot");
		}

		[Test]
		public async Task InsertNewLineMovesTheCaretToTheNewLineAsync ()
		{
			var states = await WithEditorAsync ("ab", (editor, view) => {
				editor.CaretOffset = 1;
				editor.EditorOperations.InsertNewLine ();
				return Task.FromResult ((editor.Text, editor.CaretLine, editor.CaretColumn));
			});

			StringAssert.StartsWith ("a", states.Text);
			StringAssert.EndsWith ("b", states.Text);
			Assert.AreEqual (2, states.CaretLine);
			Assert.AreEqual (1, states.CaretColumn);
		}

		[Test]
		public async Task SurfaceSelectionReachesTheSelectionBrokerAndBackAsync ()
		{
			var states = await WithEditorAsync ("one two three", (editor, view) => {
				editor.SetSelection (4, 7);
				var broker = ((ITextView2)editor.TextView).MultiSelectionBroker;
				var fromSurface = broker.PrimarySelection.Extent.SnapshotSpan.Span;
				var selected = editor.TextView.Selection.SelectedSpans.Single ().Span;
				broker.SetSelection (new Microsoft.VisualStudio.Text.Selection (new SnapshotSpan (editor.TextView.TextSnapshot, 8, 5)));
				return Task.FromResult ((fromSurface, selected, editor.SelectedText));
			});

			Assert.AreEqual (new Span (4, 3), states.fromSurface);
			Assert.AreEqual (new Span (4, 3), states.selected);
			Assert.AreEqual ("three", states.SelectedText);
		}

		[Test]
		public async Task SegmentMarkersFollowTheEditsAsync ()
		{
			var states = await WithEditorAsync ("0123456789", (editor, view) => {
				var marker = editor.TextMarkerFactory.CreateGenericTextSegmentMarker (editor, TextSegmentMarkerEffect.Underline, new HslColor (1, 0, 0), 5, 3);
				editor.AddMarker (marker);
				editor.InsertText (0, "xx");
				var moved = (marker.Offset, marker.Length);
				var found = editor.GetTextSegmentMarkersAt (8).Contains (marker);
				var removed = editor.RemoveMarker (marker);
				return Task.FromResult ((moved, found, removed, remaining: editor.GetTextSegmentMarkersAt (8).Count ()));
			});

			Assert.AreEqual ((7, 3), states.moved);
			Assert.IsTrue (states.found);
			Assert.IsTrue (states.removed);
			Assert.AreEqual (0, states.remaining);
		}

		[Test]
		public async Task LineMarkersStayOnTheirLineAsync ()
		{
			var states = await WithEditorAsync ("a\nb\nc\n", (editor, view) => {
				var marker = editor.TextMarkerFactory.CreateLineSeparatorMarker (editor);
				editor.AddMarker (2, marker);
				editor.InsertText (0, "new\n");
				return Task.FromResult ((marker.Line.LineNumber, editor.GetLineMarkers (editor.GetLine (3)).Contains (marker)));
			});

			Assert.AreEqual (3, states.LineNumber);
			Assert.IsTrue (states.Item2);
		}

		[Test]
		public async Task FoldingsAreKeptAndQueriedAsync ()
		{
			var states = await WithEditorAsync ("class C\n{\n\tint x;\n}\n", (editor, view) => {
				var folding = editor.CreateFoldSegment (8, 12, false);
				folding.CollapsedText = "{...}";
				editor.SetFoldings (new[] { folding });
				var containing = editor.GetFoldingsContaining (10).Single ();
				containing.IsCollapsed = true;
				var inRange = editor.GetFoldingsIn (new MonoDevelop.Core.Text.TextSegment (0, editor.Length)).Single ();
				return Task.FromResult ((containing.Offset, containing.Length, inRange.IsCollapsed, inRange.CollapsedText));
			});

			Assert.AreEqual ((8, 12, true, "{...}"), states);
		}

		[Test]
		public async Task TheDirtyStateFollowsTheSavePointAsync ()
		{
			var states = await WithEditorAsync ("text", (editor, view) => {
				var initial = view.IsDirty;
				editor.InsertText (4, "!");
				var edited = view.IsDirty;
				((IUndoHandler)view).Undo ();
				var undone = view.IsDirty;
				editor.InsertText (0, "?");
				view.SetNotDirtyState ();
				editor.InsertText (0, "?");
				((IUndoHandler)view).Undo ();
				return Task.FromResult ((initial, edited, undone, saved: view.IsDirty));
			});

			Assert.AreEqual ((false, true, false, false), states);
		}

		[Test]
		public async Task CSharpFilesGetTheirSyntaxHighlightingAsync ()
		{
			var states = await ModernTestSession.AwaitOnUiThreadAsync (() => {
				var csharp = new ModernTextEditorView (new BufferTextDocument ("class C { }", "/tmp/quark-modern-tests/C.cs", "text/x-csharp"), true);
				var plain = new ModernTextEditorView (new BufferTextDocument ("text", "/tmp/quark-modern-tests/notes.unknown-extension", "application/x-unknown"), true);
				try {
					return Task.FromResult ((csharp.SyntaxHighlighting != null, plain.SyntaxHighlighting == null));
				} finally {
					csharp.Dispose ();
					plain.Dispose ();
				}
			});

			Assert.IsTrue (states.Item1, "no syntax highlighting for C#");
			Assert.IsTrue (states.Item2, "syntax highlighting for an unknown file type");
		}

		[Test]
		public async Task MarkupEscapesThePlainTextAsync ()
		{
			var markup = await WithEditorAsync ("a<b&c", (editor, view) => Task.FromResult (editor.GetPangoMarkup (0, editor.Length)));

			Assert.AreEqual ("a&lt;b&amp;c", markup);
		}

		[Test]
		public async Task ReturnKeyRunsTheDefaultHandlingWithoutExtensionsAsync ()
		{
			var text = await WithEditorAsync ("ab", (editor, view) => {
				editor.CaretOffset = 2;
				view.Surface.TextArea.RaiseEvent (new KeyEventArgs {
					RoutedEvent = InputElement.KeyDownEvent,
					Route = RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
					Key = Key.Return,
					Source = view.Surface.TextArea,
				});
				return Task.FromResult (editor.Text);
			});

			Assert.AreEqual (2, text.Split ('\n').Length, text);
			StringAssert.StartsWith ("ab", text);
		}
	}
}
