//
// CodeEditor.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Folding;
using AvaloniaEdit.Highlighting;
using Microsoft.VisualStudio.Text;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.Gui.Documents;
using MonoDevelop.Ide.TextEditing;
using MonoDevelop.Ide.TypeSystem;
using MonoDevelop.Projects;
using Quark.Modern.Shell;
using Quark.Modern.Styling;

namespace Quark.Modern.Editor
{
	sealed partial class CodeEditor : Grid, IDisposable, ICaretNavigator, ICommandDelegator
	{
		const int AnalysisDelay = 350;

		readonly TextEditor view;
		readonly SyntaxColorizer colorizer = new SyntaxColorizer ();
		readonly DiagnosticRenderer diagnostics;
		readonly CompletionController completion;
		readonly FoldingManager foldings;
		readonly DispatcherTimer analysisTimer;
		IReadOnlyList<CodeEditorExtension> extensions = Array.Empty<CodeEditorExtension> ();
		ITextBuffer buffer;
		IDisposable openDocument;
		FilePath fileName;
		WorkspaceObject owner;
		CancellationTokenSource analysis;
		bool applyingBufferChange;
		bool applyingEditorChange;
		bool replacingText;
		bool disposed;

		public CodeEditor (ITextBuffer buffer, FilePath fileName, WorkspaceObject owner)
		{
			ColumnDefinitions = new ColumnDefinitions ("*,Auto");
			view = new TextEditor {
				ShowLineNumbers = true,
				WordWrap = false,
				HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
				Padding = new Thickness (8, 0, 0, 0),
			};
			view.Options.ConvertTabsToSpaces = true;
			view.Options.IndentationSize = 4;
			view.Options.HighlightCurrentLine = true;
			view.Options.EnableHyperlinks = false;
			view.Options.EnableEmailHyperlinks = false;
			view.Options.CutCopyWholeLine = true;
			view.Bind (TextEditor.FontFamilyProperty, view.GetResourceObservable ("Font.Code"));
			view.Bind (TextEditor.FontSizeProperty, view.GetResourceObservable ("FontSize.Code"));
			Children.Add (view);
			var minimap = new Minimap (view);
			SetColumn (minimap, 1);
			Children.Add (minimap);

			var textView = view.TextArea.TextView;
			textView.LineTransformers.Add (colorizer);
			diagnostics = new DiagnosticRenderer (textView);
			textView.BackgroundRenderers.Add (diagnostics);
			foldings = FoldingManager.Install (view.TextArea);
			completion = new CompletionController (this);
			InitializeEditing ();

			view.Document.Changing += OnEditorChanging;
			view.Document.Changed += OnEditorChanged;
			view.TextArea.TextEntered += (sender, args) => completion.OnTextEntered (args.Text);
			view.TextArea.Caret.PositionChanged += (sender, args) => OnCaretMoved ();
			view.TextArea.GotFocus += (sender, args) => UpdateStatus ();
			textView.PointerHover += OnPointerHover;
			textView.PointerHoverStopped += (sender, args) => ToolTip.SetIsOpen (view, false);
			analysisTimer = new DispatcherTimer (TimeSpan.FromMilliseconds (AnalysisDelay), DispatcherPriority.Background, (sender, args) => {
				analysisTimer.Stop ();
				AnalyzeAsync ().Ignore ();
			});
			ModernTheme.Changed += OnThemeChanged;
			MonoDevelopWorkspace.LoadingFinished += OnWorkspaceLoaded;
			ApplyTheme ();

			SetFileName (fileName, owner);
			SetBuffer (buffer);
			extensions = CodeEditorExtensions.Create (this);
		}

		public IReadOnlyList<CodeEditorExtension> Extensions => extensions;

		object ICommandDelegator.GetDelegatedCommandTarget () => extensions.Count > 0 ? extensions[0] : null;

		public CompletionController Completion => completion;

		public int ColoredSpanCount => colorizer.Count;

		public TextArea TextArea => view.TextArea;

		public TextDocument Document => view.Document;

		public int CaretOffset => view.CaretOffset;

		public FilePath FileName => fileName;

		public IReadOnlyList<SymbolCrumb> SymbolPath { get; private set; } = Array.Empty<SymbolCrumb> ();

		public IReadOnlyList<EditorDiagnostic> Diagnostics => diagnostics.Diagnostics;

		public event EventHandler SymbolPathChanged;

