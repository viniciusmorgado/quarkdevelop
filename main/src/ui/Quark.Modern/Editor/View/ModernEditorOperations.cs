//
// ModernEditorOperations.cs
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
using System.Linq;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Formatting;
using Microsoft.VisualStudio.Text.Operations;
using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	sealed class ModernEditorOperations : IMonoDevelopEditorOperations
	{
		readonly ModernTextEditorView owner;
		readonly ModernTextView view;
		readonly IEditorOperations inner;

		public ModernEditorOperations (ModernTextEditorView owner, ModernTextView view)
		{
			this.owner = owner;
			this.view = view;
			inner = view.EditorOperations;
		}

		ITextUndoHistory History {
			get {
				var registry = ModernTextEditorView.UndoHistoryRegistry;
				return registry != null && registry.TryGetHistory (view.TextBuffer, out var history) ? history : null;
			}
		}

		internal bool CanUndo => History?.CanUndo ?? false;

		internal bool CanRedo => History?.CanRedo ?? false;

		public void Undo ()
		{
			var history = History;
			if (history != null && history.CanUndo)
				history.Undo (1);
		}

		public void Redo ()
		{
			var history = History;
			if (history != null && history.CanRedo)
				history.Redo (1);
		}

		public void SwitchCaretMode ()
		{
			var overwrite = !view.Options.GetOptionValue (DefaultTextViewOptions.OverwriteModeId);
			view.Options.SetOptionValue (DefaultTextViewOptions.OverwriteModeId, overwrite);
			owner.Surface.TextArea.OverstrikeMode = overwrite;
		}

		public void DeletePreviousSubword () => DeleteTo (SubwordBoundary (view.Caret.Position.BufferPosition, false));

		public void DeleteNextSubword () => DeleteTo (SubwordBoundary (view.Caret.Position.BufferPosition, true));

		public void MoveToNextSubWord () => view.Caret.MoveTo (SubwordBoundary (view.Caret.Position.BufferPosition, true));

		public void MoveToPrevSubWord () => view.Caret.MoveTo (SubwordBoundary (view.Caret.Position.BufferPosition, false));

		public void StartCaretPulseAnimation () => owner.StartCaretPulseAnimation ();

		public void JoinLines ()
		{
			var snapshot = view.TextSnapshot;
			var caret = view.Caret.Position.BufferPosition;
			var line = caret.GetContainingLine ();
			if (line.LineNumber + 1 >= snapshot.LineCount)
				return;
			var next = snapshot.GetLineFromLineNumber (line.LineNumber + 1);
			var text = next.GetText ();
			var trimmed = text.Length - text.TrimStart ().Length;
			using var edit = view.TextBuffer.CreateEdit ();
			edit.Replace (Span.FromBounds (line.End, next.Start + trimmed), line.Length > 0 && trimmed < text.Length ? " " : "");
			edit.Apply ();
		}

		public void MoveBlockUp () => MoveBlock (true);

		public void MoveBlockDown () => MoveBlock (false);

		public void ToggleBlockSelectionMode ()
			=> view.Selection.Mode = view.Selection.Mode == TextSelectionMode.Box ? TextSelectionMode.Stream : TextSelectionMode.Box;

		public void ShowQuickInfo () => Hosting.Unavailable.Notify (MonoDevelop.Core.GettextCatalog.GetString ("Quick info"));

		void MoveBlock (bool up)
		{
			var snapshot = view.TextSnapshot;
			var selection = view.Selection;
			var firstLine = selection.Start.Position.GetContainingLine ();
			var lastLine = selection.End.Position.GetContainingLine ();
			if (!selection.IsEmpty && selection.End.Position == lastLine.Start && lastLine.LineNumber > firstLine.LineNumber)
				lastLine = snapshot.GetLineFromLineNumber (lastLine.LineNumber - 1);
			if (up ? firstLine.LineNumber == 0 : lastLine.LineNumber + 1 >= snapshot.LineCount)
				return;
			var block = new SnapshotSpan (firstLine.Start, lastLine.EndIncludingLineBreak);
			var other = up ? snapshot.GetLineFromLineNumber (firstLine.LineNumber - 1) : snapshot.GetLineFromLineNumber (lastLine.LineNumber + 1);
			var blockText = block.GetText ();
			var otherText = other.GetTextIncludingLineBreak ();
			if (!blockText.EndsWith ('\n') && !blockText.EndsWith ('\r')) {
				var lineBreak = other.GetLineBreakText ();
				blockText += lineBreak;
				otherText = otherText.Substring (0, otherText.Length - lineBreak.Length);
			}
			var caretColumn = view.Caret.Position.BufferPosition - view.Caret.Position.BufferPosition.GetContainingLine ().Start;
			var caretLine = view.Caret.Position.BufferPosition.GetContainingLine ().LineNumber + (up ? -1 : 1);
			var replaced = up ? Span.FromBounds (other.Start, block.End) : Span.FromBounds (block.Start, other.EndIncludingLineBreak);
			using (var edit = view.TextBuffer.CreateEdit ()) {
				edit.Replace (replaced, up ? blockText + otherText : otherText + blockText);
				edit.Apply ();
			}
			var current = view.TextSnapshot;
			var targetLine = current.GetLineFromLineNumber (Math.Clamp (caretLine, 0, current.LineCount - 1));
			view.Caret.MoveTo (targetLine.Start + Math.Min (caretColumn, targetLine.Length));
		}

		void DeleteTo (SnapshotPoint target)
		{
			var caret = view.Caret.Position.BufferPosition;
			if (target == caret)
				return;
			view.TextBuffer.Delete (target < caret ? Span.FromBounds (target, caret) : Span.FromBounds (caret, target));
		}

		static SnapshotPoint SubwordBoundary (SnapshotPoint start, bool forward)
		{
			var snapshot = start.Snapshot;
			var position = start.Position;
			if (forward) {
				if (position >= snapshot.Length)
					return start;
				var kind = Kind (snapshot[position]);
				position++;
				while (position < snapshot.Length && Continues (snapshot[position - 1], snapshot[position], kind))
					position++;
			} else {
				if (position <= 0)
					return start;
				position--;
				var kind = Kind (snapshot[position]);
				while (position > 0 && Continues (snapshot[position], snapshot[position - 1], kind) && !(char.IsUpper (snapshot[position]) && char.IsLower (snapshot[position - 1])))
					position--;
				if (position > 0 && kind == 1 && char.IsUpper (snapshot[position - 1]) && char.IsLower (snapshot[position]))
					position--;
			}
			return new SnapshotPoint (snapshot, position);
		}

		static int Kind (char c) => char.IsWhiteSpace (c) ? 0 : char.IsLetterOrDigit (c) || c == '_' ? 1 : 2;

		static bool Continues (char previous, char next, int kind)
		{
			if (Kind (next) != kind)
				return false;
			if (kind != 1)
				return true;
			if (next == '_' || previous == '_')
				return false;
			return !(char.IsLower (previous) && char.IsUpper (next));
		}

		public ITextView TextView => view;

		public IEditorOptions Options => inner.Options;

		public ITrackingSpan ProvisionalCompositionSpan => inner.ProvisionalCompositionSpan;

		public string SelectedText => inner.SelectedText;

		public bool CanPaste => owner.EnablePaste;

		public bool CanDelete => owner.EnableDelete;

		public bool CanCut => owner.EnableCut;

		public bool CopySelection ()
		{
			owner.Copy ();
			return true;
		}

		public bool CutSelection ()
		{
			owner.Cut ();
			return true;
		}

		public bool Paste ()
		{
			owner.Paste ();
			return true;
		}

		public bool CutFullLine ()
		{
			var line = view.Caret.Position.BufferPosition.GetContainingLine ();
			view.Selection.Select (line.ExtentIncludingLineBreak, false);
			owner.Cut ();
			return true;
		}

		public void SelectAndMoveCaret (VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint) => inner.SelectAndMoveCaret (anchorPoint, activePoint);

		public void SelectAndMoveCaret (VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint, TextSelectionMode selectionMode) => inner.SelectAndMoveCaret (anchorPoint, activePoint, selectionMode);

		public void SelectAndMoveCaret (VirtualSnapshotPoint anchorPoint, VirtualSnapshotPoint activePoint, TextSelectionMode selectionMode, EnsureSpanVisibleOptions? scrollOptions) => inner.SelectAndMoveCaret (anchorPoint, activePoint, selectionMode, scrollOptions);

		public void MoveToNextCharacter (bool extendSelection) => inner.MoveToNextCharacter (extendSelection);

		public void MoveToPreviousCharacter (bool extendSelection) => inner.MoveToPreviousCharacter (extendSelection);

		public void MoveToNextWord (bool extendSelection) => inner.MoveToNextWord (extendSelection);

		public void MoveToPreviousWord (bool extendSelection) => inner.MoveToPreviousWord (extendSelection);

		public void MoveLineUp (bool extendSelection) => inner.MoveLineUp (extendSelection);

		public void MoveLineDown (bool extendSelection) => inner.MoveLineDown (extendSelection);

		public void PageUp (bool extendSelection) => inner.PageUp (extendSelection);

		public void PageDown (bool extendSelection) => inner.PageDown (extendSelection);

		public void MoveToEndOfLine (bool extendSelection) => inner.MoveToEndOfLine (extendSelection);

		public void MoveToStartOfLine (bool extendSelection) => inner.MoveToStartOfLine (extendSelection);

		public void MoveToHome (bool extendSelection) => inner.MoveToHome (extendSelection);

		public void GotoLine (int lineNumber) => inner.GotoLine (lineNumber);

		public void MoveToStartOfDocument (bool extendSelection) => inner.MoveToStartOfDocument (extendSelection);

		public void MoveToEndOfDocument (bool extendSelection) => inner.MoveToEndOfDocument (extendSelection);

		public void MoveCurrentLineToTop () => inner.MoveCurrentLineToTop ();

		public void MoveCurrentLineToBottom () => inner.MoveCurrentLineToBottom ();

		public void MoveToStartOfLineAfterWhiteSpace (bool extendSelection) => inner.MoveToStartOfLineAfterWhiteSpace (extendSelection);

		public void MoveToStartOfNextLineAfterWhiteSpace (bool extendSelection) => inner.MoveToStartOfNextLineAfterWhiteSpace (extendSelection);

		public void MoveToStartOfPreviousLineAfterWhiteSpace (bool extendSelection) => inner.MoveToStartOfPreviousLineAfterWhiteSpace (extendSelection);

		public void MoveToLastNonWhiteSpaceCharacter (bool extendSelection) => inner.MoveToLastNonWhiteSpaceCharacter (extendSelection);

		public void MoveToTopOfView (bool extendSelection) => inner.MoveToTopOfView (extendSelection);

		public void MoveToBottomOfView (bool extendSelection) => inner.MoveToBottomOfView (extendSelection);

		public void SwapCaretAndAnchor () => inner.SwapCaretAndAnchor ();

		public bool Backspace () => inner.Backspace ();

		public bool DeleteWordToRight () => inner.DeleteWordToRight ();

		public bool DeleteWordToLeft () => inner.DeleteWordToLeft ();

		public bool DeleteToEndOfLine () => inner.DeleteToEndOfLine ();

		public bool DeleteToBeginningOfLine () => inner.DeleteToBeginningOfLine ();

		public bool DeleteBlankLines () => inner.DeleteBlankLines ();

		public bool DeleteHorizontalWhiteSpace () => inner.DeleteHorizontalWhiteSpace ();

		public bool InsertNewLine ()
		{
			owner.InsertNewLine ();
			return true;
		}

		public bool OpenLineAbove () => inner.OpenLineAbove ();

		public bool OpenLineBelow () => inner.OpenLineBelow ();

		public bool Indent () => inner.Indent ();

		public bool Unindent () => inner.Unindent ();

		public bool IncreaseLineIndent () => inner.IncreaseLineIndent ();

		public bool DecreaseLineIndent () => inner.DecreaseLineIndent ();

		public bool InsertText (string text) => inner.InsertText (text);

		public bool InsertTextAsBox (string text, out VirtualSnapshotPoint boxStart, out VirtualSnapshotPoint boxEnd) => inner.InsertTextAsBox (text, out boxStart, out boxEnd);

		public bool InsertProvisionalText (string text) => inner.InsertProvisionalText (text);

		public bool Delete () => inner.Delete ();

		public bool DeleteFullLine () => inner.DeleteFullLine ();

		public bool ReplaceSelection (string text) => inner.ReplaceSelection (text);

		public bool TransposeCharacter () => inner.TransposeCharacter ();

		public bool TransposeLine () => inner.TransposeLine ();

		public bool TransposeWord () => inner.TransposeWord ();

		public bool MakeLowercase () => inner.MakeLowercase ();

		public bool MakeUppercase () => inner.MakeUppercase ();

		public bool ToggleCase () => inner.ToggleCase ();

		public bool Capitalize () => inner.Capitalize ();

		public bool ReplaceText (Span replaceSpan, string text) => inner.ReplaceText (replaceSpan, text);

		public int ReplaceAllMatches (string searchText, string replaceText, bool matchCase, bool matchWholeWord, bool useRegularExpressions)
			=> inner.ReplaceAllMatches (searchText, replaceText, matchCase, matchWholeWord, useRegularExpressions);

		public bool InsertFile (string filePath) => inner.InsertFile (filePath);

		public bool Tabify () => inner.Tabify ();

		public bool Untabify () => inner.Untabify ();

		public bool ConvertSpacesToTabs () => inner.ConvertSpacesToTabs ();

		public bool ConvertTabsToSpaces () => inner.ConvertTabsToSpaces ();

		public bool NormalizeLineEndings (string replacement) => inner.NormalizeLineEndings (replacement);

		public void SelectCurrentWord () => inner.SelectCurrentWord ();

		public void SelectEnclosing () => inner.SelectEnclosing ();

		public void SelectFirstChild () => inner.SelectFirstChild ();

		public void SelectNextSibling (bool extendSelection) => inner.SelectNextSibling (extendSelection);

		public void SelectPreviousSibling (bool extendSelection) => inner.SelectPreviousSibling (extendSelection);

		public void SelectLine (ITextViewLine viewLine, bool extendSelection) => inner.SelectLine (viewLine, extendSelection);

		public void SelectAll () => owner.SelectAll ();

		public void ExtendSelection (int newEnd) => inner.ExtendSelection (newEnd);

		public void MoveCaret (ITextViewLine textLine, double horizontalOffset, bool extendSelection) => inner.MoveCaret (textLine, horizontalOffset, extendSelection);

		public void ResetSelection () => inner.ResetSelection ();

		public void ScrollUpAndMoveCaretIfNecessary () => inner.ScrollUpAndMoveCaretIfNecessary ();

		public void ScrollDownAndMoveCaretIfNecessary () => inner.ScrollDownAndMoveCaretIfNecessary ();

		public void ScrollPageUp () => inner.ScrollPageUp ();

		public void ScrollPageDown () => inner.ScrollPageDown ();

		public void ScrollColumnLeft () => inner.ScrollColumnLeft ();

		public void ScrollColumnRight () => inner.ScrollColumnRight ();

		public void ScrollLineBottom () => inner.ScrollLineBottom ();

		public void ScrollLineTop () => inner.ScrollLineTop ();

		public void ScrollLineCenter () => inner.ScrollLineCenter ();

		public void AddBeforeTextBufferChangePrimitive () => inner.AddBeforeTextBufferChangePrimitive ();

		public void AddAfterTextBufferChangePrimitive () => inner.AddAfterTextBufferChangePrimitive ();

		public void ZoomIn () => owner.ZoomIn ();

		public void ZoomOut () => owner.ZoomOut ();

		public void ZoomTo (double zoomLevel) => owner.ZoomLevel = zoomLevel / 100.0;

		public string GetWhitespaceForVirtualSpace (VirtualSnapshotPoint point) => inner.GetWhitespaceForVirtualSpace (point);
	}
}
