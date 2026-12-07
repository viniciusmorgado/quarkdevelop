//
// TextMarkup.cs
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


using System.Globalization;
using System.Text;

namespace MonoDevelop.Ide
{
	public static class TextMarkup
	{
		public static string Escape (string text)
		{
			if (text == null)
				return string.Empty;
			var end = text.IndexOf ('\0');
			if (end < 0)
				end = text.Length;
			var result = new StringBuilder (end);
			for (int i = 0; i < end; i++) {
				var c = text[i];
				switch (c) {
				case '&':
					result.Append ("&amp;");
					break;
				case '<':
					result.Append ("&lt;");
					break;
				case '>':
					result.Append ("&gt;");
					break;
				case '\'':
					result.Append ("&apos;");
					break;
				case '"':
					result.Append ("&quot;");
					break;
				default:
					if (char.IsHighSurrogate (c) && i + 1 < end && char.IsLowSurrogate (text[i + 1])) {
						result.Append (c).Append (text[++i]);
					} else if (char.IsSurrogate (c)) {
						result.Append ('�');
					} else if (IsEscapedControl (c)) {
						result.Append ("&#x").Append (((int)c).ToString ("x", CultureInfo.InvariantCulture)).Append (';');
					} else {
						result.Append (c);
					}
					break;
				}
			}
			return result.ToString ();
		}

		static bool IsEscapedControl (char c) =>
			(c >= '\x1' && c <= '\x8') ||
			(c >= '\xb' && c <= '\xc') ||
			(c >= '\xe' && c <= '\x1f') ||
			(c >= '\x7f' && c <= '\x84') ||
			(c >= '\x86' && c <= '\x9f');
	}
}
