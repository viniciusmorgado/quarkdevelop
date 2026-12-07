// 
// HslColor.cs
//  
// Author:
//       Mike Krüger <mkrueger@novell.com>
// 
// Copyright (c) 2009 Novell, Inc (http://www.novell.com)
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

namespace MonoDevelop.Components
{
	public struct HslColor : IEquatable<HslColor>
	{
		public double H {
			get;
			set;
		}

		public double S {
			get;
			set;
		}

		public double L {
			get;
			set;
		}

		public double Alpha {
			get;
			set;
		}

		public bool Equals (HslColor other)
		{
			return this.H == other.H && this.S == other.S && this.L == other.L && this.Alpha == other.Alpha;
		}

		public override bool Equals (object obj)
		{
			if (!(obj is HslColor))
				return false;

			return Equals ((HslColor)obj);
		}

		public override int GetHashCode ()
		{
			unchecked {
				return H.GetHashCode () ^ S.GetHashCode () ^ L.GetHashCode () ^ Alpha.GetHashCode ();
			}
		}

		internal void ToRgb (out double r, out double g, out double b)
		{
			if (L == 0) {
				r = g = b = 0;
				return;
			}

			if (S == 0) {
				r = g = b = L;
			} else {
				double temp2 = L <= 0.5 ? L * (1.0 + S) : L + S - (L * S);
				double temp1 = 2.0 * L - temp2;

				r = ConvertVector (temp2, temp1, H + 1.0 / 3.0);
				g = ConvertVector (temp2, temp1, H);
				b = ConvertVector (temp2, temp1, H - 1.0 / 3.0);
			}
		}

		static double ConvertVector (double temp2, double temp1, double x)
		{
			if (x < 0)
				x += 1.0;
			if (x > 1)
				x -= 1.0;
			if (6.0 * x < 1.0)
				return temp1 + (temp2 - temp1) * x * 6.0;
			if (2.0 * x < 1.0)
				return temp2;
			if (3.0 * x < 2.0)
				return (temp1 + (temp2 - temp1) * ((2.0 / 3.0) - x) * 6.0);
			return temp1;
		}

		public static implicit operator Xwt.Drawing.Color (HslColor hsl)
		{
			double r = 0, g = 0, b = 0;
			hsl.ToRgb (out r, out g, out b);
			return new Xwt.Drawing.Color (r, g, b, hsl.Alpha);
		}

		public static implicit operator HslColor (Xwt.Drawing.Color color)
		{
			return new HslColor (color.Red, color.Green, color.Blue, color.Alpha);
		}

#if MAC

		public static implicit operator HslColor (AppKit.NSColor color)
		{
			return new HslColor ((double)color.RedComponent, (double)color.GreenComponent, (double)color.BlueComponent);
		}

		public static implicit operator AppKit.NSColor (HslColor hsl)
		{
			double r = 0, g = 0, b = 0;
			hsl.ToRgb (out r, out g, out b);
			return AppKit.NSColor.FromDeviceRgba ((nfloat)r, (nfloat)g, (nfloat)b, (nfloat)hsl.Alpha);
		}


		public static implicit operator CoreGraphics.CGColor (HslColor hsl)
		{
			double r = 0, g = 0, b = 0;
			hsl.ToRgb (out r, out g, out b);
			return new CoreGraphics.CGColor ((nfloat)r, (nfloat)g, (nfloat)b, (nfloat)hsl.Alpha);
		}
#endif


		public static HslColor FromHsl (double h, double s, double l)
		{
			return new HslColor {
				H = h,
				S = s,
				L = l,
				Alpha = 1.0d
			};
		}

		public uint ToPixel ()
		{
			double r, g, b;
			ToRgb (out r, out g, out b);
			uint rv = (uint)(r * 255);
			uint gv = (uint)(g * 255);
			uint bv = (uint)(b * 255);
			return rv << 16 | gv << 8 | bv;
		}

		public (byte R, byte G, byte B, byte A) ToRgba ()
		{
			double r, g, b;
			ToRgb (out r, out g, out b);
			return ((byte)(r * 255), (byte)(g * 255), (byte) (b * 255), (byte)(Alpha * 255));
		}

		public static HslColor FromPixel (uint pixel)
		{
			var r = ((pixel >> 16) & 0xFF) / 255.0;
			var g = ((pixel >> 8) & 0xFF) / 255.0;
			var b = (pixel & 0xFF) / 255.0;
			return new HslColor (r, g, b);
		}

