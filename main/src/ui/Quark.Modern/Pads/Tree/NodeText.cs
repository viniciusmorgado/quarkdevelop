//
// NodeText.cs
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

using System.Net;
using System.Text;

namespace Quark.Modern.Pads.Tree
{
	static class NodeText
	{
		public static string ToPlain (string markup)
		{
			if (string.IsNullOrEmpty (markup))
				return "";
			if (markup.IndexOf ('<') < 0)
				return markup.IndexOf ('&') < 0 ? markup : WebUtility.HtmlDecode (markup);
			var text = new StringBuilder (markup.Length);
			var inTag = false;
			foreach (var c in markup) {
				if (c == '<')
					inTag = true;
				else if (c == '>')
					inTag = false;
				else if (!inTag)
					text.Append (c);
			}
			return WebUtility.HtmlDecode (text.ToString ());
		}
	}
}
