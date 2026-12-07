//
// SkiaText.cs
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
using SkiaSharp;
using Xwt;
using Xwt.Backends;
using Xwt.Drawing;

namespace Quark.Modern.Drawing
{
	sealed record SkiaFont (string Family, double Size, FontStyle Style, FontWeight Weight, FontStretch Stretch)
	{
		const double PointsToPixels = 96.0 / 72.0;

		public SKFont CreateSkFont ()
		{
			var slant = Style switch {
				FontStyle.Italic => SKFontStyleSlant.Italic,
				FontStyle.Oblique => SKFontStyleSlant.Oblique,
				_ => SKFontStyleSlant.Upright,
			};
			var typeface = SKTypeface.FromFamilyName (Family, (int)Weight, (int)Stretch + 1, slant) ?? SKTypeface.Default;
			return new SKFont (typeface, (float)(Size * PointsToPixels)) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias };
		}
	}

	sealed class SkiaFontBackendHandler : FontBackendHandler
	{
		public const string UserInterfaceFamily = "Inter";
		public const string CodeFamily = "JetBrains Mono NL";
		public const double UserInterfaceSize = 9.75;

		static SkiaFont F (object handle) => (SkiaFont)handle;

		public override object GetSystemDefaultFont () => new SkiaFont (UserInterfaceFamily, UserInterfaceSize, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);

		public override object GetSystemDefaultMonospaceFont () => new SkiaFont (CodeFamily, UserInterfaceSize, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);

		public override object GetSystemDefaultSansSerifFont () => GetSystemDefaultFont ();

		public override IEnumerable<string> GetInstalledFonts () => SKFontManager.Default.FontFamilies.Append (UserInterfaceFamily).Append (CodeFamily).Distinct ();

		public override IEnumerable<KeyValuePair<string, object>> GetAvailableFamilyFaces (string family)
		{
			yield return new KeyValuePair<string, object> ("Regular", new SkiaFont (family, UserInterfaceSize, FontStyle.Normal, FontWeight.Normal, FontStretch.Normal));
			yield return new KeyValuePair<string, object> ("Bold", new SkiaFont (family, UserInterfaceSize, FontStyle.Normal, FontWeight.Bold, FontStretch.Normal));
		}

		public override object Create (string fontName, double size, FontStyle style, FontWeight weight, FontStretch stretch) => new SkiaFont (fontName, size, style, weight, stretch);

		public override bool RegisterFontFromFile (string fontPath) => SKTypeface.FromFile (fontPath) != null;

		public override object Copy (object handle) => F (handle) with { };

		public override object SetSize (object handle, double size) => F (handle) with { Size = size };

		public override object SetFamily (object handle, string family) => F (handle) with { Family = family };

		public override object SetStyle (object handle, FontStyle style) => F (handle) with { Style = style };

		public override object SetWeight (object handle, FontWeight weight) => F (handle) with { Weight = weight };

		public override object SetStretch (object handle, FontStretch stretch) => F (handle) with { Stretch = stretch };

		public override double GetSize (object handle) => F (handle).Size;

		public override string GetFamily (object handle) => F (handle).Family;

		public override FontStyle GetStyle (object handle) => F (handle).Style;

		public override FontWeight GetWeight (object handle) => F (handle).Weight;

		public override FontStretch GetStretch (object handle) => F (handle).Stretch;
	}

	sealed class SkiaTextLayout
	{
		public string Text { get; set; } = "";

		public SkiaFont Font { get; set; }

		public double Width { get; set; } = -1;

		public double Height { get; set; } = -1;

		public Alignment Alignment { get; set; }

		public List<TextAttribute> Attributes { get; } = new List<TextAttribute> ();

		public SKFont CreateFont () => (Font ?? (SkiaFont)new SkiaFontBackendHandler ().GetSystemDefaultFont ()).CreateSkFont ();

		public IReadOnlyList<(int Start, string Text)> Lines (SKFont font)
		{
			var result = new List<(int, string)> ();
			var offset = 0;
			foreach (var paragraph in Text.Split ('\n')) {
				if (Width <= 0) {
					result.Add ((offset, paragraph));
				} else {
					var start = 0;
					while (start < paragraph.Length) {
						var count = (int)font.BreakText (paragraph.AsSpan (start), (float)Width);
						count = Math.Max (1, count);
						if (start + count < paragraph.Length) {
							var space = paragraph.LastIndexOf (' ', start + count - 1, count);
							if (space > start)
								count = space - start + 1;
						}
						result.Add ((offset + start, paragraph.Substring (start, count)));
						start += count;
					}
					if (paragraph.Length == 0)
						result.Add ((offset, ""));
				}
				offset += paragraph.Length + 1;
			}
			return result;
		}

		public static double LineHeight (SKFont font) => font.Spacing;

		public Size Measure ()
		{
			using var font = CreateFont ();
			var lines = Lines (font);
			var width = lines.Count == 0 ? 0 : lines.Max (l => font.MeasureText (l.Text));
			var height = lines.Count * LineHeight (font);
			if (Height > 0)
				height = Math.Min (height, Height);
			return new Size (Math.Ceiling (width), Math.Ceiling (height));
		}

		public void Draw (SKCanvas canvas, SKColor color, double x, double y)
		{
			using var font = CreateFont ();
			using var paint = new SKPaint { IsAntialias = true, Color = color };
			var top = y - font.Metrics.Ascent;
			foreach (var line in Lines (font)) {
				if (Height > 0 && top - y > Height)
					break;
				var lineWidth = font.MeasureText (line.Text);
				var left = Alignment switch {
					Alignment.Center when Width > 0 => x + (Width - lineWidth) / 2,
					Alignment.End when Width > 0 => x + Width - lineWidth,
					_ => x,
				};
				canvas.DrawText (line.Text, (float)left, (float)top, SKTextAlign.Left, font, paint);
				top += LineHeight (font);
			}
		}
	}

	sealed class SkiaTextLayoutBackendHandler : TextLayoutBackendHandler
	{
		static SkiaTextLayout L (object backend) => (SkiaTextLayout)backend;

		public override object Create () => new SkiaTextLayout ();

		public override void SetWidth (object backend, double value) => L (backend).Width = value;

		public override void SetHeight (object backend, double value) => L (backend).Height = value;

		public override void SetText (object backend, string text) => L (backend).Text = text ?? "";

		public override void SetFont (object backend, Font font) => L (backend).Font = (SkiaFont)Toolkit.GetBackend (font);

		public override void SetTrimming (object backend, TextTrimming textTrimming)
		{
		}

		public override void SetAlignment (object backend, Alignment alignment) => L (backend).Alignment = alignment;

		public override Size GetSize (object backend) => L (backend).Measure ();

		public override int GetIndexFromCoordinates (object backend, double x, double y)
		{
			var layout = L (backend);
			using var font = layout.CreateFont ();
			var lines = layout.Lines (font);
			if (lines.Count == 0)
				return 0;
			var index = Math.Clamp ((int)(y / SkiaTextLayout.LineHeight (font)), 0, lines.Count - 1);
			var line = lines[index];
			for (var i = 1; i <= line.Text.Length; i++) {
				if (font.MeasureText (line.Text.AsSpan (0, i)) > x)
					return line.Start + i - 1;
			}
			return line.Start + line.Text.Length;
		}

		public override Point GetCoordinateFromIndex (object backend, int index)
		{
			var layout = L (backend);
			using var font = layout.CreateFont ();
			var lines = layout.Lines (font);
			for (var i = lines.Count - 1; i >= 0; i--) {
				if (index >= lines[i].Start) {
					var column = Math.Min (index - lines[i].Start, lines[i].Text.Length);
					return new Point (font.MeasureText (lines[i].Text.AsSpan (0, column)), i * SkiaTextLayout.LineHeight (font));
				}
			}
			return Point.Zero;
		}

		public override double GetBaseline (object backend)
		{
			using var font = L (backend).CreateFont ();
			return -font.Metrics.Ascent;
		}

		public override double GetMeanline (object backend)
		{
			using var font = L (backend).CreateFont ();
			return -font.Metrics.Ascent - font.Metrics.XHeight;
		}

		public override void AddAttribute (object backend, TextAttribute attribute) => L (backend).Attributes.Add (attribute);

		public override void ClearAttributes (object backend) => L (backend).Attributes.Clear ();
	}
}
