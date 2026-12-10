//
// TextLinkMode.cs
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
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using Microsoft.VisualStudio.Text;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.Editor.Highlighting;
using EditorTextSegment = MonoDevelop.Core.Text.TextSegment;

namespace Quark.Modern.Editor
{
	sealed class TextLinkMode
	{
		static readonly object LinkEditTag = new object ();

		readonly ModernTextEditorView view;
		readonly TextLinkModeOptions options;
		readonly List<TextLink> links;
		IDisposable undoGroup;
		ITrackingPoint caretToRestore;
		bool synchronizationPending;
		bool exited;

		TextLinkMode (ModernTextEditorView view, TextLinkModeOptions options)
		{
			this.view = view;
			this.options = options;
			links = options.Links.ToList ();
		}

		public IReadOnlyList<TextLink> Links => links;

		public TextLinkPurpose Purpose => options.TextLinkPurpose;

		ITextBuffer Buffer => view.TextBuffer;

		public static TextLinkMode Start (ModernTextEditorView view, TextLinkModeOptions options, bool ownsUndoGroup, bool restoresCaret)
		{
			var mode = new TextLinkMode (view, options);
			if (!mode.links.Any (link => link.IsEditable))
				return null;
			mode.Begin (ownsUndoGroup, restoresCaret);
			return mode;
		}

		void Begin (bool ownsUndoGroup, bool restoresCaret)
		{
			foreach (var link in links) {
				if (IsValid (link.PrimaryLink))
					link.CurrentText = TextOf (link.PrimaryLink);
			}
			if (restoresCaret)
				caretToRestore = Buffer.CurrentSnapshot.CreateTrackingPoint (view.CaretOffset, PointTrackingMode.Positive);
			if (ownsUndoGroup)
				undoGroup = view.OpenUndoGroup ();
			Buffer.Changed += OnBufferChanged;
			UpdateLinks ();
			Select (links.First (link => link.IsEditable));
		}

		public TextLink LinkAt (int offset) => links.FirstOrDefault (link => link.Links.Any (segment => Contains (segment, offset)));

		public bool HandleKey (SpecialKey key, bool control, bool shift)
		{
			var caret = view.CaretOffset;
			var link = LinkAt (caret);
			var keepsDefault = control && link != null && !link.IsIdentifier;
			switch (key) {
			case SpecialKey.BackSpace:
				return link != null && caret == link.PrimaryLink.Offset && !SelectionInside (link.PrimaryLink);
			case SpecialKey.Delete:
				return link != null && caret == link.PrimaryLink.EndOffset && !SelectionInside (link.PrimaryLink);
			case SpecialKey.Tab:
				if (keepsDefault)
					return false;
				if (shift)
					GotoPrevious (link);
				else
					GotoNext (link);
				return true;
			case SpecialKey.Return:
			case SpecialKey.Escape:
				if (keepsDefault)
					return false;
				LeaveAfterKey (key == SpecialKey.Return);
				return true;
			default:
				return false;
			}
		}

		public bool SwallowsCharacter (char c) => c == ' ' && LinkAt (view.CaretOffset) is { IsIdentifier: true };

		public void Exit (bool success, bool notify)
		{
			if (exited)
				return;
			if (synchronizationPending)
				SynchronizeLinks ();
			Leave ();
			Finish (success, notify);
		}

		void LeaveAfterKey (bool success)
		{
			if (synchronizationPending)
				SynchronizeLinks ();
			Leave ();
			if (caretToRestore != null) {
				view.ClearSelection ();
				view.CaretOffset = caretToRestore.GetPosition (Buffer.CurrentSnapshot);
			}
			Dispatcher.UIThread.Post (() => Finish (success, notify: true));
		}

		void Leave ()
		{
			exited = true;
			Buffer.Changed -= OnBufferChanged;
			view.OnTextLinkModeExited (this);
		}

		void Finish (bool success, bool notify)
		{
			undoGroup?.Dispose ();
			undoGroup = null;
			if (notify)
				options.ModeExitedAction?.Invoke (new TextLinkModeEventArgs (success));
		}

		void OnBufferChanged (object sender, TextContentChangedEventArgs e)
		{
			if (exited)
				return;
			if (e.EditTag != LinkEditTag && e.Changes.Any (change => LinkAt (change.OldPosition) == null)) {
				Leave ();
				Dispatcher.UIThread.Post (() => Finish (true, notify: true));
				return;
			}
			foreach (var link in links)
				link.Links = link.Links.Select (segment => (ISegment)Track (segment, e)).ToList ();
			if (e.EditTag == LinkEditTag || synchronizationPending)
				return;
			synchronizationPending = true;
			Dispatcher.UIThread.Post (SynchronizeLinks);
		}

		static EditorTextSegment Track (ISegment segment, TextContentChangedEventArgs e)
		{
			var start = Tracking.TrackPositionForwardInTime (PointTrackingMode.Negative, segment.Offset, e.BeforeVersion, e.AfterVersion);
			var end = Tracking.TrackPositionForwardInTime (PointTrackingMode.Positive, segment.EndOffset, e.BeforeVersion, e.AfterVersion);
			return new EditorTextSegment (start, Math.Max (0, end - start));
		}

