//
// MarkerRenderer.cs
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
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Highlighting;
using MonoDevelop.Ide.FindInFiles;
using AvaloniaTextSegment = AvaloniaEdit.Document.TextSegment;
using HslColor = MonoDevelop.Components.HslColor;

namespace Quark.Modern.Editor
{
	sealed class MarkerColors
	{
		readonly Func<EditorTheme> theme;

		public MarkerColors (Func<EditorTheme> theme) => this.theme = theme;

		public Color Get (string key, Color fallback)
		{
			var current = theme ();
			if (current != null && current.TryGetColor (key, out var color))
				return ToColor (color);
			return fallback;
		}

		public static Color ToColor (HslColor color)
		{
			var (r, g, b, a) = color.ToRgba ();
			return Color.FromArgb (a, r, g, b);
		}

		public static IBrush Brush (Color color) => new SolidColorBrush (color);

		public static Color WithAlpha (Color color, double alpha) => Color.FromArgb ((byte)Math.Clamp (color.A * alpha, 0, 255), color.R, color.G, color.B);
	}

	sealed class MarkerRenderer : IBackgroundRenderer
	{
		const double BubblePadding = 6;
		const double BubbleGap = 16;

		static readonly Color ErrorFallback = Color.FromRgb (0xE0, 0x40, 0x40);
		static readonly Color WarningFallback = Color.FromRgb (0xD0, 0x9A, 0x20);
		static readonly Color SuggestionFallback = Color.FromRgb (0x50, 0x90, 0xD0);
		static readonly Color UsageFallback = Color.FromArgb (0x40, 0x80, 0x80, 0x80);
		static readonly Color LinkFallback = Color.FromRgb (0x40, 0x80, 0xE0);

		readonly ModernTextEditorView owner;
		readonly MarkerColors colors;

		public MarkerRenderer (ModernTextEditorView owner, MarkerColors colors)
		{
			this.owner = owner;
			this.colors = colors;
		}

		public KnownLayer Layer => KnownLayer.Selection;

		public void Draw (TextView textView, DrawingContext context)
		{
			if (!textView.VisualLinesValid || textView.VisualLines.Count == 0 || textView.Document == null)
				return;
			var first = textView.VisualLines[0].FirstDocumentLine.Offset;
			var last = textView.VisualLines[^1].LastDocumentLine.EndOffset;
			var length = textView.Document.TextLength;
			DrawLineMarkers (textView, context);
			foreach (var marker in owner.SegmentMarkers) {
				if (!marker.IsVisible || marker.EndOffset < first || marker.Offset > last)
					continue;
				DrawSegmentMarker (textView, context, marker, length);
			}
			DrawBraceMatch (textView, context, length);
			DrawMessageBubbles (textView, context);
		}

		void DrawSegmentMarker (TextView textView, DrawingContext context, ITextSegmentMarker marker, int length)
		{
			switch (marker) {
			case ModernUsageMarker usage:
				Fill (textView, context, usage.Offset, usage.EndOffset, length, UsageColor (usage.Usage));
				break;
			case ModernErrorMarker error:
				Wave (textView, context, error.Offset, error.EndOffset, length, error.Error.ErrorType == MonoDevelop.Ide.TypeSystem.ErrorType.Warning
					? colors.Get (EditorThemeColors.UnderlineWarning, WarningFallback)
					: colors.Get (EditorThemeColors.UnderlineError, ErrorFallback));
				break;
			case ModernLinkMarker link:
				if (!link.OnlyShowLinkOnHover || owner.HoveredLink == link)
					Underline (textView, context, link.Offset, link.EndOffset, length, colors.Get (EditorThemeColors.Link, LinkFallback), null);
				break;
			case ModernGenericSegmentMarker generic:
				DrawGeneric (textView, context, generic, length);
				break;
			}
		}

