//
// ModernTextEditorView.Chrome.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	sealed partial class ModernTextEditorView : IModernCodeDocument
	{
		static readonly TimeSpan AnalysisDelay = TimeSpan.FromMilliseconds (250);

		DispatcherTimer analysisTimer;
		CancellationTokenSource symbolPathCancellation;
		bool textChangedSinceAnalysis = true;

		public IReadOnlyList<SymbolCrumb> SymbolPath { get; private set; } = Array.Empty<SymbolCrumb> ();

		public Microsoft.CodeAnalysis.Document RoslynDocument => RoslynServices.IsCSharp (document.FileName) ? RoslynServices.FindDocument (document.FileName) : null;

		public event EventHandler SymbolPathChanged;

		public event EventHandler Analyzed;

		void InitializeChrome (TextEditorType editorType)
		{
			if (editorType != TextEditorType.Default)
				return;
			root.ColumnDefinitions = new ColumnDefinitions ("*,Auto");
			var minimap = new Minimap (surface);
			Grid.SetColumn (minimap, 1);
			root.Children.Add (minimap);
			analysisTimer = new DispatcherTimer (AnalysisDelay, DispatcherPriority.Background, OnAnalysisTimer);
			surface.TextArea.Caret.PositionChanged += OnCaretMovedForAnalysis;
			surface.Document.Changed += OnTextChangedForAnalysis;
			document.FileNameChanged += OnTextChangedForAnalysis;
			ScheduleAnalysis ();
		}

		void OnCaretMovedForAnalysis (object sender, EventArgs e) => ScheduleAnalysis ();

		void OnTextChangedForAnalysis (object sender, EventArgs e)
		{
			textChangedSinceAnalysis = true;
			ScheduleAnalysis ();
		}

		void ScheduleAnalysis ()
		{
			if (analysisTimer == null)
				return;
			analysisTimer.Stop ();
			analysisTimer.Start ();
		}

		void OnAnalysisTimer (object sender, EventArgs e)
		{
			analysisTimer.Stop ();
			if (textChangedSinceAnalysis) {
				textChangedSinceAnalysis = false;
				Analyzed?.Invoke (this, EventArgs.Empty);
			}
			UpdateSymbolPathAsync ().Ignore ();
		}

		internal async Task UpdateSymbolPathAsync ()
		{
			var token = RestartSymbolPathCancellation ();
			var roslynDocument = RoslynDocument;
			if (roslynDocument == null)
				return;
			try {
				var path = await RoslynServices.SymbolPathAsync (roslynDocument, surface.CaretOffset, token);
				if (token.IsCancellationRequested || path.SequenceEqual (SymbolPath))
					return;
				SymbolPath = path;
				SymbolPathChanged?.Invoke (this, EventArgs.Empty);
				Shell.ModernWorkbench.Instance?.Documents?.UpdateBreadcrumb ();
			} catch (OperationCanceledException) {
			} catch (Exception ex) {
				LoggingService.LogError ("Could not compute the symbol path of " + document.FileName, ex);
			}
		}

		public void GoTo (int line, int column)
		{
			var textDocument = surface.Document;
			line = Math.Clamp (line, 1, textDocument.LineCount);
			var documentLine = textDocument.GetLineByNumber (line);
			surface.CaretOffset = documentLine.Offset + Math.Clamp (column - 1, 0, documentLine.Length);
			surface.ScrollTo (line, column);
			surface.TextArea.Focus ();
		}

		CancellationToken RestartSymbolPathCancellation ()
		{
			CancelSymbolPath ();
			symbolPathCancellation = new CancellationTokenSource ();
			return symbolPathCancellation.Token;
		}

		void CancelSymbolPath ()
		{
			symbolPathCancellation?.Cancel ();
			symbolPathCancellation?.Dispose ();
			symbolPathCancellation = null;
		}

		void DisposeChrome ()
		{
			CancelSymbolPath ();
			if (analysisTimer == null)
				return;
			analysisTimer.Stop ();
			surface.TextArea.Caret.PositionChanged -= OnCaretMovedForAnalysis;
			surface.Document.Changed -= OnTextChangedForAnalysis;
			document.FileNameChanged -= OnTextChangedForAnalysis;
			analysisTimer = null;
		}
	}
}
