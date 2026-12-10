//
// ModernTextCaret.cs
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
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;

namespace Quark.Modern.Editor
{
	sealed class ModernTextCaret : ITextCaret
	{
		readonly ModernTextView view;
		CaretPosition lastPosition;
		PositionAffinity affinity = PositionAffinity.Successor;
		bool hidden;

		public ModernTextCaret (ModernTextView view)
		{
			this.view = view;
			lastPosition = Position;
		}

		public event EventHandler<CaretPositionChangedEventArgs> PositionChanged;

		public ITextViewLine ContainingTextViewLine => view.GetTextViewLineContainingBufferPosition (Position.BufferPosition);

		public double Left => view.CaretBounds.Left;

		public double Width => view.CaretBounds.Width;

		public double Right => view.CaretBounds.Right;

		public double Top => view.CaretBounds.Top;

		public double Height => view.CaretBounds.Height;

		public double Bottom => view.CaretBounds.Bottom;

		public CaretPosition Position {
			get {
				var point = new VirtualSnapshotPoint (new SnapshotPoint (view.TextSnapshot, Math.Min (view.CaretOffset, view.TextSnapshot.Length)));
				return new CaretPosition (point, view.BufferGraph.CreateMappingPoint (point.Position, PointTrackingMode.Positive), affinity);
			}
		}

		public bool OverwriteMode => view.OverwriteMode;

		public bool InVirtualSpace => false;

		public bool IsHidden {
			get => hidden;
			set {
				hidden = value;
				view.SetCaretHidden (value);
			}
		}

		public void EnsureVisible () => view.ScrollCaretIntoView ();

		public CaretPosition MoveTo (ITextViewLine textLine, double xCoordinate) => MoveTo (textLine, xCoordinate, true);

		public CaretPosition MoveTo (ITextViewLine textLine, double xCoordinate, bool captureHorizontalPosition)
			=> MoveTo (textLine.GetInsertionBufferPositionFromXCoordinate (xCoordinate), PositionAffinity.Successor, captureHorizontalPosition);

		public CaretPosition MoveTo (ITextViewLine textLine) => MoveTo (textLine, view.CaretBounds.Left, false);

		public CaretPosition MoveTo (SnapshotPoint bufferPosition) => MoveTo (new VirtualSnapshotPoint (bufferPosition), PositionAffinity.Successor, true);

		public CaretPosition MoveTo (SnapshotPoint bufferPosition, PositionAffinity caretAffinity) => MoveTo (new VirtualSnapshotPoint (bufferPosition), caretAffinity, true);

		public CaretPosition MoveTo (SnapshotPoint bufferPosition, PositionAffinity caretAffinity, bool captureHorizontalPosition)
			=> MoveTo (new VirtualSnapshotPoint (bufferPosition), caretAffinity, captureHorizontalPosition);

		public CaretPosition MoveTo (VirtualSnapshotPoint bufferPosition) => MoveTo (bufferPosition, PositionAffinity.Successor, true);

		public CaretPosition MoveTo (VirtualSnapshotPoint bufferPosition, PositionAffinity caretAffinity) => MoveTo (bufferPosition, caretAffinity, true);

		public CaretPosition MoveTo (VirtualSnapshotPoint bufferPosition, PositionAffinity caretAffinity, bool captureHorizontalPosition)
		{
			affinity = caretAffinity;
			var point = bufferPosition.Position.TranslateTo (view.TextSnapshot, PointTrackingMode.Positive);
			view.MoveCaret (point.Position, captureHorizontalPosition);
			return Position;
		}

		public CaretPosition MoveToNextCaretPosition ()
		{
			var position = Position.BufferPosition;
			if (position.Position < view.TextSnapshot.Length)
				MoveTo (view.GetTextElementSpan (position).End);
			return Position;
		}

		public CaretPosition MoveToPreviousCaretPosition ()
		{
			var position = Position.BufferPosition;
			if (position.Position > 0)
				MoveTo (view.GetTextElementSpan (position - 1).Start);
			return Position;
		}

		public CaretPosition MoveToPreferredCoordinates ()
		{
			view.MoveCaretToPreferredColumn ();
			return Position;
		}

		internal void RaisePositionChanged ()
		{
			var current = Position;
			if (current == lastPosition)
				return;
			var old = lastPosition;
			lastPosition = current;
			PositionChanged?.Invoke (this, new CaretPositionChangedEventArgs (view, old, current));
		}
	}
}