		public event EventHandler Analyzed;

		public Microsoft.CodeAnalysis.Document RoslynDocument => RoslynServices.IsCSharp (fileName) ? RoslynServices.FindDocument (fileName) : null;

		public void SetFileName (FilePath file, WorkspaceObject workspaceObject)
		{
			fileName = file;
			owner = workspaceObject;
			view.SyntaxHighlighting = RoslynServices.IsCSharp (file) ? null : HighlightingFor (file);
			UpdateIndentationStrategy ();
			RegisterOpenDocument ();
		}

		public void SetBuffer (ITextBuffer value)
		{
			if (buffer != null)
				buffer.Changed -= OnBufferChanged;
			buffer = value;
			applyingBufferChange = true;
			replacingText = true;
			try {
				view.Document.Text = buffer?.CurrentSnapshot.GetText () ?? "";
			} finally {
				applyingBufferChange = false;
				replacingText = false;
			}
			view.Document.UndoStack.ClearAll ();
			if (buffer != null)
				buffer.Changed += OnBufferChanged;
			RegisterOpenDocument ();
			ScheduleAnalysis ();
		}

		void RegisterOpenDocument ()
		{
			openDocument?.Dispose ();
			openDocument = null;
			if (buffer == null || fileName.IsNullOrEmpty || disposed)
				return;
			try {
				openDocument = IdeServices.TypeSystemService.RegisterOpenDocument (owner, fileName, buffer);
			} catch (Exception ex) {
				LoggingService.LogError ("Could not register the open document " + fileName, ex);
			}
		}

		void OnEditorChanging (object sender, DocumentChangeEventArgs e)
		{
			colorizer.Shift (e.Offset, e.RemovalLength, e.InsertionLength);
			diagnostics.Shift (e.Offset, e.RemovalLength, e.InsertionLength);
		}

		void OnEditorChanged (object sender, DocumentChangeEventArgs e)
		{
			NotifyLineCountChanged (e);
			if (applyingBufferChange || buffer == null)
				return;
			applyingEditorChange = true;
			try {
				buffer.Replace (new Span (e.Offset, e.RemovalLength), e.InsertedText.Text);
			} finally {
				applyingEditorChange = false;
			}
			ScheduleAnalysis ();
		}

		void NotifyLineCountChanged (DocumentChangeEventArgs e)
		{
			if (replacingText || fileName.IsNullOrEmpty)
				return;
			var lines = CountLines (e.InsertedText.Text) - CountLines (e.RemovedText.Text);
			if (lines == 0)
				return;
			var service = Runtime.ServiceProvider?.PeekService<TextEditorService> ();
			if (service == null)
				return;
			var location = view.Document.GetLocation (Math.Min (e.Offset, view.Document.TextLength));
			service.NotifyLineCountChanged (new EditorTextFile (view.Document, fileName), location.Line, lines, location.Column);
		}

		static int CountLines (string text) => text.Count (c => c == '\n');

		void OnBufferChanged (object sender, TextContentChangedEventArgs e)
		{
			if (applyingEditorChange)
				return;
			applyingBufferChange = true;
			try {
				view.Document.BeginUpdate ();
				foreach (var change in e.Changes.OrderByDescending (c => c.OldPosition))
					view.Document.Replace (change.OldPosition, change.OldLength, change.NewText);
			} finally {
				view.Document.EndUpdate ();
				applyingBufferChange = false;
			}
			ScheduleAnalysis ();
		}

		void ScheduleAnalysis ()
		{
			if (disposed)
				return;
			analysisTimer.Stop ();
			analysisTimer.Start ();
		}

		async Task AnalyzeAsync ()
		{
			if (analysis != null) {
				await analysis.CancelAsync ();
				analysis.Dispose ();
			}
			analysis = new CancellationTokenSource ();
			var token = analysis.Token;
			UpdateFoldings ();
			var document = RoslynDocument;
			if (document == null)
				return;
			try {
				var spans = await RoslynServices.ClassifyAsync (document, token);
				if (token.IsCancellationRequested)
					return;
				colorizer.SetSpans (spans);
				view.TextArea.TextView.Redraw ();
				var found = await RoslynServices.DiagnoseAsync (document, token);
				if (token.IsCancellationRequested)
					return;
				diagnostics.SetDiagnostics (found);
				await UpdateSymbolPathAsync (token);
				Analyzed?.Invoke (this, EventArgs.Empty);
			} catch (OperationCanceledException) {
			} catch (Exception ex) {
				LoggingService.LogError ("Editor analysis failed for " + fileName, ex);
			}
		}

