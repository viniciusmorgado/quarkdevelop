//
// ModernTextView.cs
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
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Projection;
using Microsoft.VisualStudio.Utilities;
using MonoDevelop.Core;
using VsSelection = Microsoft.VisualStudio.Text.Selection;

namespace Quark.Modern.Editor
{
	sealed class ModernTextView : ITextView2, IViewScroller
	{
		readonly AvaloniaEdit.TextEditor surface;
		readonly BufferMirror mirror;
		readonly ModernTextEditorInitializationService factory;
		readonly ModernTextCaret caret;
		readonly ModernTextSelection selection;
		readonly IEditorOptions options;
		readonly IMultiSelectionBroker broker;
		ModernTextViewLineCollection lines;
		ViewState lastState;
		ITrackingSpan provisionalTextHighlight;
		double preferredX = -1;
		bool hasAggregateFocus;
		bool pushingToBroker;
		bool applyingBroker;

		public ModernTextView (AvaloniaEdit.TextEditor surface, BufferMirror mirror, ITextViewModel model, ITextViewRoleSet roles, IEditorOptions parentOptions, ModernTextEditorInitializationService factory)
		{
			this.surface = surface;
			this.mirror = mirror;
			this.factory = factory;
			Roles = roles;
			TextViewModel = model;
			TextDataModel = model.DataModel;
			TextBuffer = model.EditBuffer;
			BufferGraph = factory.BufferGraphFactoryService.CreateBufferGraph (model.VisualBuffer);
			options = factory.EditorOptionsFactoryService.GetOptions (this);
			options.Parent = parentOptions;
			caret = new ModernTextCaret (this);
			selection = new ModernTextSelection (this);
			lastState = new ViewState (this, ViewportWidth, ViewportHeight);
			broker = factory.MultiSelectionBrokerFactory.CreateBroker (this);
			EditorOperations = factory.EditorOperationsProvider.GetEditorOperations (this);
			broker.MultiSelectionSessionChanged += OnBrokerChanged;
			TextViewModel.VisualBuffer.ChangedLowPriority += OnVisualBufferChanged;
			mirror.BufferChangeApplied += OnBufferChangeApplied;
			TextArea.Caret.PositionChanged += OnCaretPositionChanged;
			TextArea.SelectionChanged += OnSelectionChanged;
			TextArea.GotFocus += OnFocusChanged;
			TextArea.LostFocus += OnFocusChanged;
			RenderView.ScrollOffsetChanged += OnScrollOffsetChanged;
			RenderView.VisualLinesChanged += OnVisualLinesChanged;
			RenderView.PointerHover += OnPointerHover;
			PushToBroker ();
		}

		internal Microsoft.VisualStudio.Text.Operations.IEditorOperations EditorOperations { get; }

		internal TextArea TextArea => surface.TextArea;

		AvaloniaEdit.Rendering.TextView RenderView => surface.TextArea.TextView;

		AvaloniaEdit.Document.TextDocument Document => surface.Document;

		public event EventHandler<TextViewLayoutChangedEventArgs> LayoutChanged;
		public event EventHandler ViewportLeftChanged;
		public event EventHandler ViewportHeightChanged;
		public event EventHandler ViewportWidthChanged;
		public event EventHandler MaxTextRightCoordinateChanged;
		public event EventHandler<MouseHoverEventArgs> MouseHover;
		public event EventHandler Closed;
		public event EventHandler LostAggregateFocus;
		public event EventHandler GotAggregateFocus;

		public ITextViewRoleSet Roles { get; }

		public ITextDataModel TextDataModel { get; }

		public ITextViewModel TextViewModel { get; private set; }

		public ITextBuffer TextBuffer { get; }

		public IBufferGraph BufferGraph { get; }

		public ITextSnapshot TextSnapshot => TextBuffer.CurrentSnapshot;

		public ITextSnapshot VisualSnapshot => TextViewModel?.VisualBuffer.CurrentSnapshot ?? TextSnapshot;

		public ITextCaret Caret => caret;

		public ITextSelection Selection => selection;

		public IMultiSelectionBroker MultiSelectionBroker => broker;

		public IEditorOptions Options => options;

		public PropertyCollection Properties { get; } = new PropertyCollection ();

		public IViewScroller ViewScroller => this;

		public bool IsClosed { get; private set; }

		public bool InLayout => false;

		public bool InOuterLayout => false;

		public bool HasAggregateFocus => hasAggregateFocus;

