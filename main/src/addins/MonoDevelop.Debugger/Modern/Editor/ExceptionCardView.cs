//
// ExceptionCardView.cs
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
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using Quark.Modern.Editor;
using Quark.Modern.Shell;

namespace MonoDevelop.Debugger.Modern
{
	sealed class ExceptionCardView : IDisposable
	{
		const int MaxFrames = 12;

		readonly ICodeEditorHost editor;
		readonly Popup popup = new Popup { IsLightDismissEnabled = true, Placement = PlacementMode.BottomEdgeAlignedLeft };
		ExceptionInfo exception;

		public ExceptionCardView (ICodeEditorHost editor)
		{
			this.editor = editor;
			popup.PlacementTarget = editor.TextArea.TextView;
			editor.Children.Add (popup);
		}

		public bool IsOpen => popup.IsOpen;

		public ExceptionInfo Exception => exception;

		public void Show (ExceptionInfo info, int line)
		{
			Detach ();
			exception = info;
			exception.Changed += OnExceptionChanged;
			var textView = editor.TextArea.TextView;
			textView.EnsureVisualLines ();
			var visualLine = textView.GetVisualLine (line);
			var top = visualLine == null ? 0 : visualLine.VisualTop - textView.VerticalOffset;
			var height = visualLine?.Height ?? textView.DefaultLineHeight;
			popup.PlacementRect = new Rect (24, top, 1, height);
			popup.Child = Build ();
			popup.IsOpen = true;
		}

		public void Hide ()
		{
			Detach ();
			popup.IsOpen = false;
			popup.Child = null;
		}

		void Detach ()
		{
			if (exception != null)
				exception.Changed -= OnExceptionChanged;
			exception = null;
		}

		void OnExceptionChanged (object sender, EventArgs e) => Dispatcher.UIThread.Post (() => {
			if (popup.IsOpen && exception != null)
				popup.Child = Build ();
		});

		internal static IEnumerable<string> InnerLines (ExceptionInfo info)
		{
			for (var inner = info?.InnerException; inner != null; inner = inner.InnerException)
				yield return GettextCatalog.GetString ("Inner exception: {0}: {1}", inner.Type, inner.Message);
		}

		internal static IEnumerable<string> StackLines (ExceptionInfo info)
		{
			if (info == null || info.StackIsEvaluating)
				return Array.Empty<string> ();
			return (info.StackTrace ?? Array.Empty<ExceptionStackFrame> ())
				.Take (MaxFrames)
				.Select (frame => string.IsNullOrEmpty (frame.File) ? frame.DisplayText : $"{frame.DisplayText}  ({new FilePath (frame.File).FileName}:{frame.Line})");
		}

		Border Build ()
		{
			var close = new Button { Classes = { "tool" }, Content = Icons.Create ("close", 14), VerticalAlignment = VerticalAlignment.Top };
			close.Click += (sender, args) => Hide ();
			var icon = Icons.Create ("error", 16, "State.Error");
			icon.VerticalAlignment = VerticalAlignment.Center;
			var title = new TextBlock { Text = GettextCatalog.GetString ("Exception thrown"), Classes = { "strong" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (8, 0) };
			var header = new DockPanel ();
			DockPanel.SetDock (close, Dock.Right);
			DockPanel.SetDock (icon, Dock.Left);
			header.Children.Add (close);
			header.Children.Add (icon);
			header.Children.Add (title);

			var content = new StackPanel { Spacing = 6 };
			content.Children.Add (header);
			content.Children.Add (TableParts.Text (exception.Type, "code", "Brush.State.Error"));
			content.Children.Add (Wrapped (exception.IsEvaluating ? GettextCatalog.GetString ("Evaluating…") : exception.Message, null));
			foreach (var inner in InnerLines (exception))
				content.Children.Add (Wrapped (inner, "secondary"));
			var stack = StackLines (exception).ToList ();
			if (stack.Count > 0) {
				var trace = new SelectableTextBlock { Text = string.Join (Environment.NewLine, stack), Classes = { "codeSmall" }, TextWrapping = TextWrapping.NoWrap };
				trace.Bind (TextBlock.FontFamilyProperty, trace.GetResourceObservable ("Font.Code"));
				content.Children.Add (new ScrollViewer { Content = trace, MaxHeight = 160, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
			}
			var resume = new Button { Content = GettextCatalog.GetString ("Continue"), Classes = { "primary" } };
			resume.Click += (sender, args) => {
				Hide ();
				DebuggingService.Resume ();
			};
			var stop = new Button { Content = GettextCatalog.GetString ("Stop Debugging") };
			stop.Click += (sender, args) => {
				Hide ();
				DebuggingService.Stop ();
			};
			content.Children.Add (new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness (0, 6, 0, 0), Children = { resume, stop } });
			return new Border { Classes = { "popup" }, Padding = new Thickness (12), Width = 520, Child = content };
		}

		static TextBlock Wrapped (string text, string textClass)
		{
			var block = new TextBlock { Text = text ?? "", TextWrapping = TextWrapping.Wrap };
			if (textClass != null)
				block.Classes.Add (textClass);
			return block;
		}

		public void Dispose ()
		{
			Hide ();
			editor.Children.Remove (popup);
		}
	}
}
