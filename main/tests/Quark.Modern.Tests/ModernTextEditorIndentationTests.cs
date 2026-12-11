//
// ModernTextEditorIndentationTests.cs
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
using Window = Avalonia.Controls.Window;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ModernTextEditorIndentationTests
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

		sealed class FixedIndentationTracker : IndentationTracker
		{
			readonly Func<int, string> indentation;

			public FixedIndentationTracker (Func<int, string> indentation) => this.indentation = indentation;

			public override string GetIndentationString (int lineNumber) => indentation (lineNumber);
		}

		static async Task<(string Text, int Caret)> PressReturnAsync (string text, int caret, IndentationTracker tracker = null, int selectionEnd = -1, IndentStyle? style = null)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new BufferTextDocument (text, "/tmp/quark-modern-tests/Indent.json", "application/json"), true);
				var editor = new TextEditor (view, TextEditorType.Default);
				if (style != null)
					editor.Options = new CustomEditorOptions { IndentStyle = style.Value };
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				window.UpdateLayout ();
				try {
					await Task.Delay (20);
					view.IndentationTracker = tracker;
					editor.CaretOffset = caret;
					if (selectionEnd >= 0)
						editor.SetSelection (caret, selectionEnd);
					view.Surface.TextArea.RaiseEvent (new KeyEventArgs {
						RoutedEvent = InputElement.KeyDownEvent,
						Route = RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
						Key = Key.Return,
						Source = view.Surface.TextArea,
					});
					Dispatcher.UIThread.RunJobs ();
					return (editor.Text, editor.CaretOffset);
				} finally {
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		[Test]
		public async Task ReturnKeepsTheIndentationOfTheLineAsync ()
		{
			const string Line = "    \"Default\": \"Information\",";
			var result = await PressReturnAsync (Line, Line.Length);

			Assert.AreEqual ((Line + "\n    ", Line.Length + 5), result);
		}

		[Test]
		public async Task ReturnKeepsTabIndentationAsync ()
		{
			var result = await PressReturnAsync ("\t\tnew(1),", 9);

			Assert.AreEqual (("\t\tnew(1),\n\t\t", 12), result);
		}

		[Test]
		public async Task ReturnUsesTheIndentationTrackerAsync ()
		{
			var result = await PressReturnAsync ("{", 1, new FixedIndentationTracker (line => line == 2 ? "\t" : ""));

			Assert.AreEqual (("{\n\t", 3), result);
		}

		[Test]
		public async Task ReturnFallsBackToTheLineIndentationWhenTheTrackerHasNoneAsync ()
		{
			var result = await PressReturnAsync ("  a", 3, new FixedIndentationTracker (line => line == 1 ? "  " : ""));

			Assert.AreEqual (("  a\n  ", 6), result);
		}

		[Test]
		public async Task ReturnInsideTheIndentationDoesNotIndentAsync ()
		{
			var result = await PressReturnAsync ("    a", 2);

			Assert.AreEqual (("  \n  a", 3), result);
		}

		[Test]
		public async Task ReturnBetweenBracesIndentsTheTextThatMovesDownAsync ()
		{
			var result = await PressReturnAsync ("  [x]", 3);

			Assert.AreEqual (("  [\n  x]", 6), result);
		}

		[Test]
		public async Task ReturnReplacesTheSelectionAndIndentsAsync ()
		{
			var result = await PressReturnAsync ("  ab cd", 4, selectionEnd: 5);

			Assert.AreEqual (("  ab\n  cd", 7), result);
		}

		[Test]
		public async Task ReturnWithoutIndentStyleInsertsOnlyTheLineBreakAsync ()
		{
			var result = await PressReturnAsync ("    a", 5, style: IndentStyle.None);

			Assert.AreEqual (("    a\n", 6), result);
		}

		[Test]
		public async Task ReturnOnAnEmptyDocumentInsertsALineBreakAsync ()
		{
			var result = await PressReturnAsync ("", 0);

			Assert.AreEqual (("\n", 1), result);
		}
	}
}
