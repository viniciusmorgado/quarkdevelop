//
// DebugLineRenderer.cs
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

using Avalonia.Media;
using Avalonia;
using AvaloniaEdit.Rendering;
using Quark.Modern.Editor;
using Quark.Modern.Styling;

namespace MonoDevelop.Debugger.Modern
{
	sealed class DebugLineRenderer : IBackgroundRenderer
	{
		readonly ICodeEditorHost editor;

		public DebugLineRenderer (ICodeEditorHost editor) => this.editor = editor;

		public KnownLayer Layer => KnownLayer.Background;

		public void Draw (TextView textView, DrawingContext context)
		{
			if (!textView.VisualLinesValid || textView.Document == null)
				return;
			var glyphs = BreakpointGlyphs.ForFile (editor.FileName);
			if (glyphs.Count > 0) {
				var breakpointBrush = Tint ("State.Error", 0.16);
				foreach (var (line, glyph) in glyphs) {
					if (glyph == BreakpointGlyph.Enabled || glyph == BreakpointGlyph.Conditional)
						Fill (textView, context, line, breakpointBrush);
				}
			}
			if (ExecutionLocation.In (editor.FileName) is { } point)
				Fill (textView, context, point.Line, Tint (point.IsCurrentFrame ? "State.Warning" : "State.Info", 0.28));
		}

		static SolidColorBrush Tint (string token, double opacity) => new SolidColorBrush (ModernTheme.Color (token), opacity);

		static void Fill (TextView textView, DrawingContext context, int line, IBrush brush)
		{
			var visualLine = textView.GetVisualLine (line);
			if (visualLine == null)
				return;
			var top = visualLine.VisualTop - textView.VerticalOffset;
			context.FillRectangle (brush, new Rect (0, top, textView.Bounds.Width, visualLine.Height));
		}
	}
}
