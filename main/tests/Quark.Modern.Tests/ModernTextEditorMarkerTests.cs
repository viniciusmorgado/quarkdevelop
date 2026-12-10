//
// ModernTextEditorMarkerTests.cs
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
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using MonoDevelop.Components;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Ide.Tasks;
using MonoDevelop.Ide.TypeSystem;
using NUnit.Framework;
using Quark.Modern.Editor;
using Control = Avalonia.Controls.Control;
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernTextEditorMarkerTests
	{
		const string FileName = "/tmp/quark-modern-tests/Markers.txt";

		[OneTimeSetUp]
		public async Task ComposeAsync ()
		{
			ModernEditorComposition.EnsureComposed ();
			await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				await MonoDevelop.Core.Runtime.GetService<DesktopService> ();
				return true;
			});
		}

		static async Task<T> WithEditorAsync<T> (string text, Func<TextEditor, ModernTextEditorView, Window, Task<T>> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, FileName, "text/plain"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				window.UpdateLayout ();
				try {
					await Task.Delay (20);
					return await action (editor, view, window);
				} finally {
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		static byte[] Pixels (Window window)
		{
			using var frame = window.CaptureRenderedFrame ();
			using var buffer = frame.Lock ();
			var bytes = new byte[buffer.RowBytes * buffer.Size.Height];
			Marshal.Copy (buffer.Address, bytes, 0, bytes.Length);
			return bytes;
		}

		static async Task<bool> ChangesTheFrameAsync (ModernTextEditorView view, Window window, Action change)
		{
			view.Surface.TextArea.TextView.Redraw ();
			await Task.Delay (20);
			var before = Pixels (window);
			change ();
			await Task.Delay (20);
			var after = Pixels (window);
			return !before.AsSpan ().SequenceEqual (after);
		}

		[Test]
		public async Task ErrorMarkersAreDrawnAsync ()
		{
			var drawn = await WithEditorAsync ("int value = missing;", (editor, view, window) =>
				ChangesTheFrameAsync (view, window, () => editor.AddMarker (editor.TextMarkerFactory.CreateErrorMarker (editor, new Error (ErrorType.Error, "CS0103", "missing"), 12, 7))));

			Assert.IsTrue (drawn);
		}

		[Test]
		public async Task UsageMarkersAreDrawnAsync ()
		{
			var drawn = await WithEditorAsync ("value = value + 1;", (editor, view, window) =>
				ChangesTheFrameAsync (view, window, () => editor.AddMarker (editor.TextMarkerFactory.CreateUsageMarker (editor, new Usage (0, 5, ReferenceUsageType.Write)))));

			Assert.IsTrue (drawn);
		}

		[Test]
		public async Task TheMatchedBraceIsDrawnAsync ()
		{
			var drawn = await WithEditorAsync ("{ x }", (editor, view, window) =>
				ChangesTheFrameAsync (view, window, () => view.UpdateBraceMatchingResult (new BraceMatchingResult (new TextSegment (0, 1), new TextSegment (4, 1), true))));

			Assert.IsTrue (drawn);
		}

		[Test]
		public async Task GrayOutDimsTheTextAsync ()
		{
			var alphas = await WithEditorAsync ("unused code", (editor, view, window) => {
				editor.AddMarker (editor.TextMarkerFactory.CreateGenericTextSegmentMarker (editor, TextSegmentMarkerEffect.GrayOut, null, 0, 6));
				var textView = view.Surface.TextArea.TextView;
				var line = textView.GetOrConstructVisualLine (view.Surface.Document.GetLineByNumber (1));
				var alpha = line.Elements
					.Select (element => (element.RelativeTextOffset, ((Avalonia.Media.ISolidColorBrush)element.TextRunProperties.ForegroundBrush).Color.A))
					.ToList ();
				return Task.FromResult (alpha);
			});

			var dimmed = alphas.Where (element => element.RelativeTextOffset < 6).Select (element => element.A).ToList ();
			var plain = alphas.Where (element => element.RelativeTextOffset >= 6).Select (element => element.A).ToList ();
			Assert.IsNotEmpty (dimmed);
			Assert.IsNotEmpty (plain);
			Assert.That (dimmed.Max (), Is.LessThan (plain.Min ()));
		}

		[Test]
		public async Task LineSeparatorsAreDrawnAsync ()
		{
			var drawn = await WithEditorAsync ("a\nb", (editor, view, window) =>
				ChangesTheFrameAsync (view, window, () => editor.AddMarker (editor.GetLine (1), editor.TextMarkerFactory.CreateLineSeparatorMarker (editor))));

			Assert.IsTrue (drawn);
		}

		[Test]
		public void GenericMarkersKeepWhetherAColorWasGiven ()
		{
			var plain = new ModernTextMarkerFactory ().CreateGenericTextSegmentMarker (null, TextSegmentMarkerEffect.WavedLine, null, 0, 1);
			var colored = new ModernTextMarkerFactory ().CreateGenericTextSegmentMarker (null, TextSegmentMarkerEffect.WavedLine, new HslColor (1, 0, 0), 0, 1);

			Assert.IsFalse (((ModernGenericSegmentMarker)plain).HasColor);
			Assert.IsTrue (((ModernGenericSegmentMarker)colored).HasColor);
		}

		[Test]
		public async Task MessageBubblesGroupTheTasksOfALineAsync ()
		{
			var states = await WithEditorAsync ("a\nb\nc", async (editor, view, window) => {
				var drawn = await ChangesTheFrameAsync (view, window, () => view.SetMessageBubbles (new[] {
					new TaskListEntry (FileName, "first warning", 1, 2, TaskSeverity.Warning),
					new TaskListEntry (FileName, "an error", 1, 2, TaskSeverity.Error),
					new TaskListEntry (FileName, "out of range", 1, 9, TaskSeverity.Error),
					new TaskListEntry (FileName, "a hint", 1, 3, TaskSeverity.Information),
				}, ShowMessageBubbles.ForErrorsAndWarnings));
				var bubbles = view.MessageBubbles.Select (bubble => (bubble.Line.LineNumber, bubble.TaskCount, bubble.PrimaryTask.Description, bubble.IsError)).ToList ();
				view.SetMessageBubbles (new[] { new TaskListEntry (FileName, "first warning", 1, 2, TaskSeverity.Warning) }, ShowMessageBubbles.ForErrors);
				return (drawn, bubbles, errorsOnly: view.MessageBubbles.Count);
			});

			Assert.IsTrue (states.drawn);
			CollectionAssert.AreEqual (new[] { (2, 2, "an error", true) }, states.bubbles);
			Assert.AreEqual (0, states.errorsOnly);
		}

		[Test]
		public async Task MessageBubblesFollowTheirLineAsync ()
		{
			var line = await WithEditorAsync ("a\nb", (editor, view, window) => {
				view.SetMessageBubbles (new[] { new TaskListEntry (FileName, "an error", 1, 2, TaskSeverity.Error) }, ShowMessageBubbles.ForErrorsAndWarnings);
				editor.InsertText (0, "new\n");
				return Task.FromResult (view.MessageBubbles.Single ().Line.LineNumber);
			});

			Assert.AreEqual (3, line);
		}

		[Test]
		public async Task ClickingALinkActivatesItAsync ()
		{
			var request = await WithEditorAsync ("see Target here", (editor, view, window) => {
				LinkRequest? activated = null;
				editor.AddMarker (editor.TextMarkerFactory.CreateLinkMarker (editor, 4, 6, r => activated = r));
				var textView = view.Surface.TextArea.TextView;
				var point = textView.GetVisualPosition (new AvaloniaEdit.TextViewPosition (1, 6), AvaloniaEdit.Rendering.VisualYPosition.LineMiddle) - textView.ScrollOffset;
				var inWindow = textView.TranslatePoint (point, window).Value;
				window.MouseDown (inWindow, Avalonia.Input.MouseButton.Left);
				window.MouseUp (inWindow, Avalonia.Input.MouseButton.Left);
				return Task.FromResult (activated);
			});

			Assert.AreEqual (LinkRequest.SameView, request);
		}

		static Avalonia.Point PointInWindow (ModernTextEditorView view, Window window, int column)
		{
			var textView = view.Surface.TextArea.TextView;
			var point = textView.GetVisualPosition (new AvaloniaEdit.TextViewPosition (1, column), AvaloniaEdit.Rendering.VisualYPosition.LineMiddle) - textView.ScrollOffset;
			return textView.TranslatePoint (point, window).Value;
		}

		[Test]
		public async Task HoveringTextKeepsTheTextCursorAsync ()
		{
			var cursors = await WithEditorAsync ("plain words here", (editor, view, window) => {
				var textView = view.Surface.TextArea.TextView;
				var before = textView.Cursor;
				window.MouseMove (PointInWindow (view, window, 3), Avalonia.Input.RawInputModifiers.None);
				window.MouseMove (PointInWindow (view, window, 8), Avalonia.Input.RawInputModifiers.None);
				return Task.FromResult ((before, after: textView.Cursor));
			});

			Assert.IsNotNull (cursors.before);
			Assert.AreSame (cursors.before, cursors.after);
		}

		[Test]
		public async Task LeavingALinkRestoresTheTextCursorAsync ()
		{
			var cursors = await WithEditorAsync ("see Target here", (editor, view, window) => {
				editor.AddMarker (editor.TextMarkerFactory.CreateLinkMarker (editor, 4, 6, r => { }));
				var textView = view.Surface.TextArea.TextView;
				var before = textView.Cursor;
				window.MouseMove (PointInWindow (view, window, 6), Avalonia.Input.RawInputModifiers.None);
				var overLink = textView.Cursor;
				window.MouseMove (PointInWindow (view, window, 14), Avalonia.Input.RawInputModifiers.None);
				return Task.FromResult ((before, overLink, after: textView.Cursor));
			});

			Assert.IsNotNull (cursors.overLink);
			Assert.AreNotSame (cursors.before, cursors.overLink);
			Assert.AreSame (cursors.before, cursors.after);
		}
	}
}
