//
// ModernTextSelection.cs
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
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;

namespace Quark.Modern.Editor
{
	sealed class ModernTextSelection : ITextSelection
	{
		readonly ModernTextView view;

		public ModernTextSelection (ModernTextView view)
		{
			this.view = view;
		}

		public event EventHandler SelectionChanged;

		public ITextView TextView => view;

		public bool IsActive { get; set; } = true;

		public bool ActivationTracksFocus { get; set; } = true;

		public TextSelectionMode Mode {
			get => view.IsBoxSelection ? TextSelectionMode.Box : TextSelectionMode.Stream;
			set => view.SetSelectionMode (value == TextSelectionMode.Box);
		}

		public VirtualSnapshotPoint AnchorPoint => Point (view.SelectionAnchor);

		public VirtualSnapshotPoint ActivePoint => Point (view.SelectionActive);

		public VirtualSnapshotPoint Start => AnchorPoint < ActivePoint ? AnchorPoint : ActivePoint;

		public VirtualSnapshotPoint End => AnchorPoint < ActivePoint ? ActivePoint : AnchorPoint;

		public bool IsReversed => ActivePoint < AnchorPoint;

		public bool IsEmpty => view.SelectionAnchor == view.SelectionActive;

		public VirtualSnapshotSpan StreamSelectionSpan => new VirtualSnapshotSpan (Start, End);

		public NormalizedSnapshotSpanCollection SelectedSpans {
			get {
				var snapshot = view.TextSnapshot;
				if (IsEmpty)
					return new NormalizedSnapshotSpanCollection (new SnapshotSpan (Start.Position, 0));
				return new NormalizedSnapshotSpanCollection (view.SelectedSegments ()
					.Select (segment => new SnapshotSpan (snapshot, Clamp (segment.Start, snapshot), Clamp (segment.End, snapshot) - Clamp (segment.Start, snapshot))));
			}
		}

		public ReadOnlyCollection<VirtualSnapshotSpan> VirtualSelectedSpans
			=> new ReadOnlyCollection<VirtualSnapshotSpan> (SelectedSpans.Select (span => new VirtualSnapshotSpan (span)).ToList ());

		public VirtualSnapshotSpan? GetSelectionOnTextViewLine (ITextViewLine line)
		{
			foreach (var span in SelectedSpans) {
				var overlap = span.Overlap (line.ExtentIncludingLineBreak);
				if (overlap != null)
					return new VirtualSnapshotSpan (overlap.Value);
				if (span.IsEmpty && line.ContainsBufferPosition (span.Start))
					return new VirtualSnapshotSpan (span);
			}
			return null;
		}

		public void Select (SnapshotSpan selectionSpan, bool isReversed)
		{
			var start = new VirtualSnapshotPoint (selectionSpan.Start);
			var end = new VirtualSnapshotPoint (selectionSpan.End);
			if (isReversed)
				Select (end, start);
			else
				Select (start, end);
		}

		public void Select (VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint)
		{
			var snapshot = view.TextSnapshot;
			view.Select (anchorPoint.Position.TranslateTo (snapshot, PointTrackingMode.Positive).Position,
				activePoint.Position.TranslateTo (snapshot, PointTrackingMode.Positive).Position);
		}

		public void Clear () => view.ClearSelection ();

		internal void RaiseSelectionChanged () => SelectionChanged?.Invoke (this, EventArgs.Empty);

		VirtualSnapshotPoint Point (int offset)
		{
			var snapshot = view.TextSnapshot;
			return new VirtualSnapshotPoint (new SnapshotPoint (snapshot, Clamp (offset, snapshot)));
		}

		static int Clamp (int offset, ITextSnapshot snapshot) => Math.Clamp (offset, 0, snapshot.Length);
	}
}
