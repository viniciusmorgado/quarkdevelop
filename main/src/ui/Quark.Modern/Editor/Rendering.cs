//
// Rendering.cs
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
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Folding;
using AvaloniaEdit.Rendering;
using Microsoft.CodeAnalysis;
using Quark.Modern.Styling;

namespace Quark.Modern.Editor
{
	sealed class SyntaxColorizer : DocumentColorizingTransformer
	{
		List<ColoredSpan> spans = new List<ColoredSpan> ();

		public void SetSpans (IReadOnlyList<ColoredSpan> value) => spans = new List<ColoredSpan> (value);

		public void Clear () => spans.Clear ();

		public int Count => spans.Count;

		public void Shift (int offset, int removed, int inserted)
		{
			if (spans.Count == 0)
				return;
			var delta = inserted - removed;
			var end = offset + removed;
			var shifted = new List<ColoredSpan> (spans.Count);
			foreach (var span in spans) {
				if (span.End <= offset)
					shifted.Add (span);
				else if (span.Start >= end)
					shifted.Add (span with { Start = span.Start + delta, End = span.End + delta });
			}
			spans = shifted;
		}

		protected override void ColorizeLine (DocumentLine line)
		{
			if (spans.Count == 0)
				return;
			var index = FirstEndingAfter (line.Offset);
			for (var i = index; i < spans.Count; i++) {
				var span = spans[i];
				if (span.Start >= line.EndOffset)
					break;
				var start = Math.Max (span.Start, line.Offset);
				var end = Math.Min (span.End, line.EndOffset);
				if (end <= start)
					continue;
				var brush = ModernTheme.Brush (span.Token);
				ChangeLinePart (start, end, element => element.TextRunProperties.SetForegroundBrush (brush));
			}
		}

		int FirstEndingAfter (int offset)
		{
			int low = 0, high = spans.Count - 1, result = spans.Count;
			while (low <= high) {
				var middle = (low + high) / 2;
				if (spans[middle].End > offset) {
					result = middle;
					high = middle - 1;
				} else {
					low = middle + 1;
				}
			}
			while (result > 0 && spans[result - 1].End > offset)
				result--;
			return result;
		}
	}

	sealed class DiagnosticRenderer : IBackgroundRenderer
	{
		readonly TextView textView;
		List<EditorDiagnostic> diagnostics = new List<EditorDiagnostic> ();

		public DiagnosticRenderer (TextView textView) => this.textView = textView;

		public KnownLayer Layer => KnownLayer.Selection;

		public IReadOnlyList<EditorDiagnostic> Diagnostics => diagnostics;

		public void SetDiagnostics (IReadOnlyList<EditorDiagnostic> value)
		{
			diagnostics = new List<EditorDiagnostic> (value);
			textView.InvalidateLayer (Layer);
		}

		public void Shift (int offset, int removed, int inserted)
		{
			if (diagnostics.Count == 0)
				return;
			var delta = inserted - removed;
			var shifted = new List<EditorDiagnostic> (diagnostics.Count);
			foreach (var diagnostic in diagnostics) {
				if (diagnostic.End <= offset)
					shifted.Add (diagnostic);
				else if (diagnostic.Start >= offset + removed)
					shifted.Add (diagnostic with { Start = diagnostic.Start + delta, End = diagnostic.End + delta });
			}
			diagnostics = shifted;
		}

		public EditorDiagnostic? At (int offset)
		{
			foreach (var diagnostic in diagnostics) {
				if (offset >= diagnostic.Start && offset <= diagnostic.End)
					return diagnostic;
			}
			return null;
		}

		public void Draw (TextView view, DrawingContext context)
		{
			if (diagnostics.Count == 0 || !view.VisualLinesValid)
				return;
			var length = view.Document.TextLength;
			foreach (var diagnostic in diagnostics) {
				var start = Math.Min (diagnostic.Start, length);
				var end = Math.Min (Math.Max (diagnostic.End, start + 1), length);
				if (end <= start)
					continue;
				var pen = new Pen (ModernTheme.Brush (diagnostic.Severity == DiagnosticSeverity.Error ? "State.Error" : "State.Warning"), 1.2);
				var segment = new TextSegment { StartOffset = start, EndOffset = end };
				foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment (view, segment))
					context.DrawGeometry (null, pen, Wave (rect.BottomLeft, rect.Width));
			}
		}

		internal static StreamGeometry Wave (Point origin, double width)
		{
			var geometry = new StreamGeometry ();
			using var context = geometry.Open ();
			const double Step = 2;
			var y = origin.Y - 1;
			context.BeginFigure (new Point (origin.X, y), false);
			var up = true;
			for (var x = origin.X + Step; x <= origin.X + Math.Max (width, Step * 2); x += Step) {
				context.LineTo (new Point (x, up ? y - Step : y));
				up = !up;
			}
			context.EndFigure (false);
			return geometry;
		}
	}

	static class BraceFolding
	{
		public static IEnumerable<NewFolding> Create (AvaloniaEdit.Document.TextDocument document)
		{
			var foldings = new List<NewFolding> ();
			var openings = new Stack<int> ();
			var text = document.Text;
			var inString = false;
			var inLineComment = false;
			var inBlockComment = false;
			for (var i = 0; i < text.Length; i++) {
				var c = text[i];
				var next = i + 1 < text.Length ? text[i + 1] : '\0';
				if (inLineComment) {
					if (c == '\n')
						inLineComment = false;
					continue;
				}
				if (inBlockComment) {
					if (c == '*' && next == '/') {
						inBlockComment = false;
						i++;
					}
					continue;
				}
				if (inString) {
					if (c == '\\')
						i++;
					else if (c == '"' || c == '\n')
						inString = false;
					continue;
				}
				if (c == '/' && next == '/') {
					inLineComment = true;
				} else if (c == '/' && next == '*') {
					inBlockComment = true;
				} else if (c == '"') {
					inString = true;
				} else if (c == '{') {
					openings.Push (i);
				} else if (c == '}' && openings.Count > 0) {
					var start = openings.Pop ();
					if (document.GetLineByOffset (start).LineNumber < document.GetLineByOffset (i).LineNumber)
						foldings.Add (new NewFolding (start, i + 1));
				}
			}
			foldings.Sort ((a, b) => a.StartOffset.CompareTo (b.StartOffset));
			return foldings;
		}
	}
}