		public bool IsMouseOverViewOrAdornments => TextArea.IsPointerOver;

		public ITrackingSpan ProvisionalTextHighlight {
			get => provisionalTextHighlight;
			set => provisionalTextHighlight = value;
		}

		public ITextViewLineCollection TextViewLines => lines != null && lines.IsValid ? lines : lines = FormatVisibleLines ();

		public double LineHeight => RenderView.DefaultLineHeight > 0 ? RenderView.DefaultLineHeight : 16;

		public double ViewportTop => RenderView.VerticalOffset;

		public double ViewportHeight => RenderView.Bounds.Height;

		public double ViewportBottom => ViewportTop + ViewportHeight;

		public double ViewportLeft {
			get => RenderView.HorizontalOffset;
			set => surface.ScrollToHorizontalOffset (Math.Max (0, value));
		}

		public double ViewportWidth => RenderView.Bounds.Width;

		public double ViewportRight => ViewportLeft + ViewportWidth;

		public double MaxTextRightCoordinate => Math.Max (ViewportWidth, surface.ExtentWidth);

		internal double CharacterWidth => RenderView.WideSpaceWidth > 0 ? RenderView.WideSpaceWidth : LineHeight / 2;

		internal double Baseline => LineHeight * 0.8;

		internal int CaretOffset => TextArea.Caret.Offset;

		internal bool OverwriteMode => TextArea.OverstrikeMode;

		internal bool IsBoxSelection => TextArea.Selection is RectangleSelection;

		internal int SelectionAnchor => TextArea.Selection.IsEmpty ? CaretOffset : Document.GetOffset (TextArea.Selection.StartPosition.Location);

		internal int SelectionActive => TextArea.Selection.IsEmpty ? CaretOffset : Document.GetOffset (TextArea.Selection.EndPosition.Location);

		internal Rect CaretBounds => IsMeasured ? TextArea.Caret.CalculateCaretRectangle () : new Rect (0, VisualTop (TextArea.Caret.Line), 1, LineHeight);

		bool IsMeasured => RenderView.Bounds.Width > 0 && RenderView.Bounds.Height > 0;

		internal IEnumerable<(int Start, int End)> SelectedSegments ()
			=> TextArea.Selection.Segments.Select (segment => (segment.StartOffset, segment.EndOffset));

		internal double VisualTop (int lineNumber)
		{
			lineNumber = Math.Clamp (lineNumber, 1, Document.LineCount);
			return RenderView.GetVisualTopByDocumentLine (lineNumber);
		}

		internal double VisualX (int lineNumber, int column)
		{
			if (!IsMeasured || lineNumber > Document.LineCount)
				return column * CharacterWidth;
			try {
				return RenderView.GetVisualPosition (new AvaloniaEdit.TextViewPosition (lineNumber, column + 1), VisualYPosition.LineTop).X;
			} catch (InvalidOperationException) {
				return column * CharacterWidth;
			}
		}

		internal int ColumnAt (int lineNumber, double x, bool round)
		{
			lineNumber = Math.Clamp (lineNumber, 1, Document.LineCount);
			var length = Document.GetLineByNumber (lineNumber).Length;
			if (IsMeasured) {
				try {
					var point = new Point (Math.Max (0, x), VisualTop (lineNumber) + LineHeight / 2);
					var position = round ? RenderView.GetPosition (point) : RenderView.GetPositionFloor (point);
					if (position != null && position.Value.Line == lineNumber)
						return Math.Clamp (position.Value.Column - 1, 0, length);
				} catch (InvalidOperationException) {
				}
			}
			var approximate = round ? Math.Round (x / CharacterWidth) : Math.Floor (x / CharacterWidth);
			return (int)Math.Clamp (approximate, 0, length);
		}

		public ITextViewLine GetTextViewLineContainingBufferPosition (SnapshotPoint bufferPosition)
		{
			var snapshotLines = TextViewLines;
			if (bufferPosition.Snapshot != ((ModernTextViewLineCollection)snapshotLines).FormattedSpan.Snapshot)
				bufferPosition = bufferPosition.TranslateTo (TextSnapshot, PointTrackingMode.Positive);
			return snapshotLines.GetTextViewLineContainingBufferPosition (bufferPosition);
		}

		public bool TryGetTextViewLines (out ITextViewLineCollection textViewLines)
		{
			textViewLines = TextViewLines;
			return true;
		}

