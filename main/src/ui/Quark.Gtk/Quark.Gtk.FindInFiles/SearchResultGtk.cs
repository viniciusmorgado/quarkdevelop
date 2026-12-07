//
// SearchResultGtk.cs
//
// Author:
//   Mike Krüger <mkrueger@novell.com>
//
// Copyright (C) 2008 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System;
using System.Threading;
using System.Threading.Tasks;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Core;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor;
using Quark.Gtk.Editor;
using MonoDevelop.Ide.Editor.Highlighting;
using MonoDevelop.Ide.TypeSystem;

namespace Quark.Gtk.FindInFiles
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide.FindInFiles;
	using MonoDevelop.Ide;

	static class SearchResultGtkExtensions
	{
		extension(SearchResult result)
		{
			internal int GetLineNumber (SearchResultWidget widget)
			{
				if (!result.location.HasValue)
					FillLineCache (result, widget);
				return result.location.Value.Line;
			}

			internal DocumentLocation GetLocation (SearchResultWidget widget)
			{
				if (!result.location.HasValue)
					FillLineCache (result, widget);
				return result.location.Value;
			}

			internal string GetCopyData (SearchResultWidget widget)
			{
				if (result.copyData == null)
					FillCache (result, widget).Ignore ();
				return result.copyData;
			}

			internal string GetMarkup (SearchResultWidget widget, bool isSelected)
			{
				if (result.markup == null)
					FillCache (result, widget).Ignore ();
				return isSelected ? result.selectedMarkup : result.markup;
			}
		}

		static void FillLineCache (SearchResult result, SearchResultWidget widget)
		{
			if (result.location != null)
				return;
			result.location = DocumentLocation.Empty;
			var doc = result.GetDocument ();
			if (doc == null) {
				return;
			}
			int lineNr = doc.OffsetToLineNumber (result.Offset);
			var line = doc.GetLine (lineNr);
			if (line != null) {
				result.location = new DocumentLocation (lineNr, result.Offset - line.Offset + 1);
			}
		}

		static async Task FillCache (SearchResult result, SearchResultWidget widget)
		{
			FillLineCache (result, widget);
			result.copyData = "";
			result.markup = result.selectedMarkup = "";

			try {
				var doc = result.GetDocument ();
				if (doc == null) {
					return;
				}

				var lineNr = result.location.Value.Line;
				var line = doc.GetLine (lineNr);
				if (line != null) {
					result.location = new DocumentLocation (lineNr, result.Offset - line.Offset + 1);
					result.copyData = $"{result.FileName} ({result.location.Value.Line}, {result.location.Value.Column}):{doc.GetTextAt (line.Offset, line.Length)}";
					result.markup = await CreateMarkupAsync (result, widget, doc, line);
					widget.QueueDraw ();
				}
			} catch (Exception e) {
				LoggingService.LogError ("Error while getting search result", e);
			}
		}

		static async Task<string> CreateMarkupAsync (SearchResult result, SearchResultWidget widget, TextEditor doc, MonoDevelop.Ide.Editor.IDocumentLine line)
		{
			int startIndex = 0, endIndex = 0;

			int indent = line.GetIndentation (doc).Length;
			string lineText;
			int col = result.Offset - line.Offset;
			int markupStartOffset = 0;
			bool trimStart = false, trimEnd = false;
			int length;
			if (col < indent) {
				trimEnd = line.Length > SearchResult.maximumMarkupLength;
				length = Math.Min (SearchResult.maximumMarkupLength, line.Length);
				// search result contained part of the indent.
				lineText = doc.GetTextAt (line.Offset, length);
			} else {
				// if not crop the indent
				length = line.Length - indent;
				if (length > SearchResult.maximumMarkupLength) {
					markupStartOffset = Math.Min (Math.Max (0, col - indent - SearchResult.maximumMarkupLength / 2), line.Length - SearchResult.maximumMarkupLength);
					trimEnd = markupStartOffset + SearchResult.maximumMarkupLength < line.Length;
					trimStart = markupStartOffset > 0;
					length = SearchResult.maximumMarkupLength;
				}
				lineText = doc.GetTextAt (line.Offset + markupStartOffset + indent, length);
				col -= indent;
			}
			if (col >= 0) {
				uint start;
				uint end;
				try {
					start = (uint)SearchResult.TranslateIndexToUTF8 (lineText, col - markupStartOffset);
					end = (uint)SearchResult.TranslateIndexToUTF8 (lineText, Math.Min (lineText.Length, col - markupStartOffset + result.Length));
				} catch (Exception e) {
					LoggingService.LogError ("Exception while translating index to utf8 (column was:" + col + " search result length:" + result.Length + " line text:" + lineText + ")", e);
					return "";
				}
				startIndex = (int)start;
				endIndex = (int)end;
			}

			var tabSize = doc.Options.TabSize;
			result.markup = result.selectedMarkup = result.markup = Ambience.EscapeText (lineText);

			var searchColor = result.GetBackgroundMarkerColor (widget.HighlightStyle);

			var selectedSearchColor = widget.GetStyleBase (Gtk.StateType.Selected);
			selectedSearchColor = searchColor.AddLight (-0.2).ToGdkColor ();
			double b1 = HslColor.Brightness (searchColor);
			double b2 = HslColor.Brightness (SearchResultWidget.AdjustColor (widget.GetStyleBase (Gtk.StateType.Normal), SyntaxHighlightingService.GetColor (widget.HighlightStyle, EditorThemeColors.Foreground).ToGdkColor ()));
			// selected
			result.markup = SearchResult.FormatMarkup (PangoHelper.ColorMarkupBackground (result.selectedMarkup, (int)startIndex, (int)endIndex, searchColor), trimStart, trimEnd, tabSize);
			result.selectedMarkup = SearchResult.FormatMarkup (PangoHelper.ColorMarkupBackground (result.selectedMarkup, (int)startIndex, (int)endIndex, selectedSearchColor.ToHslColor ()), trimStart, trimEnd, tabSize);

			string newMarkup;
			using (var markupTimeoutSource = new CancellationTokenSource (150)) {
				newMarkup = await doc.GetMarkupAsync (line.Offset + markupStartOffset + indent, length, new MarkupOptions (MarkupFormat.Pango), markupTimeoutSource.Token).ConfigureAwait (false);
				newMarkup = widget.AdjustColors (newMarkup);
			}

			try {
				double delta = Math.Abs (b1 - b2);
				if (delta < 0.1) {
					var color1 = SyntaxHighlightingService.GetColor (widget.HighlightStyle, EditorThemeColors.FindHighlight);
					if (color1.L + 0.5 > 1.0) {
						color1.L -= 0.5;
					} else {
						color1.L += 0.5;
					}
					searchColor = color1;
				}
				if (startIndex != endIndex) {
					newMarkup = PangoHelper.ColorMarkupBackground (newMarkup, (int)startIndex, (int)endIndex, searchColor);
				}
			} catch (Exception e) {
				LoggingService.LogError ("Error while setting the text renderer markup to: " + newMarkup, e);
			}

			return SearchResult.FormatMarkup (newMarkup, trimStart, trimEnd, tabSize);
		}
	}
}
