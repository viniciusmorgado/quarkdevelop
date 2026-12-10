//
// ModernTextEditorView.Completion.cs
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
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using MonoDevelop.Core;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView : ICompletionWidget2
	{
		static readonly TimeSpan QuickInfoDelay = TimeSpan.FromMilliseconds (500);

		DispatcherTimer quickInfoTimer;
		CancellationTokenSource quickInfoCancellation;
		EditorPopup quickInfoPopup;
		EditorPopup tooltipWindowPopup;
		Point quickInfoPoint;
		TooltipItem quickInfoItem;

		public event EventHandler CompletionContextChanged;

		internal MonoDevelop.Ide.Editor.TextEditor Owner { get; set; }

		internal TooltipItem QuickInfoItem => quickInfoItem;

		internal TooltipInformationView QuickInfoContent => quickInfoPopup?.Popup.Child as TooltipInformationView;

		void InitializeCompletion ()
		{
			quickInfoTimer = new DispatcherTimer { Interval = QuickInfoDelay };
			quickInfoTimer.Tick += OnQuickInfoTimer;
			surface.TextArea.TextView.PointerMoved += OnQuickInfoPointerMoved;
			surface.TextArea.TextView.PointerExited += OnQuickInfoPointerExited;
			surface.TextArea.Caret.PositionChanged += OnCompletionCaretMoved;
		}

		void DisposeCompletion ()
		{
			quickInfoTimer.Stop ();
			quickInfoTimer.Tick -= OnQuickInfoTimer;
			surface.TextArea.TextView.PointerMoved -= OnQuickInfoPointerMoved;
			surface.TextArea.TextView.PointerExited -= OnQuickInfoPointerExited;
			surface.TextArea.Caret.PositionChanged -= OnCompletionCaretMoved;
			HideQuickInfo ();
			quickInfoPopup?.Detach ();
			tooltipWindowPopup?.Detach ();
			Owner = null;
		}

		void OnCompletionCaretMoved (object sender, EventArgs e)
		{
			if (!mirror.IsApplyingBufferChange)
				CompletionContextChanged?.Invoke (this, EventArgs.Empty);
		}

		internal void HostPopup (Popup popup)
		{
			if (popup.Parent is Panel previous && previous != root)
				previous.Children.Remove (popup);
			if (!root.Children.Contains (popup))
				root.Children.Add (popup);
		}

		internal void ReleasePopup (Popup popup) => root.Children.Remove (popup);

		internal Rect? CaretRect (int offset)
		{
			var view = surface.TextArea.TextView;
			if (!view.VisualLinesValid && view.Bounds.Height <= 0)
				return null;
			var location = surface.Document.GetLocation (Math.Clamp (offset, 0, surface.Document.TextLength));
			var top = view.GetVisualPosition (new TextViewPosition (location), VisualYPosition.LineTop) - view.ScrollOffset;
			var bottom = view.GetVisualPosition (new TextViewPosition (location), VisualYPosition.LineBottom) - view.ScrollOffset;
			return new Rect (top.X, top.Y, 1, Math.Max (1, bottom.Y - top.Y));
		}

		CodeCompletionContext ICompletionWidget.CurrentCodeCompletionContext => ((ICompletionWidget)this).CreateCodeCompletionContext (CaretOffset);

		int ICompletionWidget.TextLength => document.Length;

		int ICompletionWidget.SelectedLength => IsSomethingSelected ? surface.TextArea.Selection.Length : 0;

		string ICompletionWidget.GetText (int startOffset, int endOffset)
		{
			var start = Math.Clamp (Math.Min (startOffset, endOffset), 0, document.Length);
			var end = Math.Clamp (Math.Max (startOffset, endOffset), 0, document.Length);
			return document.GetTextBetween (start, end);
		}

		char ICompletionWidget.GetChar (int offset) => offset >= 0 && offset < document.Length ? document.GetCharAt (offset) : '\0';

		void ICompletionWidget.Replace (int offset, int count, string text) => document.ReplaceText (offset, count, text);

		CodeCompletionContext ICompletionWidget.CreateCodeCompletionContext (int triggerOffset)
		{
			var location = surface.Document.GetLocation (Math.Clamp (CaretOffset, 0, surface.Document.TextLength));
			return new ModernCodeCompletionContext (this, CaretOffset) {
				TriggerOffset = triggerOffset,
				TriggerLine = location.Line,
				TriggerLineOffset = location.Column - 1,
			};
		}

		string ICompletionWidget.GetCompletionText (CodeCompletionContext ctx)
		{
			if (ctx == null)
				return null;
			var start = Math.Clamp (Math.Min (ctx.TriggerOffset, CaretOffset), 0, document.Length);
			var end = Math.Clamp (Math.Max (ctx.TriggerOffset, CaretOffset), 0, document.Length);
			return document.GetTextBetween (start, end);
		}

		void ICompletionWidget.SetCompletionText (CodeCompletionContext ctx, string partialWord, string completeWord)
		{
			ArgumentNullException.ThrowIfNull (completeWord);
			((ICompletionWidget)this).SetCompletionText (ctx, partialWord, completeWord, completeWord.Length);
		}

		void ICompletionWidget.SetCompletionText (CodeCompletionContext ctx, string partialWord, string completeWord, int completeWordOffset)
		{
			ArgumentNullException.ThrowIfNull (ctx);
			ArgumentNullException.ThrowIfNull (completeWord);
			using (document.OpenUndoGroup ()) {
				var triggerOffset = ctx.TriggerOffset;
				var length = string.IsNullOrEmpty (partialWord) ? 0 : partialWord.Length;
				if (completeWord.EndsWith (':') && document.Length > triggerOffset + length && document.GetCharAt (triggerOffset + length) == ':')
					length++;
				if (IsSomethingSelected) {
					var selection = SelectionRange;
					if (selection.Offset < ctx.TriggerOffset)
						triggerOffset = ctx.TriggerOffset - selection.Length;
					document.RemoveText (selection.Offset, selection.Length);
					ClearSelection ();
					length = 0;
				}
				var caretMark = completeWord.IndexOf ('|');
				if (caretMark >= 0)
					completeWord = completeWord.Remove (caretMark, 1);
				triggerOffset = Math.Clamp (triggerOffset, 0, document.Length);
				length = Math.Clamp (length, 0, document.Length - triggerOffset);
				document.ReplaceText (triggerOffset, length, completeWord);
				CaretOffset = triggerOffset + (caretMark >= 0 ? caretMark : completeWord.Length);
			}
		}

		void ICompletionWidget2.NotifyCompletionWindowClosed ()
		{
		}

		void OnQuickInfoPointerMoved (object sender, PointerEventArgs e)
		{
			var point = e.GetPosition (surface.TextArea.TextView);
			if (quickInfoItem != null && OffsetAt (point) is { } offset && offset >= quickInfoItem.Offset && offset <= quickInfoItem.EndOffset)
				return;
			HideQuickInfo ();
			quickInfoPoint = point;
			quickInfoTimer.Stop ();
			if (tooltipProviders.Count > 0)
				quickInfoTimer.Start ();
		}

		void OnQuickInfoPointerExited (object sender, PointerEventArgs e)
		{
			quickInfoTimer.Stop ();
			if (quickInfoPopup?.Popup.Child?.IsPointerOver != true)
				HideQuickInfo ();
		}

		void OnQuickInfoTimer (object sender, EventArgs e)
		{
			quickInfoTimer.Stop ();
			if (OffsetAt (quickInfoPoint) is { } offset)
				ShowQuickInfoAsync (offset).Ignore ();
		}

		internal async Task<TooltipItem> ShowQuickInfoAsync (int offset)
		{
			if (quickInfoCancellation != null)
				await quickInfoCancellation.CancelAsync ();
			var cancellation = quickInfoCancellation = new CancellationTokenSource ();
			var editor = Owner ?? DocumentController?.GetContent<MonoDevelop.Ide.Editor.TextEditor> ();
			var context = DocumentController?.Document?.DocumentContext;
			if (editor == null)
				return null;
			foreach (var provider in tooltipProviders.OfType<TooltipItemProvider> ().ToList ()) {
				TooltipItem item;
				try {
					item = await provider.GetItem (editor, context, offset, cancellation.Token);
				} catch (OperationCanceledException) {
					return null;
				} catch (Exception ex) {
					LoggingService.LogError ("A tooltip provider failed", ex);
					continue;
				}
				if (cancellation.IsCancellationRequested || disposed)
					return null;
				if (item == null || !ShowQuickInfo (item))
					continue;
				return item;
			}
			return null;
		}

		bool ShowQuickInfo (TooltipItem item)
		{
			var content = QuickInfoContent ?? new TooltipInformationView ();
			switch (item.Item) {
			case TooltipInformation information when !information.IsEmpty:
				content.Show (information);
				break;
			case string text when !string.IsNullOrWhiteSpace (text):
				content.ShowText (text);
				break;
			case MonoDevelop.Ide.TypeSystem.Error error:
				content.ShowText (error.Message);
				break;
			default:
				return false;
			}
			quickInfoPopup ??= new EditorPopup (content);
			quickInfoPopup.Attach (this);
			var anchor = CaretRect (item.Offset);
			if (anchor == null)
				return false;
			quickInfoPopup.PlaceAbove (anchor.Value);
			quickInfoItem = item;
			quickInfoPopup.Show ();
			return true;
		}

		internal void HideQuickInfo ()
		{
			quickInfoCancellation?.Cancel ();
			quickInfoCancellation = null;
			quickInfoItem = null;
			quickInfoPopup?.Hide ();
		}

		void ShowTooltipControl (MonoDevelop.Components.Window window)
		{
			if (window?.nativeWidget is not Control control || control is TopLevel)
				return;
			tooltipWindowPopup?.Detach ();
			tooltipWindowPopup = new EditorPopup (control);
			tooltipWindowPopup.Attach (this);
			var anchor = CaretRect (CaretOffset);
			if (anchor == null)
				return;
			tooltipWindowPopup.PlaceBelow (anchor.Value);
			tooltipWindowPopup.Show ();
		}

		void HideTooltipControl ()
		{
			tooltipWindowPopup?.Detach ();
			tooltipWindowPopup = null;
		}

		sealed class ModernCodeCompletionContext : CodeCompletionContext
		{
			readonly ModernTextEditorView owner;
			readonly int caretOffset;

			public ModernCodeCompletionContext (ModernTextEditorView owner, int caretOffset)
			{
				this.owner = owner;
				this.caretOffset = caretOffset;
			}

			public override Task<(int x, int y, int textHeight)> GetCoordinatesAsync ()
			{
				var rect = owner.CaretRect (caretOffset);
				var view = owner.surface.TextArea.TextView;
				if (rect == null || TopLevel.GetTopLevel (view) == null)
					return Task.FromResult ((0, 0, (int)owner.LineHeight));
				var bottom = view.PointToScreen (rect.Value.BottomLeft);
				var top = view.PointToScreen (rect.Value.TopLeft);
				return Task.FromResult ((bottom.X, bottom.Y, Math.Max (1, bottom.Y - top.Y)));
			}
		}
	}
}