		void DrawGeneric (TextView textView, DrawingContext context, ModernGenericSegmentMarker marker, int length)
		{
			var color = marker.HasColor ? MarkerColors.ToColor (marker.Color) : colors.Get (EditorThemeColors.UnderlineSuggestion, SuggestionFallback);
			switch (marker.Effect) {
			case TextSegmentMarkerEffect.WavedLine:
				Wave (textView, context, marker.Offset, marker.EndOffset, length, color);
				break;
			case TextSegmentMarkerEffect.DottedLine:
				Underline (textView, context, marker.Offset, marker.EndOffset, length, color, new DashStyle (new double[] { 1, 2 }, 0));
				break;
			case TextSegmentMarkerEffect.Underline:
				Underline (textView, context, marker.Offset, marker.EndOffset, length, color, null);
				break;
			case TextSegmentMarkerEffect.Background:
				Fill (textView, context, marker.Offset, marker.EndOffset, length, marker.HasColor ? color : colors.Get (EditorThemeColors.UsagesRectangle, UsageFallback));
				break;
			}
		}

		Color UsageColor (MonoDevelop.Ide.Editor.Extension.Usage usage)
		{
			var fallback = colors.Get (EditorThemeColors.UsagesRectangle, UsageFallback);
			if ((usage.UsageType & ReferenceUsageType.Write) != 0 || (usage.UsageType & ReferenceUsageType.Declaration) != 0) {
				var changing = colors.Get (EditorThemeColors.ChangingUsagesRectangle, fallback);
				return changing.A == 0 ? fallback : changing;
			}
			return fallback;
		}

		void DrawLineMarkers (TextView textView, DrawingContext context)
		{
			foreach (var marker in owner.LineMarkers) {
				if (!marker.IsVisible)
					continue;
				var line = marker.Line;
				if (line == null)
					continue;
				var visualLine = textView.GetVisualLine (line.LineNumber);
				if (visualLine == null)
					continue;
				switch (marker) {
				case ModernUrlLineMarker url:
					var start = line.Offset + Math.Clamp (url.StartColumn, 0, line.Length);
					var end = line.Offset + Math.Clamp (url.EndColumn, 0, line.Length);
					Underline (textView, context, start, end, textView.Document.TextLength, colors.Get (EditorThemeColors.Link, LinkFallback), null);
					break;
				case ModernPlainLineMarker plain when plain.Kind == ModernPlainLineMarker.Separator:
					var y = Math.Round (visualLine.VisualTop + visualLine.Height - textView.ScrollOffset.Y) - 0.5;
					var pen = new Pen (MarkerColors.Brush (colors.Get (EditorThemeColors.FoldLine, Colors.Gray)), 1);
					context.DrawLine (pen, new Point (0, y), new Point (textView.Bounds.Width, y));
					break;
				case ModernDebugLineMarker debug:
					var debugStart = Math.Clamp (debug.Offset, 0, textView.Document.TextLength);
					var debugEnd = Math.Clamp (debug.Offset + Math.Max (1, debug.Length), debugStart, textView.Document.TextLength);
					Fill (textView, context, debugStart, debugEnd, textView.Document.TextLength, colors.Get (EditorThemeColors.DebuggerCurrentLineMarker, WarningFallback));
					break;
				}
			}
		}

		void DrawBraceMatch (TextView textView, DrawingContext context, int length)
		{
			if (owner.BraceMatch is not { } match)
				return;
			var color = colors.Get (EditorThemeColors.BracketsForeground, Colors.Gray);
			var brush = MarkerColors.Brush (MarkerColors.WithAlpha (color, 0.25));
			var pen = new Pen (MarkerColors.Brush (MarkerColors.WithAlpha (color, 0.8)), 1);
			foreach (var segment in new[] { match.LeftSegment, match.RightSegment }) {
				if (segment == null)
					continue;
				foreach (var rect in Rects (textView, segment.Offset, segment.EndOffset, length))
					context.DrawRectangle (brush, pen, rect.Deflate (0.5));
			}
		}

