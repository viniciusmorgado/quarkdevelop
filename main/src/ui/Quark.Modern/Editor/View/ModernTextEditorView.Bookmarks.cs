//
// ModernTextEditorView.Bookmarks.cs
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

#pragma warning disable CS0612, CS0618

using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using MonoDevelop.Ide.Editor.Highlighting;
using MonoDevelop.Ide.Gui.Content;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView : IBookmarkBuffer, IFoldable
	{
		BookmarkMargin bookmarkMargin;

		void InitializeBookmarks ()
		{
			bookmarkMargin = new BookmarkMargin (this);
			surface.TextArea.LeftMargins.Insert (0, bookmarkMargin);
		}

		internal IEnumerable<int> BookmarkedLines => lineMarkers.OfType<ModernBookmarkMarker> ()
			.Select (marker => marker.Line?.LineNumber ?? 0)
			.Where (line => line > 0)
			.Distinct ()
			.OrderBy (line => line);

		public int CursorPosition {
			get => CaretOffset;
			set => CaretOffset = value;
		}

		public void SetBookmarked (int position, bool mark)
		{
			var line = LineAt (position);
			if (line == null)
				return;
			var existing = BookmarksOn (line.LineNumber).ToList ();
			if (mark && existing.Count == 0)
				AddMarker (line, new ModernBookmarkMarker ());
			else if (!mark)
				existing.ForEach (marker => RemoveMarker (marker));
			BookmarksChanged ();
		}

		public bool IsBookmarked (int position)
		{
			var line = LineAt (position);
			return line != null && BookmarksOn (line.LineNumber).Any ();
		}

		public void PrevBookmark () => GoToBookmark (lines => lines.LastOrDefault (line => line < CaretLine), lines => lines.LastOrDefault ());

		public void NextBookmark () => GoToBookmark (lines => lines.FirstOrDefault (line => line > CaretLine), lines => lines.FirstOrDefault ());

		public void ClearBookmarks ()
		{
			foreach (var marker in lineMarkers.OfType<ModernBookmarkMarker> ().ToList ())
				RemoveMarker (marker);
			BookmarksChanged ();
		}

		int CaretLine => surface.Document.GetLineByOffset (surface.TextArea.Caret.Offset).LineNumber;

		MonoDevelop.Ide.Editor.IDocumentLine LineAt (int position)
		{
			if (position < 0 || position > document.Length)
				return null;
			return document.GetLineByOffset (position);
		}

		IEnumerable<ModernBookmarkMarker> BookmarksOn (int lineNumber)
			=> lineMarkers.OfType<ModernBookmarkMarker> ().Where (marker => marker.Line?.LineNumber == lineNumber);

		void GoToBookmark (Func<List<int>, int> next, Func<List<int>, int> wrap)
		{
			var lines = BookmarkedLines.ToList ();
			if (lines.Count == 0)
				return;
			var target = next (lines);
			if (target == 0)
				target = wrap (lines);
			var line = surface.Document.GetLineByNumber (target);
			surface.TextArea.Caret.Offset = line.Offset;
			CenterTo (line.Offset);
		}

		void BookmarksChanged () => bookmarkMargin?.InvalidateVisual ();
	}

	sealed class ModernBookmarkMarker : ModernLineMarker
	{
	}

	sealed class BookmarkMargin : AbstractMargin
	{
		const double MarginWidth = 14;

		readonly ModernTextEditorView owner;

		public BookmarkMargin (ModernTextEditorView owner) => this.owner = owner;

		protected override Size MeasureOverride (Size availableSize) => new Size (MarginWidth, 0);

		protected override void OnTextViewChanged (TextView oldTextView, TextView newTextView)
		{
			if (oldTextView != null)
				oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
			base.OnTextViewChanged (oldTextView, newTextView);
			if (newTextView != null)
				newTextView.VisualLinesChanged += OnVisualLinesChanged;
			InvalidateVisual ();
		}

		void OnVisualLinesChanged (object sender, EventArgs e) => InvalidateVisual ();

		public override void Render (DrawingContext context)
		{
			var view = TextView;
			if (view == null || !view.VisualLinesValid)
				return;
			var lines = owner.BookmarkedLines.ToHashSet ();
			if (lines.Count == 0)
				return;
			var colors = new MarkerColors (() => owner.EditorTheme);
			var fill = MarkerColors.Brush (colors.Get (EditorThemeColors.Link, Color.FromRgb (0x40, 0x80, 0xE0)));
			foreach (var visualLine in view.VisualLines) {
				if (!lines.Contains (visualLine.FirstDocumentLine.LineNumber))
					continue;
				var top = visualLine.VisualTop - view.ScrollOffset.Y;
				var size = Math.Min (MarginWidth - 4, visualLine.Height - 4);
				var rect = new Rect ((MarginWidth - size) / 2, top + (visualLine.Height - size) / 2, size, size);
				context.DrawRectangle (fill, null, rect, 2, 2);
			}
		}
	}
}
