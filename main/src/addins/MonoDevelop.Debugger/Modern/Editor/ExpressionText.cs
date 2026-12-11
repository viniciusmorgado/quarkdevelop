//
// ExpressionText.cs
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

namespace MonoDevelop.Debugger.Modern
{
	static class ExpressionText
	{
		public static string At (string text, int offset)
		{
			if (string.IsNullOrEmpty (text))
				return null;
			offset = System.Math.Clamp (offset, 0, text.Length);
			var start = offset;
			while (start > 0 && IsExpressionChar (text[start - 1]))
				start--;
			var end = offset;
			while (end < text.Length && IsIdentifierChar (text[end]))
				end++;
			while (start < end && (text[start] == '.' || char.IsDigit (text[start])))
				start++;
			return end > start ? text.Substring (start, end - start) : null;
		}

		static bool IsIdentifierChar (char c) => char.IsLetterOrDigit (c) || c == '_' || c == '@';

		static bool IsExpressionChar (char c) => IsIdentifierChar (c) || c == '.';
	}
}
