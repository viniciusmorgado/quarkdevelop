//
// ModernTextEditorView.Indentation.cs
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

#pragma warning disable CS0618

using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView
	{
		string EolMarker => options?.OverrideDocumentEolMarker == true && !string.IsNullOrEmpty (options.DefaultEolMarker)
			? options.DefaultEolMarker
			: document.GetEolMarker ();

		IndentStyle IndentStyle => options?.IndentStyle ?? IndentStyle.Smart;

		internal void InsertNewLine ()
		{
			using (OpenUndoGroup ()) {
				DeleteSelectionForNewLine ();
				if (IndentStyle == IndentStyle.None)
					InsertAtCaret (EolMarker);
				else if (IndentationTracker != null && IndentStyle != IndentStyle.Auto)
					InsertNewLineWithTracker ();
				else
					InsertNewLineKeepingIndentation ();
			}
		}

		void DeleteSelectionForNewLine ()
		{
			if (!IsSomethingSelected)
				return;
			var range = SelectionRange;
			surface.TextArea.ClearSelection ();
			document.RemoveText (range.Offset, range.Length);
			CaretOffset = range.Offset;
		}

		void InsertNewLineKeepingIndentation ()
		{
			var line = document.GetLineByOffset (CaretOffset);
			var indentation = document.GetLineIndent (line);
			var column = CaretOffset - line.Offset;
			InsertAtCaret (column >= indentation.Length ? EolMarker + indentation : EolMarker);
		}

		void InsertNewLineWithTracker ()
		{
			var line = document.GetLineByOffset (CaretOffset).LineNumber;
			var indentation = IndentationTracker.GetIndentationString (line);
			InsertAtCaret (EolMarker);
			var newLine = document.GetLineByOffset (CaretOffset);
			if (newLine.LineNumber != line + 1 || CaretOffset != newLine.Offset)
				return;
			var calculated = IndentationTracker.GetIndentationString (newLine.LineNumber);
			if (!string.IsNullOrEmpty (calculated))
				indentation = calculated;
			if (indentation != document.GetLineIndent (newLine))
				InsertAtCaret (indentation);
		}

		void InsertAtCaret (string text)
		{
			var offset = CaretOffset;
			document.InsertText (offset, text);
			CaretOffset = offset + text.Length;
		}
	}
}
