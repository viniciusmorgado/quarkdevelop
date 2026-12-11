//
// BreakpointMargin.cs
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
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Quark.Modern.Editor;
using Quark.Modern.Styling;

namespace MonoDevelop.Debugger.Modern
{
	sealed class BreakpointMargin : AbstractMargin
	{
		const double MarginWidth = 18;
		const double Radius = 5.5;

		readonly ICodeEditorHost editor;

		public BreakpointMargin (ICodeEditorHost editor)
		{
			this.editor = editor;
			Cursor = new Cursor (StandardCursorType.Hand);
		}

		public event EventHandler<int> LineClicked;

		protected override Size MeasureOverride (Size availableSize) => new Size (MarginWidth, 0);

		protected override void OnTextViewVisualLinesChanged () => InvalidateVisual ();

		public override void Render (DrawingContext context)
		{
			context.FillRectangle (Brushes.Transparent, new Rect (Bounds.Size));
			var textView = TextView;
			if (textView == null || !textView.VisualLinesValid)
				return;
			var glyphs = BreakpointGlyphs.ForFile (editor.FileName);
			var execution = ExecutionLocation.In (editor.FileName);
			foreach (var line in textView.VisualLines) {
				var number = line.FirstDocumentLine.LineNumber;
				var center = new Point (MarginWidth / 2, line.VisualTop - textView.VerticalOffset + line.Height / 2);
				if (glyphs.TryGetValue (number, out var glyph))
					DrawBreakpoint (context, center, glyph);
				if (execution is { } point && point.Line == number)
					DrawExecutionArrow (context, center, point.IsCurrentFrame);
			}
		}

		static void DrawBreakpoint (DrawingContext context, Point center, BreakpointGlyph glyph)
		{
			var error = ModernTheme.Brush ("State.Error");
			switch (glyph) {
			case BreakpointGlyph.Disabled:
				context.DrawEllipse (null, new Pen (error, 1.5), center, Radius - 0.75, Radius - 0.75);
				break;
			case BreakpointGlyph.Invalid:
				context.DrawEllipse (ModernTheme.Brush ("Text.Tertiary"), null, center, Radius, Radius);
				break;
			case BreakpointGlyph.Tracepoint:
				context.DrawGeometry (error, null, Diamond (center, Radius + 0.5));
				break;
			default:
				context.DrawEllipse (error, null, center, Radius, Radius);
				if (glyph == BreakpointGlyph.Conditional)
					context.DrawRectangle (ModernTheme.Brush ("Surface.Editor"), null, new Rect (center.X - 2.5, center.Y - 0.75, 5, 1.5));
				break;
			}
		}

		static void DrawExecutionArrow (DrawingContext context, Point center, bool currentFrame)
		{
			var brush = ModernTheme.Brush (currentFrame ? "State.Warning" : "State.Info");
			var geometry = new StreamGeometry ();
			using (var figure = geometry.Open ()) {
				figure.BeginFigure (new Point (center.X - 6, center.Y - 2.5), true);
				figure.LineTo (new Point (center.X, center.Y - 2.5));
				figure.LineTo (new Point (center.X, center.Y - 6));
				figure.LineTo (new Point (center.X + 7, center.Y));
				figure.LineTo (new Point (center.X, center.Y + 6));
				figure.LineTo (new Point (center.X, center.Y + 2.5));
				figure.LineTo (new Point (center.X - 6, center.Y + 2.5));
				figure.EndFigure (true);
			}
			context.DrawGeometry (brush, new Pen (ModernTheme.Brush ("Surface.Editor"), 1), geometry);
		}

		static StreamGeometry Diamond (Point center, double radius)
		{
			var geometry = new StreamGeometry ();
			using var figure = geometry.Open ();
			figure.BeginFigure (new Point (center.X, center.Y - radius), true);
			figure.LineTo (new Point (center.X + radius, center.Y));
			figure.LineTo (new Point (center.X, center.Y + radius));
			figure.LineTo (new Point (center.X - radius, center.Y));
			figure.EndFigure (true);
			return geometry;
		}

		protected override void OnPointerPressed (PointerPressedEventArgs e)
		{
			base.OnPointerPressed (e);
			var textView = TextView;
			if (textView == null || !e.GetCurrentPoint (this).Properties.IsLeftButtonPressed)
				return;
			textView.EnsureVisualLines ();
			var line = textView.GetVisualLineFromVisualTop (e.GetPosition (textView).Y + textView.VerticalOffset);
			if (line == null)
				return;
			LineClicked?.Invoke (this, line.FirstDocumentLine.LineNumber);
			e.Handled = true;
		}
	}
}