		void SynchronizeLinks ()
		{
			synchronizationPending = false;
			if (exited)
				return;
			var caret = view.CaretOffset;
			foreach (var link in links.Where (link => link.IsEditable)) {
				var edited = link.Links.Where (IsValid).Where (segment => TextOf (segment) != link.CurrentText).ToList ();
				if (edited.Count == 0)
					continue;
				var source = edited.FirstOrDefault (segment => Contains (segment, caret)) ?? edited[0];
				link.CurrentText = TextOf (source);
			}
			UpdateLinks ();
		}

		void UpdateLinks ()
		{
			using var edit = Buffer.CreateEdit (EditOptions.None, null, LinkEditTag);
			foreach (var link in links) {
				if (link.GetStringFunc != null)
					link.Values = link.GetStringFunc (GetLinkText);
				if (!link.IsEditable && link.Values != null && link.Values.Count > 0)
					link.CurrentText = link.Values[link.Values.Count - 1];
				if (link.CurrentText == null)
					continue;
				foreach (var segment in link.Links.Where (IsValid)) {
					if (edit.Snapshot.GetText (segment.Offset, segment.Length) != link.CurrentText)
						edit.Replace (new Span (segment.Offset, segment.Length), link.CurrentText);
				}
			}
			if (edit.HasEffectiveChanges)
				edit.Apply ();
			else
				edit.Cancel ();
			view.RedrawTextLinks ();
		}

		string GetLinkText (string name) => links.FirstOrDefault (link => link.Name == name)?.CurrentText;

		void GotoNext (TextLink current)
		{
			var after = current != null ? current.PrimaryLink.EndOffset : view.CaretOffset;
			Select (links.FirstOrDefault (link => link.IsEditable && link.PrimaryLink.Offset > after) ?? links.First (link => link.IsEditable));
		}

		void GotoPrevious (TextLink current)
		{
			var before = current != null ? current.PrimaryLink.Offset : view.CaretOffset;
			Select (links.LastOrDefault (link => link.IsEditable && link.PrimaryLink.Offset < before) ?? links.Last (link => link.IsEditable));
		}

		void Select (TextLink link)
		{
			if (!IsValid (link.PrimaryLink))
				return;
			view.SetSelection (link.PrimaryLink.Offset, link.PrimaryLink.EndOffset);
			view.ScrollTo (link.PrimaryLink.Offset);
			view.RedrawTextLinks ();
		}

		bool SelectionInside (ISegment segment)
		{
			if (!view.IsSomethingSelected)
				return false;
			var range = view.SelectionRange;
			return segment.Offset <= range.Offset && range.EndOffset <= segment.EndOffset;
		}

		static bool Contains (ISegment segment, int offset) => !segment.IsInvalid () && segment.Offset <= offset && offset <= segment.EndOffset;

		bool IsValid (ISegment segment) => !segment.IsInvalid () && segment.Offset >= 0 && segment.Length >= 0 && segment.EndOffset <= Buffer.CurrentSnapshot.Length;

		string TextOf (ISegment segment) => Buffer.CurrentSnapshot.GetText (segment.Offset, segment.Length);
	}

	sealed class TextLinkRenderer : IBackgroundRenderer
	{
		static readonly Color PrimaryFallback = Color.FromArgb (0x50, 0x40, 0x80, 0xE0);
		static readonly Color SecondaryFallback = Color.FromArgb (0x30, 0x80, 0x80, 0x80);

		readonly ModernTextEditorView owner;
		readonly MarkerColors colors;

		public TextLinkRenderer (ModernTextEditorView owner, MarkerColors colors)
		{
			this.owner = owner;
			this.colors = colors;
		}

		public KnownLayer Layer => KnownLayer.Selection;

		public void Draw (TextView textView, DrawingContext context)
		{
			var mode = owner.CurrentTextLinkMode;
			if (mode == null || !textView.VisualLinesValid || textView.Document == null)
				return;
			var length = textView.Document.TextLength;
			var active = mode.LinkAt (owner.CaretOffset);
			foreach (var link in mode.Links) {
				var highlighted = link == active;
				foreach (var segment in link.Links) {
					if (segment.IsInvalid ())
						continue;
					var primary = segment.Equals (link.PrimaryLink);
					var fill = primary
						? colors.Get (highlighted ? EditorThemeColors.PrimaryTemplateHighlighted2 : EditorThemeColors.PrimaryTemplate2, PrimaryFallback)
						: colors.Get (highlighted ? EditorThemeColors.SecondaryTemplateHighlighted2 : EditorThemeColors.SecondaryTemplate2, SecondaryFallback);
					var border = primary
						? fill
						: colors.Get (highlighted ? EditorThemeColors.SecondaryTemplateHighlighted : EditorThemeColors.SecondaryTemplate, SecondaryFallback);
					var pen = new Pen (MarkerColors.Brush (border), 1);
					var brush = MarkerColors.Brush (fill);
					foreach (var rect in MarkerRenderer.Rects (textView, segment.Offset, Math.Max (segment.EndOffset, segment.Offset + 1), length))
						context.DrawRectangle (brush, pen, rect.Deflate (0.5));
				}
			}
		}
	}
}