		void UpdateFoldings ()
		{
			if (RoslynServices.IsCSharp (fileName))
				foldings.UpdateFoldings (BraceFolding.Create (view.Document), -1);
			else if (view.SyntaxHighlighting?.Name == "XML")
				new XmlFoldingStrategy ().UpdateFoldings (foldings, view.Document);
		}

		void OnCaretMoved ()
		{
			UpdateStatus ();
			if (RoslynServices.IsCSharp (fileName))
				UpdateSymbolPathAsync (CancellationToken.None).Ignore ();
		}

		async Task UpdateSymbolPathAsync (CancellationToken token)
		{
			var document = RoslynDocument;
			if (document == null)
				return;
			var path = await RoslynServices.SymbolPathAsync (document, view.CaretOffset, token);
			if (token.IsCancellationRequested || path.SequenceEqual (SymbolPath))
				return;
			SymbolPath = path;
			SymbolPathChanged?.Invoke (this, EventArgs.Empty);
		}

		void UpdateStatus ()
		{
			var status = ModernWorkbench.Instance?.StatusBarView;
			if (status == null || !view.TextArea.IsKeyboardFocusWithin && !IsActiveEditor ())
				return;
			var caret = view.TextArea.Caret;
			status.SetEditorInfo (
				GettextCatalog.GetString ("Ln {0}, Col {1}", caret.Line, caret.Column),
				view.Options.ConvertTabsToSpaces ? GettextCatalog.GetString ("Spaces: {0}", view.Options.IndentationSize) : GettextCatalog.GetString ("Tabs"),
				"UTF-8",
				LanguageName ());
		}

		bool IsActiveEditor () => IdeApp.Workbench.ActiveDocument?.GetContent<CodeEditor> () == this;

		public void RefreshStatus () => UpdateStatus ();

		string LanguageName ()
		{
			if (RoslynServices.IsCSharp (fileName))
				return "C#";
			return view.SyntaxHighlighting?.Name ?? GettextCatalog.GetString ("Plain Text");
		}

		void OnPointerHover (object sender, PointerEventArgs e)
		{
			var position = view.GetPositionFromPoint (e.GetPosition (view));
			if (position == null)
				return;
			var offset = view.Document.GetOffset (position.Value.Location);
			var diagnostic = diagnostics.At (offset);
			if (diagnostic == null)
				return;
			ToolTip.SetTip (view, $"{diagnostic.Value.Id}: {diagnostic.Value.Message}");
			ToolTip.SetIsOpen (view, true);
		}

		void OnWorkspaceLoaded (object sender, EventArgs e) => Dispatcher.UIThread.Post (ScheduleAnalysis);

		void OnThemeChanged (object sender, EventArgs e)
		{
			ApplyTheme ();
			view.TextArea.TextView.Redraw ();
		}

		void ApplyTheme ()
		{
			view.Background = ModernTheme.Brush ("Surface.Editor");
			view.Foreground = ModernTheme.Brush ("Syntax.Plain");
			view.LineNumbersForeground = ModernTheme.Brush ("Text.Tertiary");
			view.TextArea.TextView.CurrentLineBackground = ModernTheme.Brush ("Surface.CurrentLine");
			view.TextArea.TextView.CurrentLineBorder = new Pen (Brushes.Transparent, 0);
			view.TextArea.SelectionBrush = new SolidColorBrush (ModernTheme.Color ("Accent.Selection"));
			view.TextArea.SelectionForeground = null;
			view.TextArea.SelectionBorder = null;
			view.TextArea.Caret.CaretBrush = ModernTheme.Brush ("Accent.Base");
			if (view.SyntaxHighlighting != null)
				Recolor (view.SyntaxHighlighting);
		}

		static IHighlightingDefinition HighlightingFor (FilePath file)
		{
			var extension = file.Extension.ToLowerInvariant ();
			var name = extension switch {
				".csproj" or ".fsproj" or ".props" or ".targets" or ".xml" or ".axaml" or ".xaml" or ".config" or ".resx" or ".nuspec" or ".slnx" or ".manifest" => "XML",
				".json" => "Json",
				".js" => "JavaScript",
				".css" => "CSS",
				".html" or ".htm" or ".cshtml" or ".razor" => "HTML",
				".md" => "MarkDown",
				_ => null,
			};
			var definition = name == null ? null : HighlightingManager.Instance.GetDefinition (name);
			if (definition != null)
				Recolor (definition);
			return definition;
		}