		public bool TryGetTextViewLineContainingBufferPosition (SnapshotPoint bufferPosition, out ITextViewLine textViewLine)
		{
			textViewLine = bufferPosition.Snapshot == TextSnapshot ? GetTextViewLineContainingBufferPosition (bufferPosition) : null;
			return textViewLine != null;
		}

		public SnapshotSpan GetTextElementSpan (SnapshotPoint point) => GetTextViewLineContainingBufferPosition (point).GetTextElementSpan (point);

		public void DisplayTextLineContainingBufferPosition (SnapshotPoint bufferPosition, double verticalDistance, ViewRelativePosition relativeTo)
			=> DisplayTextLineContainingBufferPosition (bufferPosition, verticalDistance, relativeTo, null, null);

		public void DisplayTextLineContainingBufferPosition (SnapshotPoint bufferPosition, double verticalDistance, ViewRelativePosition relativeTo, double? viewportWidthOverride, double? viewportHeightOverride)
		{
			var point = bufferPosition.TranslateTo (TextSnapshot, PointTrackingMode.Positive);
			var top = VisualTop (point.GetContainingLine ().LineNumber + 1);
			var height = viewportHeightOverride ?? ViewportHeight;
			var offset = relativeTo == ViewRelativePosition.Top ? top - verticalDistance : top + LineHeight - height + verticalDistance;
			ScrollVerticallyTo (offset);
		}

		public void QueueSpaceReservationStackRefresh ()
		{
		}

		public ISpaceReservationManager GetSpaceReservationManager (string name)
			=> throw new NotSupportedException ("The Modern text view has no space reservation managers yet (ADR 0033, IntelliSense windows).");

		public void QueuePostLayoutAction (Action action) => Dispatcher.UIThread.Post (action, DispatcherPriority.Render);

		public void Close ()
		{
			if (IsClosed)
				throw new InvalidOperationException ("The text view is already closed.");
			IsClosed = true;
			Closed?.Invoke (this, EventArgs.Empty);
			broker.MultiSelectionSessionChanged -= OnBrokerChanged;
			TextViewModel.VisualBuffer.ChangedLowPriority -= OnVisualBufferChanged;
			mirror.BufferChangeApplied -= OnBufferChangeApplied;
			TextArea.Caret.PositionChanged -= OnCaretPositionChanged;
			TextArea.SelectionChanged -= OnSelectionChanged;
			TextArea.GotFocus -= OnFocusChanged;
			TextArea.LostFocus -= OnFocusChanged;
			RenderView.ScrollOffsetChanged -= OnScrollOffsetChanged;
			RenderView.VisualLinesChanged -= OnVisualLinesChanged;
			RenderView.PointerHover -= OnPointerHover;
			TextViewModel.Dispose ();
			TextViewModel = null;
		}

		internal void MoveCaret (int offset, bool captureHorizontalPosition)
		{
			offset = Math.Clamp (offset, 0, Document.TextLength);
			TextArea.ClearSelection ();
			TextArea.Caret.Offset = offset;
			if (captureHorizontalPosition)
				preferredX = -1;
		}

		internal void MoveCaretToPreferredColumn ()
		{
			if (preferredX < 0)
				return;
			var line = TextArea.Caret.Line;
			TextArea.Caret.Offset = Document.GetLineByNumber (line).Offset + ColumnAt (line, preferredX, true);
		}

		internal void SetCaretHidden (bool hidden)
		{
			if (hidden)
				TextArea.Caret.Hide ();
			else
				TextArea.Caret.Show ();
		}

		internal void ScrollCaretIntoView () => TextArea.Caret.BringCaretToView ();

		internal void Select (int anchor, int active)
		{
			anchor = Math.Clamp (anchor, 0, Document.TextLength);
			active = Math.Clamp (active, 0, Document.TextLength);
			TextArea.Selection = anchor == active
				? AvaloniaEdit.Editing.Selection.Create (TextArea, active, active)
				: IsBoxSelection
					? new RectangleSelection (TextArea, Position (anchor), Position (active))
					: AvaloniaEdit.Editing.Selection.Create (TextArea, anchor, active);
			TextArea.Caret.Offset = active;
		}

		internal void ClearSelection () => TextArea.ClearSelection ();

