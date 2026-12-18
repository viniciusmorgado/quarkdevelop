//
// Minimap.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit;
using Quark.Modern.Styling;

namespace Quark.Modern.Editor
{
	sealed class Minimap : Control
	{
		const double LineHeight = 2;
		const double CharacterWidth = 1;
		const int MaxColumns = 100;

		readonly TextEditor editor;
		bool dragging;

		public Minimap (TextEditor editor)
		{
			this.editor = editor;
			Width = 96;
			ClipToBounds = true;
			Cursor = new Cursor (StandardCursorType.Arrow);
			editor.TextChanged += (sender, args) => InvalidateVisual ();
			editor.TextArea.TextView.ScrollOffsetChanged += (sender, args) => InvalidateVisual ();
			ModernTheme.Changed += (sender, args) => InvalidateVisual ();
		}

		double ScrollRatio ()
		{
			var max = editor.ExtentHeight - editor.ViewportHeight;
			return max <= 0 ? 0 : editor.VerticalOffset / max;
		}

		double FirstVisibleLine () => editor.TextArea.TextView.DefaultLineHeight <= 0 ? 0 : editor.VerticalOffset / editor.TextArea.TextView.DefaultLineHeight;

		double VisibleLineCount () => editor.TextArea.TextView.DefaultLineHeight <= 0 ? 0 : editor.ViewportHeight / editor.TextArea.TextView.DefaultLineHeight;

		double MapTop ()
		{
			var total = editor.Document?.LineCount ?? 0;
			var capacity = Bounds.Height / LineHeight;
			if (total <= capacity)
				return 0;
			return (total - capacity) * ScrollRatio ();
		}

		public override void Render (DrawingContext context)
		{
			var document = editor.Document;
			if (document == null)
				return;
			context.FillRectangle (Brushes.Transparent, new Rect (Bounds.Size));
			var top = MapTop ();
			var first = (int)Math.Floor (top) + 1;
			var count = (int)(Bounds.Height / LineHeight) + 2;
			var brush = new SolidColorBrush (ModernTheme.Color ("Syntax.Plain"), 0.35);
			for (var lineNumber = first; lineNumber < first + count && lineNumber <= document.LineCount; lineNumber++) {
				var line = document.GetLineByNumber (lineNumber);
				var text = document.GetText (line.Offset, Math.Min (line.Length, MaxColumns));
				var index = 0;
				var indent = 0;
				while (index < text.Length && char.IsWhiteSpace (text[index])) {
					indent += text[index] == '\t' ? 4 : 1;
					index++;
				}
				var length = text.TrimEnd ().Length - index;
				if (length <= 0)
					continue;
				var y = (lineNumber - 1 - top) * LineHeight;
				context.FillRectangle (brush, new Rect (4 + indent * CharacterWidth, y, Math.Min (length, MaxColumns - indent) * CharacterWidth, LineHeight - 0.6));
			}
			var viewportTop = (FirstVisibleLine () - top) * LineHeight;
			var viewport = new Rect (0, viewportTop, Bounds.Width, Math.Max (8, VisibleLineCount () * LineHeight));
			context.FillRectangle (new SolidColorBrush (ModernTheme.Color ("Accent.Base"), 0.12), viewport);
		}

		protected override void OnPointerPressed (PointerPressedEventArgs e)
		{
			base.OnPointerPressed (e);
			dragging = true;
			e.Pointer.Capture (this);
			ScrollTo (e.GetPosition (this).Y);
		}

		protected override void OnPointerMoved (PointerEventArgs e)
		{
			base.OnPointerMoved (e);
			if (dragging)
				ScrollTo (e.GetPosition (this).Y);
		}

		protected override void OnPointerReleased (PointerReleasedEventArgs e)
		{
			base.OnPointerReleased (e);
			dragging = false;
			e.Pointer.Capture (null);
		}

		void ScrollTo (double y)
		{
			var line = MapTop () + y / LineHeight - VisibleLineCount () / 2;
			editor.ScrollToVerticalOffset (Math.Max (0, line * editor.TextArea.TextView.DefaultLineHeight));
		}
	}
}
