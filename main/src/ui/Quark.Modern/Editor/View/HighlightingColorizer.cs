//
// HighlightingColorizer.cs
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
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using MonoDevelop.Components;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Highlighting;
using Quark.Modern.Styling;
using HslColor = MonoDevelop.Components.HslColor;
using IDocumentLine = MonoDevelop.Ide.Editor.IDocumentLine;

namespace Quark.Modern.Editor
{
	sealed class HighlightingColorizer : DocumentColorizingTransformer, IDisposable
	{
		readonly ModernTextEditorView owner;
		readonly Dictionary<HslColor, IBrush> brushes = new Dictionary<HslColor, IBrush> ();
		readonly Dictionary<int, HighlightedLine> arrived = new Dictionary<int, HighlightedLine> ();
		ISyntaxHighlighting syntax;
		SemanticHighlighting semantic;
		EditorTheme theme;
		bool enabled = true;

		public HighlightingColorizer (ModernTextEditorView owner)
		{
			this.owner = owner;
			theme = CurrentTheme ();
		}

		public bool Enabled {
			get => enabled;
			set {
				if (enabled == value)
					return;
				enabled = value;
				Redraw ();
			}
		}

		public ISyntaxHighlighting Syntax {
			get => syntax;
			set {
				if (syntax == value)
					return;
				if (syntax != null)
					syntax.HighlightingStateChanged -= OnHighlightingStateChanged;
				syntax = value;
				if (syntax != null)
					syntax.HighlightingStateChanged += OnHighlightingStateChanged;
				Redraw ();
			}
		}

		public SemanticHighlighting Semantic {
			get => semantic;
			set {
				if (semantic == value)
					return;
				if (semantic != null)
					semantic.SemanticHighlightingUpdated -= OnSemanticUpdated;
				semantic = value;
				if (semantic != null)
					semantic.SemanticHighlightingUpdated += OnSemanticUpdated;
				Redraw ();
			}
		}

		public EditorTheme ColorTheme => theme;

		public void ThemeChanged ()
		{
			theme = CurrentTheme ();
			brushes.Clear ();
			arrived.Clear ();
		}

		static EditorTheme CurrentTheme ()
		{
			try {
				return SyntaxHighlightingService.GetDefaultColorStyle (ModernTheme.IsDark ? MonoDevelop.Ide.Theme.Dark : MonoDevelop.Ide.Theme.Light);
			} catch (Exception ex) {
				LoggingService.LogError ("Could not load the editor color theme", ex);
				return null;
			}
		}

		public IEnumerable<(int Offset, int Length, ChunkStyle Style)> GetChunks (IDocumentLine line)
		{
			if (theme == null || !enabled)
				yield break;
			var highlighted = Highlight (line);
			if (highlighted != null) {
				foreach (var segment in highlighted.Segments)
					yield return (line.Offset + segment.Offset, segment.Length, theme.GetChunkStyle (segment.ScopeStack));
			}
			if (semantic == null)
				yield break;
			IEnumerable<ColoredSegment> semanticSegments;
			try {
				semanticSegments = semantic.GetColoredSegments (new MonoDevelop.Core.Text.TextSegment (line.Offset, line.Length));
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Semantic highlighting failed", ex);
				yield break;
			}
			foreach (var segment in semanticSegments)
				yield return (segment.Offset, segment.Length, theme.GetChunkStyle (segment.ScopeStack));
		}

		HighlightedLine Highlight (IDocumentLine line)
		{
			if (syntax == null)
				return null;
			var lineNumber = line.LineNumber;
			if (arrived.Remove (lineNumber, out var cached) && cached.TextSegment.Length == line.Length)
				return cached;
			Task<HighlightedLine> task;
			try {
				task = syntax.GetHighlightedLineAsync (line, CancellationToken.None);
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Syntax highlighting failed", ex);
				return null;
			}
#pragma warning disable VSTHRD002
			if (task.IsCompleted)
				return task.Status == TaskStatus.RanToCompletion ? task.Result : null;
#pragma warning restore VSTHRD002
			DeliverLaterAsync (task, lineNumber).Ignore ();
			return null;
		}

		async Task DeliverLaterAsync (Task<HighlightedLine> task, int lineNumber)
		{
			HighlightedLine result;
			try {
#pragma warning disable VSTHRD003
				result = await task.ConfigureAwait (false);
#pragma warning restore VSTHRD003
			} catch (OperationCanceledException) {
				return;
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Syntax highlighting failed", ex);
				return;
			}
			if (result == null)
				return;
			await Dispatcher.UIThread.InvokeAsync (() => {
				arrived[lineNumber] = result;
				RedrawLine (lineNumber);
			});
		}

		protected override void ColorizeLine (DocumentLine line)
		{
			if (theme == null || !enabled || line.Length == 0)
				return;
			var documentLine = owner.TextDocument.GetLine (line.LineNumber);
			if (documentLine == null)
				return;
			foreach (var (offset, length, style) in GetChunks (documentLine)) {
				var start = Math.Max (offset, line.Offset);
				var end = Math.Min (offset + length, line.EndOffset);
				if (end <= start || style == null)
					continue;
				var foreground = style.TransparentForeground ? null : Brush (style.Foreground);
				var bold = style.FontWeight == Xwt.Drawing.FontWeight.Bold;
				var italic = style.FontStyle == Xwt.Drawing.FontStyle.Italic;
				ChangeLinePart (start, end, element => {
					if (foreground != null)
						element.TextRunProperties.SetForegroundBrush (foreground);
					if (bold || italic) {
						var face = element.TextRunProperties.Typeface;
						element.TextRunProperties.SetTypeface (new Typeface (face.FontFamily, italic ? FontStyle.Italic : face.Style, bold ? FontWeight.Bold : face.Weight));
					}
				});
			}
		}

		IBrush Brush (HslColor color)
		{
			if (brushes.TryGetValue (color, out var brush))
				return brush;
			Xwt.Drawing.Color rgb = color;
			brush = new SolidColorBrush (Color.FromArgb ((byte)(rgb.Alpha * 255), (byte)(rgb.Red * 255), (byte)(rgb.Green * 255), (byte)(rgb.Blue * 255)));
			brushes[color] = brush;
			return brush;
		}

		void OnHighlightingStateChanged (object sender, LineEventArgs e)
			=> Dispatcher.UIThread.Post (() => RedrawLine (e.Line?.LineNumber ?? 0));

		void OnSemanticUpdated (object sender, EventArgs e) => Dispatcher.UIThread.Post (Redraw);

		void RedrawLine (int lineNumber)
		{
			var view = owner.Surface.TextArea.TextView;
			var document = owner.Surface.Document;
			if (lineNumber < 1 || lineNumber > document.LineCount)
				view.Redraw ();
			else
				view.Redraw (document.GetLineByNumber (lineNumber));
		}

		void Redraw () => owner.Surface.TextArea.TextView.Redraw ();

		public void Dispose ()
		{
			Syntax = null;
			Semantic = null;
		}
	}
}
