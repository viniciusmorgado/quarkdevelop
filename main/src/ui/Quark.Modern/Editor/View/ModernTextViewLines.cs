//
// ModernTextViewLines.cs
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
	sealed class ModernTextViewLineCollection : ReadOnlyCollection<ITextViewLine>, ITextViewLineCollection
	{
		readonly ModernTextView view;
		readonly ITextSnapshot snapshot;

		public ModernTextViewLineCollection (ModernTextView view, ITextSnapshot snapshot, IList<ITextViewLine> lines) : base (lines)
		{
			this.view = view;
			this.snapshot = snapshot;
		}

		public ITextViewLine FirstVisibleLine => Count > 0 ? this[0] : null;

		public ITextViewLine LastVisibleLine => Count > 0 ? this[Count - 1] : null;

		public SnapshotSpan FormattedSpan => Count == 0
			? new SnapshotSpan (snapshot, 0, 0)
			: new SnapshotSpan (this[0].Start, this[Count - 1].EndIncludingLineBreak);

		public bool IsValid => snapshot == view.TextSnapshot;

		public bool ContainsBufferPosition (SnapshotPoint bufferPosition) => this.Any (line => line.ContainsBufferPosition (bufferPosition));

		public TextBounds GetCharacterBounds (SnapshotPoint bufferPosition) => GetTextViewLineContainingBufferPosition (bufferPosition).GetCharacterBounds (bufferPosition);

		public int GetIndexOfTextLine (ITextViewLine textLine) => IndexOf (textLine);

		public Collection<TextBounds> GetNormalizedTextBounds (SnapshotSpan bufferSpan)
		{
			var bounds = new Collection<TextBounds> ();
			foreach (var line in this)
				foreach (var bound in line.GetNormalizedTextBounds (bufferSpan))
					bounds.Add (bound);
			return bounds;
		}

		public SnapshotSpan GetTextElementSpan (SnapshotPoint bufferPosition) => GetTextViewLineContainingBufferPosition (bufferPosition).GetTextElementSpan (bufferPosition);

		public ITextViewLine GetTextViewLineContainingBufferPosition (SnapshotPoint bufferPosition)
		{
			if (bufferPosition.Snapshot != snapshot)
				throw new ArgumentException ("The position belongs to another snapshot than the formatted lines.", nameof (bufferPosition));
			foreach (var line in this)
				if (line.ContainsBufferPosition (bufferPosition))
					return line;
			return new ModernTextViewLine (view, snapshot.GetLineFromPosition (bufferPosition.Position));
		}

		public ITextViewLine GetTextViewLineContainingYCoordinate (double y)
		{
			foreach (var line in this)
				if (y >= line.Top && y < line.Bottom)
					return line;
			return null;
		}

		public Collection<ITextViewLine> GetTextViewLinesIntersectingSpan (SnapshotSpan bufferSpan)
			=> new Collection<ITextViewLine> (this.Where (line => line.IntersectsBufferSpan (bufferSpan)).ToList ());

		public bool IntersectsBufferSpan (SnapshotSpan bufferSpan) => this.Any (line => line.IntersectsBufferSpan (bufferSpan));
	}

	sealed class ModernTextViewLine : ITextViewLine
	{
		readonly ModernTextView view;
		readonly ITextSnapshotLine line;

		public ModernTextViewLine (ModernTextView view, ITextSnapshotLine line)
		{
			this.view = view;
			this.line = line;
		}

		public int LineNumber => line.LineNumber + 1;

		public object IdentityTag { get; } = new object ();

		public ITextSnapshot Snapshot => line.Snapshot;

		public bool IsFirstTextViewLineForSnapshotLine => true;

		public bool IsLastTextViewLineForSnapshotLine => true;

		public double Baseline => view.Baseline;

		public SnapshotSpan Extent => line.Extent;

		public IMappingSpan ExtentAsMappingSpan => view.BufferGraph.CreateMappingSpan (Extent, SpanTrackingMode.EdgeInclusive);

		public SnapshotSpan ExtentIncludingLineBreak => line.ExtentIncludingLineBreak;

		public IMappingSpan ExtentIncludingLineBreakAsMappingSpan => view.BufferGraph.CreateMappingSpan (ExtentIncludingLineBreak, SpanTrackingMode.EdgeInclusive);

		public SnapshotPoint Start => line.Start;

		public int Length => line.Length;

		public int LengthIncludingLineBreak => line.LengthIncludingLineBreak;

		public SnapshotPoint End => line.End;

		public SnapshotPoint EndIncludingLineBreak => line.EndIncludingLineBreak;

		public int LineBreakLength => line.LineBreakLength;

		public double Left => 0;

		public double Top => view.VisualTop (LineNumber);

		public double Height => view.LineHeight;

		public double TextTop => Top;

		public double TextBottom => Top + Height;

		public double TextHeight => Height;

		public double TextLeft => 0;

		public double TextRight => view.VisualX (LineNumber, line.Length);

		public double TextWidth => TextRight;

		public double Width => TextWidth + EndOfLineWidth;

		public double Bottom => Top + Height;

		public double Right => Width;

		public double EndOfLineWidth => view.CharacterWidth;

		public double VirtualSpaceWidth => view.CharacterWidth;

		public bool IsValid => line.Snapshot == view.TextSnapshot;

		public LineTransform LineTransform => DefaultLineTransform;

		public LineTransform DefaultLineTransform => new LineTransform (1.0);

		public VisibilityState VisibilityState {
			get {
				if (Bottom <= view.ViewportTop || Top >= view.ViewportBottom)
					return VisibilityState.Hidden;
				if (Top >= view.ViewportTop && Bottom <= view.ViewportBottom)
					return VisibilityState.FullyVisible;
				return VisibilityState.PartiallyVisible;
			}
		}

		public double DeltaY => 0;

		public TextViewLineChange Change => TextViewLineChange.None;

		public bool ContainsBufferPosition (SnapshotPoint bufferPosition)
		{
			CheckSnapshot (bufferPosition);
			return bufferPosition.Position >= line.Start.Position
				&& (bufferPosition.Position < line.EndIncludingLineBreak.Position
					|| bufferPosition.Position == line.EndIncludingLineBreak.Position && line.LineBreakLength == 0 && line.EndIncludingLineBreak.Position == Snapshot.Length);
		}

		public bool IntersectsBufferSpan (SnapshotSpan bufferSpan)
		{
			CheckSnapshot (bufferSpan.Start);
			return bufferSpan.IntersectsWith (line.ExtentIncludingLineBreak)
				|| bufferSpan.IsEmpty && ContainsBufferPosition (bufferSpan.Start);
		}

		public TextBounds? GetAdornmentBounds (object identityTag) => null;

		public ReadOnlyCollection<object> GetAdornmentTags (object providerTag) => new ReadOnlyCollection<object> (Array.Empty<object> ());

		public SnapshotPoint? GetBufferPositionFromXCoordinate (double xCoordinate, bool textOnly)
		{
			if (textOnly && (xCoordinate < TextLeft || xCoordinate >= TextRight))
				return null;
			var column = view.ColumnAt (LineNumber, xCoordinate, false);
			return line.Start + Math.Min (column, line.Length);
		}

		public SnapshotPoint? GetBufferPositionFromXCoordinate (double xCoordinate) => GetBufferPositionFromXCoordinate (xCoordinate, false);

		public VirtualSnapshotPoint GetVirtualBufferPositionFromXCoordinate (double xCoordinate)
			=> new VirtualSnapshotPoint (line.Start + Math.Min (view.ColumnAt (LineNumber, xCoordinate, false), line.Length));

		public VirtualSnapshotPoint GetInsertionBufferPositionFromXCoordinate (double xCoordinate)
			=> new VirtualSnapshotPoint (line.Start + Math.Min (view.ColumnAt (LineNumber, xCoordinate, true), line.Length));

		public TextBounds GetCharacterBounds (SnapshotPoint bufferPosition)
		{
			CheckSnapshot (bufferPosition);
			var column = Math.Clamp (bufferPosition.Position - line.Start.Position, 0, line.Length);
			var left = view.VisualX (LineNumber, column);
			var right = column < line.Length ? view.VisualX (LineNumber, column + 1) : left + view.CharacterWidth;
			return new TextBounds (left, Top, right - left, Height, TextTop, TextHeight);
		}

		public TextBounds GetCharacterBounds (VirtualSnapshotPoint bufferPosition)
		{
			var bounds = GetCharacterBounds (bufferPosition.Position);
			if (!bufferPosition.IsInVirtualSpace)
				return bounds;
			var left = bounds.Left + bufferPosition.VirtualSpaces * view.CharacterWidth;
			return new TextBounds (left, bounds.Top, view.CharacterWidth, bounds.Height, bounds.TextTop, bounds.TextHeight);
		}

		public TextBounds GetExtendedCharacterBounds (SnapshotPoint bufferPosition) => GetCharacterBounds (bufferPosition);

		public TextBounds GetExtendedCharacterBounds (VirtualSnapshotPoint bufferPosition) => GetCharacterBounds (bufferPosition);

		public Collection<TextBounds> GetNormalizedTextBounds (SnapshotSpan bufferSpan)
		{
			CheckSnapshot (bufferSpan.Start);
			var bounds = new Collection<TextBounds> ();
			var overlap = bufferSpan.Overlap (line.ExtentIncludingLineBreak);
			if (overlap == null)
				return bounds;
			var startColumn = Math.Min (overlap.Value.Start.Position - line.Start.Position, line.Length);
			var endColumn = Math.Min (overlap.Value.End.Position - line.Start.Position, line.Length);
			var left = view.VisualX (LineNumber, startColumn);
			var right = view.VisualX (LineNumber, endColumn);
			if (overlap.Value.End.Position > line.End.Position)
				right += EndOfLineWidth;
			bounds.Add (new TextBounds (left, Top, Math.Max (0, right - left), Height, TextTop, TextHeight));
			return bounds;
		}

		public SnapshotSpan GetTextElementSpan (SnapshotPoint bufferPosition)
		{
			if (!ContainsBufferPosition (bufferPosition))
				throw new ArgumentOutOfRangeException (nameof (bufferPosition));
			if (bufferPosition.Position >= line.End.Position)
				return new SnapshotSpan (line.End, line.LineBreakLength);
			var c = bufferPosition.GetChar ();
			if (char.IsHighSurrogate (c) && bufferPosition.Position + 1 < line.End.Position)
				return new SnapshotSpan (bufferPosition, 2);
			if (char.IsLowSurrogate (c) && bufferPosition.Position > line.Start.Position)
				return new SnapshotSpan (bufferPosition - 1, 2);
			return new SnapshotSpan (bufferPosition, 1);
		}

		public void SetChange (TextViewLineChange change)
		{
		}

		public void SetTop (double top)
		{
		}

		public void SetDeltaY (double deltaY)
		{
		}

		public void SetSnapshot (ITextSnapshot visualSnapshot, ITextSnapshot editSnapshot)
		{
		}

		public void SetLineTransform (LineTransform transform)
		{
		}

		public void Dispose ()
		{
		}

		void CheckSnapshot (SnapshotPoint point)
		{
			if (point.Snapshot != Snapshot)
				throw new ArgumentException ("The position belongs to another snapshot than the line.");
		}
	}
}