		void DrawMessageBubbles (TextView textView, DrawingContext context)
		{
			var bubbles = owner.LineMarkers.OfType<ModernMessageBubbleMarker> ().Where (bubble => bubble.IsVisible && bubble.PrimaryTask != null).ToList ();
			if (bubbles.Count == 0)
				return;
			var typeface = new Typeface (owner.Surface.FontFamily);
			var fontSize = Math.Max (8, owner.Surface.FontSize - 1);
			foreach (var bubble in bubbles) {
				var line = bubble.Line;
				if (line == null)
					continue;
				var visualLine = textView.GetVisualLine (line.LineNumber);
				if (visualLine == null)
					continue;
				var isError = bubble.IsError;
				var accent = isError ? colors.Get (EditorThemeColors.UnderlineError, ErrorFallback) : colors.Get (EditorThemeColors.UnderlineWarning, WarningFallback);
				var text = bubble.TaskCount > 1 ? $"{bubble.PrimaryTask.Description}  (+{bubble.TaskCount - 1})" : bubble.PrimaryTask.Description;
				var formatted = new FormattedText (text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, fontSize, MarkerColors.Brush (accent));
				var end = visualLine.GetVisualPosition (visualLine.VisualLength, VisualYPosition.LineTop);
				var x = end.X - textView.ScrollOffset.X + BubbleGap;
				var y = visualLine.VisualTop - textView.ScrollOffset.Y;
				var height = visualLine.Height;
				var rect = new Rect (x, y + 1, formatted.Width + BubblePadding * 2, Math.Max (1, height - 2));
				context.DrawRectangle (MarkerColors.Brush (MarkerColors.WithAlpha (accent, 0.14)), null, rect, 3, 3);
				context.DrawRectangle (MarkerColors.Brush (accent), null, new Rect (rect.X, rect.Y, 2, rect.Height));
				context.DrawText (formatted, new Point (rect.X + BubblePadding, y + (height - formatted.Height) / 2));
			}
		}

		internal static IEnumerable<Rect> Rects (TextView textView, int start, int end, int length)
		{
			start = Math.Clamp (start, 0, length);
			end = Math.Clamp (end, start, length);
			if (end <= start)
				return Enumerable.Empty<Rect> ();
			return BackgroundGeometryBuilder.GetRectsForSegment (textView, new AvaloniaTextSegment { StartOffset = start, EndOffset = end });
		}

		static void Fill (TextView textView, DrawingContext context, int start, int end, int length, Color color)
		{
			var brush = MarkerColors.Brush (color);
			foreach (var rect in Rects (textView, start, end, length))
				context.DrawRectangle (brush, null, rect);
		}

		static void Wave (TextView textView, DrawingContext context, int start, int end, int length, Color color)
		{
			if (end <= start)
				end = start + 1;
			var pen = new Pen (MarkerColors.Brush (color), 1.2);
			foreach (var rect in Rects (textView, start, end, length))
				context.DrawGeometry (null, pen, WaveGeometry (rect.BottomLeft, rect.Width));
		}

		internal static StreamGeometry WaveGeometry (Point origin, double width)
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

		static void Underline (TextView textView, DrawingContext context, int start, int end, int length, Color color, IDashStyle dash)
		{
			var pen = new Pen (MarkerColors.Brush (color), 1) { DashStyle = dash };
			foreach (var rect in Rects (textView, start, end, length)) {
				var y = Math.Round (rect.Bottom) - 0.5;
				context.DrawLine (pen, new Point (rect.Left, y), new Point (rect.Right, y));
			}
		}
	}

	sealed class GrayOutTransformer : DocumentColorizingTransformer
	{
		readonly ModernTextEditorView owner;

		public GrayOutTransformer (ModernTextEditorView owner) => this.owner = owner;

		protected override void ColorizeLine (AvaloniaEdit.Document.DocumentLine line)
		{
			foreach (var marker in owner.SegmentMarkers) {
				if (marker is not ModernGenericSegmentMarker { Effect: TextSegmentMarkerEffect.GrayOut } grayOut || !grayOut.IsVisible)
					continue;
				var start = Math.Max (grayOut.Offset, line.Offset);
				var end = Math.Min (grayOut.EndOffset, line.EndOffset);
				if (end <= start)
					continue;
				ChangeLinePart (start, end, element => {
					if (element.TextRunProperties.ForegroundBrush is ISolidColorBrush solid)
						element.TextRunProperties.SetForegroundBrush (new SolidColorBrush (MarkerColors.WithAlpha (solid.Color, 0.5)));
				});
			}
		}
	}
}