		public HslColor (double r, double g, double b, double a = 1.0) : this ()
		{
			this.Alpha = a;

			double v = System.Math.Max (r, g);
			v = System.Math.Max (v, b);

			double m = System.Math.Min (r, g);
			m = System.Math.Min (m, b);

			this.L = (m + v) / 2.0;
			if (this.L <= 0.0)
				return;
			double vm = v - m;
			this.S = vm;

			if (this.S > 0.0) {
				this.S /= (this.L <= 0.5) ? (v + m) : (2.0 - v - m);
			} else {
				return;
			}

			double r2 = (v - r) / vm;
			double g2 = (v - g) / vm;
			double b2 = (v - b) / vm;

			if (r == v) {
				this.H = (g == m ? 5.0 + b2 : 1.0 - g2);
			} else if (g == v) {
				this.H = (b == m ? 1.0 + r2 : 3.0 - b2);
			} else {
				this.H = (r == m ? 3.0 + g2 : 5.0 - r2);
			}
			this.H /= 6.0;

		}

		public static HslColor Parse (string color)
		{
			if (color.Length == 9 && color.StartsWith ('#')) {
				double r = ((double)int.Parse (color.Substring (1, 2), System.Globalization.NumberStyles.HexNumber)) / 255.0;
				double g = ((double)int.Parse (color.Substring (3, 2), System.Globalization.NumberStyles.HexNumber)) / 255.0;
				double b = ((double)int.Parse (color.Substring (5, 2), System.Globalization.NumberStyles.HexNumber)) / 255.0;
				double a = ((double)int.Parse (color.Substring (7, 2), System.Globalization.NumberStyles.HexNumber)) / 255.0;
				return new HslColor (r, g, b, a);
			}

			if (!ColorSpec.TryParse (color, out var red, out var green, out var blue))
				return new HslColor (0d, 0d, 0d);
			return new HslColor (red / (double)ushort.MaxValue, green / (double)ushort.MaxValue, blue / (double)ushort.MaxValue);
		}

		public static double Brightness (HslColor c)
		{
			c.ToRgb (out var r, out var g, out var b);
			return System.Math.Sqrt (r * .241 + g * .691 + b * .068);
		}

		public static List<HslColor> GenerateHighlightColors (HslColor backGround, HslColor foreGround, int n)
		{
			double bgH = (backGround.H == 0 && backGround.S == 0) ? 2 / 3.0 : backGround.H;
			var result = new List<HslColor> ();
			for (int i = 0; i < n; i++) {
				double h = bgH + (i + 1.0) / (double)n;

				// for monochromatic backround the h value doesn't matter
				if (i + 1 == n && !(backGround.H == 0 && backGround.S == 0))
					h = bgH + 0.5;

				if (h > 1.0)
					h -= 1.0;

				double s = 0.85;
				double l = 0.5;
				if (backGround.H == 0 && backGround.S == 0 && backGround.L < 0.5)
					l = 0.8;
				result.Add (HslColor.FromHsl (h, s, l));
			}
			return result;
		}

		public override string ToString ()
		{
			return string.Format ("[HslColor: H={0}, S={1}, L={2}, A={3}]", H, S, L, Alpha);
		}

		public string ToPangoString ()
		{
			ToRgb (out var r, out var g, out var b);
			return string.Format ("#{0}{1}{2}",
				((int)(r * 255)).ToString ("x2"),
				((int)(g * 255)).ToString ("x2"),
				((int)(b * 255)).ToString ("x2"));
		}


		public string ToMarkup ()
		{
			if (Alpha == 1.0)
				return ToPangoString ();
			ToRgb (out var r, out var g, out var b);
			return string.Format ("#{0}{1}{2}{3}",
				((int)(r * 255)).ToString ("x2"),
				((int)(g * 255)).ToString ("x2"),
				((int)(b * 255)).ToString ("x2"),
				((int)(Alpha * 255)).ToString ("x2"));
		}
	}

	public static class HslColorExtensions
	{
		/// <summary>
		/// Makes a color lighter or darker
		/// </summary>
		/// <param name='lightAmount'>
		/// Amount of lightness to add. If the value is positive, the color will be lighter,
		/// if negative it will be darker. Value must be between 0 and 1.
		/// </param>
		public static HslColor AddLight (this HslColor color, double lightAmount)
		{
			color.L += lightAmount;
			return color;
		}
	}
}