		internal void SetSelectionMode (bool box)
		{
			if (box == IsBoxSelection)
				return;
			var anchor = SelectionAnchor;
			var active = SelectionActive;
			TextArea.Selection = box
				? new RectangleSelection (TextArea, Position (anchor), Position (active))
				: AvaloniaEdit.Editing.Selection.Create (TextArea, anchor, active);
		}

		AvaloniaEdit.TextViewPosition Position (int offset)
		{
			var location = Document.GetLocation (offset);
			return new AvaloniaEdit.TextViewPosition (location.Line, location.Column);
		}

		void ScrollVerticallyTo (double offset) => surface.ScrollToVerticalOffset (Math.Max (0, offset));

		ModernTextViewLineCollection FormatVisibleLines ()
		{
			var snapshot = TextSnapshot;
			var formatted = new List<ITextViewLine> ();
			if (snapshot.Length == Document.TextLength) {
				var (first, last) = VisibleLineRange ();
				for (var number = first; number <= last && number <= snapshot.LineCount; number++)
					formatted.Add (new ModernTextViewLine (this, snapshot.GetLineFromLineNumber (number - 1)));
			}
			if (formatted.Count == 0)
				formatted.Add (new ModernTextViewLine (this, snapshot.GetLineFromPosition (Math.Min (CaretOffset, snapshot.Length))));
			return new ModernTextViewLineCollection (this, snapshot, formatted);
		}

		(int First, int Last) VisibleLineRange ()
		{
			if (RenderView.VisualLinesValid && RenderView.VisualLines.Count > 0) {
				var visual = RenderView.VisualLines;
				return (visual[0].FirstDocumentLine.LineNumber, visual[visual.Count - 1].LastDocumentLine.LineNumber);
			}
			var first = Math.Max (1, (int)(ViewportTop / LineHeight) + 1);
			var count = Math.Max (1, (int)Math.Ceiling (ViewportHeight / LineHeight));
			return (first, Math.Min (Document.LineCount, first + count));
		}

		void OnVisualBufferChanged (object sender, TextContentChangedEventArgs e) => RaiseLayoutChanged ();

		void OnBufferChangeApplied (object sender, EventArgs e)
		{
			RaiseLayoutChanged ();
			PushToBroker ();
		}

		void OnScrollOffsetChanged (object sender, EventArgs e)
		{
			var old = lastState;
			RaiseLayoutChanged ();
			if (old.ViewportLeft != ViewportLeft)
				ViewportLeftChanged?.Invoke (this, EventArgs.Empty);
		}

		void OnVisualLinesChanged (object sender, EventArgs e)
		{
			var old = lastState;
			RaiseLayoutChanged ();
			if (old.ViewportHeight != ViewportHeight)
				ViewportHeightChanged?.Invoke (this, EventArgs.Empty);
			if (old.ViewportWidth != ViewportWidth) {
				ViewportWidthChanged?.Invoke (this, EventArgs.Empty);
				MaxTextRightCoordinateChanged?.Invoke (this, EventArgs.Empty);
			}
		}

		void RaiseLayoutChanged ()
		{
			if (IsClosed || mirror.IsApplyingBufferChange)
				return;
			lines = null;
			var old = lastState;
			lastState = new ViewState (this, ViewportWidth, ViewportHeight);
			var formatted = TextViewLines;
			try {
				LayoutChanged?.Invoke (this, new TextViewLayoutChangedEventArgs (old, lastState, formatted.ToList (), Array.Empty<ITextViewLine> ()));
			} catch (Exception ex) {
				LoggingService.LogInternalError ("A text view layout listener failed", ex);
			}
		}

		void OnCaretPositionChanged (object sender, EventArgs e)
		{
			if (mirror.IsApplyingBufferChange)
				return;
			if (!applyingBroker)
				preferredX = TextArea.Caret.Line > 0 && IsMeasured ? CaretBounds.Left : -1;
			caret.RaisePositionChanged ();
			PushToBroker ();
		}

		void OnSelectionChanged (object sender, EventArgs e)
		{
			if (mirror.IsApplyingBufferChange)
				return;
			selection.RaiseSelectionChanged ();
			PushToBroker ();
		}