		static void Recolor (IHighlightingDefinition definition)
		{
			foreach (var color in definition.NamedHighlightingColors) {
				var token = TokenForColorName (color.Name);
				if (token != null)
					color.Foreground = new SimpleHighlightingBrush (ModernTheme.Color (token));
				color.Background = null;
				color.FontWeight = null;
			}
		}

		static string TokenForColorName (string name)
		{
			var lower = name.ToLowerInvariant ();
			if (lower.Contains ("comment"))
				return "Syntax.Comment";
			if (lower.Contains ("string") || lower.Contains ("attributevalue") || lower.Contains ("char"))
				return "Syntax.String";
			if (lower.Contains ("attributename") || lower.Contains ("property"))
				return "Syntax.Method";
			if (lower.Contains ("tag") || lower.Contains ("keyword") || lower.Contains ("heading"))
				return "Syntax.Keyword";
			if (lower.Contains ("number") || lower.Contains ("digit"))
				return "Syntax.Number";
			if (lower.Contains ("entity") || lower.Contains ("cdata") || lower.Contains ("doctype"))
				return "Syntax.Type";
			return "Syntax.Punctuation";
		}

		public void MoveCaret (int line, int column, int offset)
		{
			if (offset >= 0) {
				var location = view.Document.GetLocation (Math.Clamp (offset, 0, view.Document.TextLength));
				(line, column) = (location.Line, location.Column);
			}
			Dispatcher.UIThread.Post (() => GoTo (line, column), DispatcherPriority.Loaded);
		}

		public void GoTo (int line, int column)
		{
			line = Math.Clamp (line, 1, view.Document.LineCount);
			var documentLine = view.Document.GetLineByNumber (line);
			view.CaretOffset = documentLine.Offset + Math.Clamp (column - 1, 0, documentLine.Length);
			view.ScrollTo (line, column);
			view.TextArea.Focus ();
		}

		protected override void OnAttachedToVisualTree (VisualTreeAttachmentEventArgs e)
		{
			base.OnAttachedToVisualTree (e);
			Dispatcher.UIThread.Post (() => view.TextArea.Focus (), DispatcherPriority.Input);
		}

		[CommandHandler (EditCommands.Undo)]
		void Undo () => view.Undo ();

		[CommandUpdateHandler (EditCommands.Undo)]
		void UpdateUndo (CommandInfo info) => info.Enabled = view.CanUndo;

		[CommandHandler (EditCommands.Redo)]
		void Redo () => view.Redo ();

		[CommandUpdateHandler (EditCommands.Redo)]
		void UpdateRedo (CommandInfo info) => info.Enabled = view.CanRedo;

		[CommandHandler (EditCommands.Cut)]
		void Cut () => view.Cut ();

		[CommandHandler (EditCommands.Copy)]
		void Copy () => view.Copy ();

		[CommandHandler (EditCommands.Paste)]
		void Paste () => view.Paste ();

		[CommandHandler (EditCommands.SelectAll)]
		void SelectAll () => view.SelectAll ();

		[CommandHandler (EditCommands.Delete)]
		void Delete ()
		{
			if (view.SelectionLength > 0)
				view.SelectedText = "";
			else if (view.CaretOffset < view.Document.TextLength)
				view.Document.Remove (view.CaretOffset, 1);
		}

		[CommandHandler (TextEditorCommands.ShowCompletionWindow)]
		void ShowCompletion () => completion.Show ();

		public void Dispose ()
		{
			if (disposed)
				return;
			disposed = true;
			analysisTimer.Stop ();
			analysis?.Cancel ();
			analysis?.Dispose ();
			completion.Dispose ();
			foreach (var extension in extensions)
				extension.Dispose ();
			extensions = Array.Empty<CodeEditorExtension> ();
			ModernTheme.Changed -= OnThemeChanged;
			MonoDevelopWorkspace.LoadingFinished -= OnWorkspaceLoaded;
			if (buffer != null)
				buffer.Changed -= OnBufferChanged;
			openDocument?.Dispose ();
			openDocument = null;
			FoldingManager.Uninstall (foldings);
		}
	}
}
