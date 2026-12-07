//
// NeutralValueTests.cs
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


using System.Collections.Generic;
using System.Linq;
using System.Text;
using MonoDevelop.Components;
using MonoDevelop.Ide;
using NUnit.Framework;

#pragma warning disable CS0612

namespace Quark.Gtk.Tests
{
	using Gtk = global::Gtk;

	[TestFixture]
	public class NeutralValueTests
	{
		static IEnumerable<string> ColorSpecs ()
		{
			foreach (var name in ColorSpec.Names) {
				yield return name;
				yield return name.ToUpperInvariant ();
				yield return " " + name;
				yield return name + " ";
				yield return string.Join (" ", name.ToCharArray ());
				yield return name + "x";
				yield return name.Substring (1);
			}
			yield return "AliceBlue";
			yield return "Alice  Blue";
			yield return "debianred";
			yield return "Khaki";
			yield return "red\0blue";
			yield return "";
			yield return " ";
			yield return "#";
			yield return "\tred";
			var digits = "0123456789abcdefABCDEF";
			for (int length = 1; length <= 13; length++) {
				if (length == 8)
					continue;
				for (int seed = 0; seed < 40; seed++) {
					var hex = new StringBuilder ("#");
					for (int i = 0; i < length; i++)
						hex.Append (digits[(seed * 7 + i * 13 + length) % digits.Length]);
					yield return hex.ToString ();
				}
				yield return "#" + new string ('g', length);
				yield return "#" + new string ('f', length);
				yield return "#" + new string ('0', length);
			}
			yield return "#12\0456";
			yield return "#éé";
		}

		[Test]
		public void HslColorParseMatchesGdk ()
		{
			var specs = ColorSpecs ().ToList ();
			Assert.That (ColorSpec.Names.Count (), Is.EqualTo (666));
			foreach (var spec in specs) {
				var gdk = new Gdk.Color (0, 0, 0);
				Gdk.Color.Parse (spec, ref gdk);
				var expected = new HslColor (gdk.Red / (double)ushort.MaxValue, gdk.Green / (double)ushort.MaxValue, gdk.Blue / (double)ushort.MaxValue);
				var actual = HslColor.Parse (spec);
				Assert.That ((actual.H, actual.S, actual.L, actual.Alpha), Is.EqualTo ((expected.H, expected.S, expected.L, expected.Alpha)), spec);
			}
		}

		static IEnumerable<string> MarkupTexts ()
		{
			yield return null;
			yield return "";
			yield return "<b>&amp; 'quoted' \"double\"</b>";
			yield return "tab\tline\nreturn\r";
			yield return "emoji \U0001F600 pair";
			yield return "lone \uD800 high";
			yield return "lone \uDC00 low";
			yield return "nul\0after";
			yield return "accent é ü 中";
			var all = new StringBuilder ();
			for (int c = 1; c < 0x300; c++)
				all.Append ((char)c);
			yield return all.ToString ();
		}

		[Test]
		public void TextMarkupEscapeMatchesGLib ()
		{
			foreach (var text in MarkupTexts ())
				Assert.That (TextMarkup.Escape (text), Is.EqualTo (GLib.Markup.EscapeText (text)), text);
		}

		[Test]
		public void StockIconSizeMatchesGtkIconSize ()
		{
			var gtk = System.Enum.GetValues<Gtk.IconSize> ().Select (s => ((int)s, s.ToString ()));
			var neutral = System.Enum.GetValues<StockIconSize> ().Select (s => ((int)s, s.ToString ()));
			Assert.That (neutral, Is.EqualTo (gtk));
		}
	}
}