		void PushToBroker ()
		{
			if (IsClosed || applyingBroker || mirror.IsApplyingBufferChange || TextSnapshot.Length != Document.TextLength)
				return;
			if (broker.CurrentSnapshot != TextSnapshot)
				RaiseLayoutChanged ();
			var snapshot = TextSnapshot;
			var anchor = new VirtualSnapshotPoint (snapshot, Math.Min (SelectionAnchor, snapshot.Length));
			var active = new VirtualSnapshotPoint (snapshot, Math.Min (SelectionActive, snapshot.Length));
			var target = new VsSelection (active, anchor, active);
			if (broker.PrimarySelection == target && !broker.HasMultipleSelections)
				return;
			pushingToBroker = true;
			try {
				broker.SetSelection (target);
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Could not synchronize the selection broker", ex);
			} finally {
				pushingToBroker = false;
			}
		}

		void OnBrokerChanged (object sender, EventArgs e)
		{
			if (pushingToBroker || IsClosed || mirror.IsApplyingBufferChange)
				return;
			var primary = broker.PrimarySelection;
			var snapshot = TextSnapshot;
			var anchor = primary.AnchorPoint.Position.TranslateTo (snapshot, PointTrackingMode.Positive).Position;
			var active = primary.ActivePoint.Position.TranslateTo (snapshot, PointTrackingMode.Positive).Position;
			var insertion = primary.InsertionPoint.Position.TranslateTo (snapshot, PointTrackingMode.Positive).Position;
			if (anchor == SelectionAnchor && active == SelectionActive && insertion == CaretOffset)
				return;
			applyingBroker = true;
			try {
				if (anchor == active) {
					TextArea.ClearSelection ();
					TextArea.Caret.Offset = Math.Min (insertion, Document.TextLength);
				} else {
					Select (anchor, active);
				}
			} finally {
				applyingBroker = false;
			}
		}

		void OnFocusChanged (object sender, EventArgs e)
		{
			var focused = TextArea.IsKeyboardFocusWithin;
			if (focused == hasAggregateFocus)
				return;
			hasAggregateFocus = focused;
			(focused ? GotAggregateFocus : LostAggregateFocus)?.Invoke (this, EventArgs.Empty);
		}

		void OnPointerHover (object sender, PointerEventArgs e)
		{
			var handler = MouseHover;
			if (handler == null)
				return;
			var position = surface.GetPositionFromPoint (e.GetPosition (surface));
			if (position == null)
				return;
			var offset = Math.Min (Document.GetOffset (position.Value.Location), TextSnapshot.Length);
			var point = new SnapshotPoint (TextSnapshot, offset);
			handler (this, new MouseHoverEventArgs (this, offset, BufferGraph.CreateMappingPoint (point, PointTrackingMode.Positive)));
		}

		public void ScrollViewportVerticallyByPixels (double distanceToScroll) => ScrollVerticallyTo (ViewportTop - distanceToScroll);

		public void ScrollViewportVerticallyByLine (ScrollDirection direction) => ScrollViewportVerticallyByLines (direction, 1);

		public void ScrollViewportVerticallyByLines (ScrollDirection direction, int count)
			=> ScrollVerticallyTo (ViewportTop + (direction == ScrollDirection.Up ? -1 : 1) * count * LineHeight);

		public bool ScrollViewportVerticallyByPage (ScrollDirection direction)
		{
			var before = ViewportTop;
			ScrollVerticallyTo (ViewportTop + (direction == ScrollDirection.Up ? -1 : 1) * Math.Max (LineHeight, ViewportHeight - LineHeight));
			return Math.Abs (RenderView.VerticalOffset - before) >= ViewportHeight - LineHeight;
		}

		public void ScrollViewportHorizontallyByPixels (double distanceToScroll) => ViewportLeft += distanceToScroll;

		public void EnsureSpanVisible (SnapshotSpan span) => EnsureSpanVisible (span, EnsureSpanVisibleOptions.None);

		public void EnsureSpanVisible (SnapshotSpan span, EnsureSpanVisibleOptions options) => EnsureSpanVisible (new VirtualSnapshotSpan (span), options);

		public void EnsureSpanVisible (VirtualSnapshotSpan span, EnsureSpanVisibleOptions options)
		{
			var snapshot = TextSnapshot;
			var start = span.Start.Position.TranslateTo (snapshot, PointTrackingMode.Negative);
			var end = span.End.Position.TranslateTo (snapshot, PointTrackingMode.Positive);
			if ((options & EnsureSpanVisibleOptions.ShowStart) == 0)
				ScrollTo (end);
			ScrollTo (start);
		}

		void ScrollTo (SnapshotPoint point)
		{
			var line = point.GetContainingLine ();
			surface.ScrollTo (line.LineNumber + 1, point.Position - line.Start.Position + 1);
		}
	}
}
