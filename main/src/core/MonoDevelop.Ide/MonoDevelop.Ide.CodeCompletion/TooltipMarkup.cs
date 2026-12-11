//
// TooltipMarkup.cs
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
using System.Globalization;
using System.Text;
using MonoDevelop.Components;

namespace MonoDevelop.Ide.CodeCompletion
{
	public readonly record struct MarkupRun (string Text, HslColor? Foreground, bool Bold, bool Italic, bool Underline, bool Monospace, double Scale);

	public static class TooltipMarkup
	{
		const double SmallStep = 0.85;

		readonly record struct Style (HslColor? Foreground, bool Bold, bool Italic, bool Underline, bool Monospace, double Scale);

		public static IReadOnlyList<MarkupRun> Parse (string markup)
		{
			var runs = new List<MarkupRun> ();
			if (string.IsNullOrEmpty (markup))
				return runs;
			var styles = new Stack<Style> ();
			styles.Push (new Style (null, false, false, false, false, 1));
			var text = new StringBuilder ();
			var position = 0;
			while (position < markup.Length) {
				var c = markup[position];
				if (c == '<') {
					var close = markup.IndexOf ('>', position + 1);
					if (close < 0) {
						text.Append (markup, position, markup.Length - position);
						break;
					}
					Flush (runs, text, styles.Peek ());
					ApplyTag (markup.Substring (position + 1, close - position - 1), styles);
					position = close + 1;
				} else if (c == '&') {
					position = AppendEntity (markup, position, text);
				} else {
					text.Append (c);
					position++;
				}
			}
			Flush (runs, text, styles.Peek ());
			return runs;
		}

		public static string ToPlainText (string markup)
		{
			var result = new StringBuilder ();
			foreach (var run in Parse (markup))
				result.Append (run.Text);
			return result.ToString ();
		}

		static void Flush (List<MarkupRun> runs, StringBuilder text, Style style)
		{
			if (text.Length == 0)
				return;
			runs.Add (new MarkupRun (text.ToString (), style.Foreground, style.Bold, style.Italic, style.Underline, style.Monospace, style.Scale));
			text.Clear ();
		}

		static void ApplyTag (string tag, Stack<Style> styles)
		{
			tag = tag.Trim ();
			if (tag.EndsWith ('/'))
				return;
			if (tag.StartsWith ('/')) {
				if (styles.Count > 1)
					styles.Pop ();
				return;
			}
			var current = styles.Peek ();
			var space = tag.IndexOfAny (new[] { ' ', '\t', '\n' });
			var name = (space < 0 ? tag : tag.Substring (0, space)).ToLowerInvariant ();
			var next = name switch {
				"b" => current with { Bold = true },
				"i" => current with { Italic = true },
				"u" => current with { Underline = true },
				"tt" => current with { Monospace = true },
				"small" => current with { Scale = current.Scale * SmallStep },
				"big" => current with { Scale = current.Scale / SmallStep },
				"span" => ApplySpan (current, space < 0 ? "" : tag.Substring (space + 1)),
				_ => current,
			};
			styles.Push (next);
		}

		static Style ApplySpan (Style style, string attributes)
		{
			foreach (var (name, value) in Attributes (attributes)) {
				switch (name) {
				case "foreground":
				case "fgcolor":
				case "color":
					if (TryParseColor (value, out var color))
						style = style with { Foreground = color };
					break;
				case "weight":
				case "font_weight":
					style = style with { Bold = value is "bold" or "heavy" or "ultrabold" or "semibold" || (int.TryParse (value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight) && weight >= 600) };
					break;
				case "style":
				case "font_style":
					style = style with { Italic = value is "italic" or "oblique" };
					break;
				case "underline":
					style = style with { Underline = value != "none" };
					break;
				case "font_family":
				case "face":
					style = style with { Monospace = value.Contains ("mono", StringComparison.OrdinalIgnoreCase) };
					break;
				case "size":
				case "font_size":
					style = style with { Scale = style.Scale * SizeFactor (value) };
					break;
				}
			}
			return style;
		}

		static double SizeFactor (string value) => value switch {
			"smaller" or "small" => SmallStep,
			"x-small" => SmallStep * SmallStep,
			"xx-small" => SmallStep * SmallStep * SmallStep,
			"larger" or "large" => 1 / SmallStep,
			"x-large" => 1 / (SmallStep * SmallStep),
			_ => 1,
		};

		static IEnumerable<(string Name, string Value)> Attributes (string attributes)
		{
			var position = 0;
			while (position < attributes.Length) {
				var equals = attributes.IndexOf ('=', position);
				if (equals < 0)
					yield break;
				var name = attributes.Substring (position, equals - position).Trim ().ToLowerInvariant ();
				var start = equals + 1;
				while (start < attributes.Length && char.IsWhiteSpace (attributes[start]))
					start++;
				if (start >= attributes.Length)
					yield break;
				var quote = attributes[start];
				string value;
				if (quote == '"' || quote == '\'') {
					var end = attributes.IndexOf (quote, start + 1);
					if (end < 0)
						end = attributes.Length;
					value = attributes.Substring (start + 1, end - start - 1);
					position = end + 1;
				} else {
					var end = start;
					while (end < attributes.Length && !char.IsWhiteSpace (attributes[end]))
						end++;
					value = attributes.Substring (start, end - start);
					position = end;
				}
				yield return (name, value);
			}
		}

		static bool TryParseColor (string value, out HslColor color)
		{
			color = default;
			if (string.IsNullOrEmpty (value) || value[0] != '#')
				return false;
			var hex = value.Substring (1);
			if (hex.Length == 12)
				hex = string.Concat (hex.AsSpan (0, 2), hex.AsSpan (4, 2), hex.AsSpan (8, 2));
			if (hex.Length != 6 && hex.Length != 8)
				return false;
			if (!uint.TryParse (hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number))
				return false;
			var alpha = hex.Length == 8 ? (number & 0xFF) / 255.0 : 1.0;
			if (hex.Length == 8)
				number >>= 8;
			color = new HslColor (((number >> 16) & 0xFF) / 255.0, ((number >> 8) & 0xFF) / 255.0, (number & 0xFF) / 255.0, alpha);
			return true;
		}

		static int AppendEntity (string markup, int position, StringBuilder text)
		{
			var end = markup.IndexOf (';', position + 1);
			if (end < 0 || end - position > 10) {
				text.Append ('&');
				return position + 1;
			}
			var entity = markup.Substring (position + 1, end - position - 1);
			switch (entity) {
			case "lt":
				text.Append ('<');
				break;
			case "gt":
				text.Append ('>');
				break;
			case "amp":
				text.Append ('&');
				break;
			case "quot":
				text.Append ('"');
				break;
			case "apos":
				text.Append ('\'');
				break;
			default:
				if (entity.StartsWith ("#x", StringComparison.OrdinalIgnoreCase) && int.TryParse (entity.AsSpan (2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
					text.Append (char.ConvertFromUtf32 (hex));
				else if (entity.StartsWith ('#') && int.TryParse (entity.AsSpan (1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
					text.Append (char.ConvertFromUtf32 (code));
				else
					text.Append ('&').Append (entity).Append (';');
				break;
			}
			return end + 1;
		}
	}
}
