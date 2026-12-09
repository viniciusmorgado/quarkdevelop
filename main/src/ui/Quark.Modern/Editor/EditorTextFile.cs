//
// EditorTextFile.cs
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
using AvaloniaEdit.Document;
using MonoDevelop.Core;
using MonoDevelop.Projects.Text;

namespace Quark.Modern.Editor
{
	sealed class EditorTextFile : ITextFile
	{
		readonly TextDocument document;

		public EditorTextFile (TextDocument document, FilePath name)
		{
			this.document = document;
			Name = name;
		}

		public FilePath Name { get; }

		public string Text => document.Text;

		public int Length => document.TextLength;

		public string GetText (int startPosition, int endPosition)
		{
			var start = Math.Clamp (startPosition, 0, document.TextLength);
			var end = Math.Clamp (endPosition, start, document.TextLength);
			return document.GetText (start, end - start);
		}

		public char GetCharAt (int position) => document.GetCharAt (position);

		public int GetPositionFromLineColumn (int line, int column)
		{
			if (line > document.LineCount)
				return document.TextLength;
			var documentLine = document.GetLineByNumber (Math.Max (line, 1));
			return documentLine.Offset + Math.Clamp (column - 1, 0, documentLine.Length);
		}

		public void GetLineColumnFromPosition (int position, out int line, out int column)
		{
			var location = document.GetLocation (Math.Clamp (position, 0, document.TextLength));
			line = location.Line;
			column = location.Column;
		}
	}
}
