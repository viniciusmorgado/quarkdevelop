//
// ModernTextEditorView.cs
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
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Editing;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Operations;
using Quark.Modern.Shell;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.Editor.Highlighting;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Content;
using MonoDevelop.Ide.Gui.Documents;
using MonoDevelop.Projects;
using MonoDevelop.Projects.Text;
using Quark.Modern.Styling;
using MdSelection = MonoDevelop.Ide.Editor.Selection;
using MdSelectionMode = MonoDevelop.Ide.Editor.SelectionMode;

namespace Quark.Modern.Editor
{
	sealed partial class ModernTextEditorView : ITextEditorImpl, IClipboardHandler, IUndoHandler, IZoomable, ITextFile
	{
		const double MinimumZoom = 0.5;
		const double MaximumZoom = 4.0;
		const double ZoomStep = 1.1;

		readonly AvaloniaEdit.TextEditor surface;
		readonly Grid root;
		readonly StackPanel overlays;
		readonly BufferMirror mirror;
		readonly BufferTextDocument document;
		readonly bool ownsDocument;
		readonly HighlightingColorizer colorizer;
		readonly ModernCaret caret;
		SyntaxHighlighting defaultSyntax;
		readonly List<Action> whenLoaded = new List<Action> ();
		readonly List<Action> whenRealized = new List<Action> ();
		ModernTextView textView;
		ModernEditorOperations actions;
		ITextEditorOptions options;
		ITextView assignedTextView;
		string contentName;
		bool isDirty;
		bool loaded;
		int savedVersion;
		double zoomLevel = 1.0;
		double baseFontSize;
		bool disposed;

		public ModernTextEditorView (BufferTextDocument document, bool ownsDocument, TextEditorType editorType = TextEditorType.Default)
		{
			this.document = document;
			this.ownsDocument = ownsDocument;
			surface = new AvaloniaEdit.TextEditor {
				ShowLineNumbers = true,
				WordWrap = false,
				HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
				Padding = new Thickness (8, 0, 0, 0),
			};
			surface.Options.EnableHyperlinks = false;
			surface.Options.EnableEmailHyperlinks = false;
			surface.Options.CutCopyWholeLine = true;
			surface.Bind (AvaloniaEdit.TextEditor.FontFamilyProperty, surface.GetResourceObservable ("Font.Code"));
			surface.Bind (AvaloniaEdit.TextEditor.FontSizeProperty, surface.GetResourceObservable ("FontSize.Code"));
			overlays = new StackPanel {
				HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
				VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
				Margin = new Thickness (0, 0, 24, 0),
			};
			root = new Grid ();
			root.Children.Add (surface);
			root.Children.Add (overlays);
			root.AttachedToVisualTree += OnAttachedToVisualTree;
			mirror = new BufferMirror (surface.Document);
			mirror.Attach (document.TextBuffer);
			savedVersion = document.TextBuffer.CurrentSnapshot.Version.ReiteratedVersionNumber;
			document.TextBuffer.Changed += OnBufferChanged;
			document.TextBufferChanged += OnDocumentBufferReplaced;
			colorizer = new HighlightingColorizer (this);
			surface.TextArea.TextView.LineTransformers.Add (colorizer);
			document.MimeTypeChanged += UpdateDefaultSyntax;
			document.FileNameChanged += UpdateDefaultSyntax;
			UpdateDefaultSyntax (null, EventArgs.Empty);
			caret = new ModernCaret (this);
			surface.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
			surface.TextArea.SelectionChanged += OnSelectionChanged;
			surface.TextArea.TextView.ScrollOffsetChanged += OnScrollOffsetChanged;
			surface.TextArea.TextView.VisualLinesChanged += OnVisualLinesChanged;
			surface.TextArea.LostFocus += OnLostFocus;
			surface.TextArea.PointerMoved += OnPointerMoved;
			InitializeKeys ();
			InitializeFoldings ();
			InitializeMarkers ();
			InitializeBookmarks ();
			InitializeCompletion ();
			InitializeEditModes ();
			InitializeChrome (editorType);
			InitializeSearch ();
			InitializeHostExtensions (editorType);
			ModernTheme.Changed += OnThemeChanged;
			ApplyTheme ();
		}

		internal AvaloniaEdit.TextEditor Surface => surface;

		internal ITextBuffer TextBuffer => document.TextBuffer;

		internal BufferTextDocument TextDocument => document;

		internal static ITextUndoHistoryRegistry UndoHistoryRegistry => Microsoft.VisualStudio.Platform.PlatformCatalog.Instance?.TextUndoHistoryRegistry;

		public DocumentController DocumentController { get; set; }

		public Project Project { get; set; }

		public ProjectReloadCapability ProjectReloadCapability => ProjectReloadCapability.Full;

		public ITextView TextView {
			get => assignedTextView;
			set {
				assignedTextView = value;
				actions = textView != null ? new ModernEditorOperations (this, textView) : null;
			}
		}

		internal ModernTextView CreateTextView (ITextViewModel model, ITextViewRoleSet roles, IEditorOptions parentOptions, ModernTextEditorInitializationService factory)
		{
			textView = new ModernTextView (surface, mirror, model, roles, parentOptions, factory);
			ApplyOptionsToTextView ();
			return textView;
		}

		public IEnumerable<object> GetContents (Type type)
		{
			if (type.IsInstanceOfType (this))
				yield return this;
		}

		public event EventHandler ContentNameChanged;
		public event EventHandler DirtyChanged;
		public event EventHandler SelectionChanged;
		public event EventHandler CaretPositionChanged;
		public event EventHandler<Xwt.MouseMovedEventArgs> MouseMoved;
		public event EventHandler VAdjustmentChanged;
		public event EventHandler HAdjustmentChanged;
		public event EventHandler BeginAtomicUndoOperation;
		public event EventHandler EndAtomicUndoOperation;
		public event EventHandler ZoomLevelChanged;
		public event EventHandler<LineEventArgs> LineShowing;
		public event EventHandler FocusLost;

		public string ContentName {
			get => contentName;
			set {
				if (contentName == value)
					return;
				contentName = value;
				document.FileName = value;
				ContentNameChanged?.Invoke (this, EventArgs.Empty);
			}
		}

		public string ContextMenuPath { get; set; }

		public bool IsDirty {
			get => isDirty;
			set {
				if (isDirty == value)
					return;
				isDirty = value;
				DirtyChanged?.Invoke (this, EventArgs.Empty);
			}
		}

		public IReadonlyTextDocument Document => document;

		public IMonoDevelopEditorOperations Actions => actions;

		public ITextMarkerFactory TextMarkerFactory => markerFactory;

		public ITextEditorOptions Options {
			get => options;
			set {
				if (options is DefaultSourceEditorOptions old)
					old.Changed -= OnOptionsChanged;
				options = value;
				if (options is DefaultSourceEditorOptions current)
					current.Changed += OnOptionsChanged;
				ApplyOptions ();
			}
		}

		public SemanticHighlighting SemanticHighlighting {
			get => colorizer.Semantic;
			set => colorizer.Semantic = value;
		}

		public ISyntaxHighlighting SyntaxHighlighting {
			get => colorizer.Syntax;
			set {
				ReleaseDefaultSyntax ();
				colorizer.Syntax = value;
			}
		}

		void UpdateDefaultSyntax (object sender, EventArgs e)
		{
			if (colorizer.Syntax != null && colorizer.Syntax != defaultSyntax)
				return;
			ReleaseDefaultSyntax ();
			var definition = SyntaxHighlightingService.GetSyntaxHighlightingDefinition (document.FileName, document.MimeType);
			if (definition == null)
				return;
			defaultSyntax = new SyntaxHighlighting (definition, document);
			colorizer.Syntax = defaultSyntax;
		}

		void ReleaseDefaultSyntax ()
		{
			if (defaultSyntax == null)
				return;
			if (colorizer.Syntax == defaultSyntax)
				colorizer.Syntax = null;
			defaultSyntax.Dispose ();
			defaultSyntax = null;
		}

		public IndentationTracker IndentationTracker { get; set; }

		public TextEditorExtension EditorExtension { get; set; }

		public bool SuppressTooltips { get; set; }

		public bool LockFixIndentation { get; set; }

		public double LineHeight => surface.TextArea.TextView.DefaultLineHeight > 0 ? surface.TextArea.TextView.DefaultLineHeight : 16;

		public double GetLineHeight (int line) => LineHeight;

		public bool HasFocus => surface.TextArea.IsKeyboardFocusWithin;

		public IReadOnlyList<MonoDevelop.Ide.Editor.Caret> Carets => new MonoDevelop.Ide.Editor.Caret[] { caret };

		public void GrabFocus () => surface.TextArea.Focus ();

		public object CreateNativeControl () => root;

		public void RunWhenLoaded (Action action)
		{
			if (loaded)
				action ();
			else
				whenLoaded.Add (action);
		}

		public void RunWhenRealized (Action action)
		{
			if (root.IsAttachedToVisualTree ())
				action ();
			else
				whenRealized.Add (action);
		}

		public void InformLoadComplete ()
		{
			loaded = true;
			var pending = whenLoaded.ToArray ();
			whenLoaded.Clear ();
			foreach (var action in pending)
				action ();
		}

		void OnAttachedToVisualTree (object sender, VisualTreeAttachmentEventArgs e)
		{
			var pending = whenRealized.ToArray ();
			whenRealized.Clear ();
			foreach (var action in pending)
				action ();
		}

		public async Task Load (string fileName, Encoding loadEncoding, bool reload = false)
		{
			if (reload || document.Length == 0 && File.Exists (fileName)) {
				var content = loadEncoding == null
					? await TextFileUtility.ReadAllTextAsync (fileName)
					: await TextFileUtility.ReadAllTextAsync (fileName, loadEncoding);
				loadEncoding = content.Encoding;
				var result = content.Text;
				if (result != document.Text) {
					using var edit = TextBuffer.CreateEdit ();
					edit.Replace (0, TextBuffer.CurrentSnapshot.Length, result);
					edit.Apply ();
				}
			}
			if (loadEncoding != null)
				document.Encoding = loadEncoding;
			ContentName = fileName;
			document.MimeType = IdeServices.DesktopService.GetMimeTypeForUri (fileName);
			surface.TextArea.Caret.Offset = 0;
			SetNotDirtyState ();
			IsDirty = false;
		}

		public async Task Save (FileSaveInformation fileSaveInformation)
		{
			var fileName = (string)fileSaveInformation.FileName;
			if (fileSaveInformation.Encoding != null)
				document.Encoding = fileSaveInformation.Encoding;
			if (ContentName != fileName)
				FileService.RequestFileEdit ((FilePath)fileName);
			try {
				TextFileUtility.WriteText (fileName, document);
			} catch (InvalidEncodingException) {
				var result = MessageService.AskQuestion (GettextCatalog.GetString ("Can't save file with current codepage."),
					GettextCatalog.GetString ("Some unicode characters in this file could not be saved with the current encoding.\nDo you want to resave this file as Unicode ?\nYou can choose another encoding in the 'save as' dialog."),
					1, AlertButton.Cancel, new AlertButton (GettextCatalog.GetString ("Save as Unicode")));
				if (result == AlertButton.Cancel)
					return;
				document.Encoding = Encoding.UTF8;
				TextFileUtility.WriteText (fileName, document);
			} catch (UnauthorizedAccessException e) {
				LoggingService.LogError ("Error while saving file", e);
				MessageService.ShowError (GettextCatalog.GetString ("Can't save file - access denied"), e.Message);
				return;
			} catch (IOException e) {
				LoggingService.LogError ("Error while saving file", e);
				MessageService.ShowError (e.Message);
				return;
			}
			await Runtime.RunInMainThread (() => {
				ContentName = fileName;
				document.MimeType = IdeServices.DesktopService.GetMimeTypeForUri (fileName);
				SetNotDirtyState ();
				IsDirty = false;
			});
		}

		public void DiscardChanges ()
		{
		}

		public void SetNotDirtyState () => savedVersion = TextBuffer.CurrentSnapshot.Version.ReiteratedVersionNumber;

		void OnBufferChanged (object sender, TextContentChangedEventArgs e)
			=> IsDirty = e.After.Version.ReiteratedVersionNumber != savedVersion;

		void OnDocumentBufferReplaced (object sender, EventArgs e)
		{
			mirror.Attach (document.TextBuffer);
			SetNotDirtyState ();
		}


		public int CaretOffset {
			get => surface.TextArea.Caret.Offset;
			set => surface.TextArea.Caret.Offset = Math.Clamp (value, 0, surface.Document.TextLength);
		}

		public bool IsSomethingSelected => !surface.TextArea.Selection.IsEmpty;

		public MdSelectionMode SelectionMode => surface.TextArea.Selection is RectangleSelection ? MdSelectionMode.Block : MdSelectionMode.Normal;

		public IEnumerable<MdSelection> Selections {
			get {
				if (!IsSomethingSelected)
					yield break;
				yield return new MdSelection (document.OffsetToLocation (SelectionAnchorOffset), document.OffsetToLocation (SelectionLeadOffset), SelectionMode);
			}
		}

		public ISegment SelectionRange {
			get {
				if (!IsSomethingSelected)
					return TextSegment.Invalid;
				var segment = surface.TextArea.Selection.SurroundingSegment;
				return new TextSegment (segment.Offset, segment.Length);
			}
			set {
				if (value == null || value.Length == 0 && value.Offset < 0)
					ClearSelection ();
				else
					SetSelection (value.Offset, value.EndOffset);
			}
		}

		public int SelectionAnchorOffset {
			get => IsSomethingSelected ? surface.Document.GetOffset (surface.TextArea.Selection.StartPosition.Location) : -1;
			set => SetSelection (value, IsSomethingSelected ? SelectionLeadOffset : CaretOffset);
		}

		public int SelectionLeadOffset {
			get => IsSomethingSelected ? surface.Document.GetOffset (surface.TextArea.Selection.EndPosition.Location) : -1;
			set => SetSelection (IsSomethingSelected ? SelectionAnchorOffset : CaretOffset, value);
		}

		public DocumentRegion SelectionRegion {
			get {
				if (!IsSomethingSelected)
					return DocumentRegion.Empty;
				var segment = surface.TextArea.Selection.SurroundingSegment;
				return new DocumentRegion (document.OffsetToLocation (segment.Offset), document.OffsetToLocation (segment.EndOffset));
			}
			set => SetSelection (document.LocationToOffset (value.Begin), document.LocationToOffset (value.End));
		}

		public void SetSelection (int anchorOffset, int leadOffset)
		{
			var length = surface.Document.TextLength;
			anchorOffset = Math.Clamp (anchorOffset, 0, length);
			leadOffset = Math.Clamp (leadOffset, 0, length);
			surface.TextArea.Selection = AvaloniaEdit.Editing.Selection.Create (surface.TextArea, anchorOffset, leadOffset);
			surface.TextArea.Caret.Offset = leadOffset;
		}

		public void ClearSelection () => surface.TextArea.ClearSelection ();

		public void CenterToCaret () => CenterTo (CaretOffset);

		public void CenterTo (int offset)
		{
			var location = surface.Document.GetLocation (Math.Clamp (offset, 0, surface.Document.TextLength));
			var top = surface.TextArea.TextView.GetVisualTopByDocumentLine (location.Line);
			surface.ScrollToVerticalOffset (Math.Max (0, top - (surface.TextArea.TextView.Bounds.Height - LineHeight) / 2));
		}

		public void ScrollTo (int offset)
		{
			var location = surface.Document.GetLocation (Math.Clamp (offset, 0, surface.Document.TextLength));
			surface.ScrollTo (location.Line, location.Column);
		}

		public void StartCaretPulseAnimation () => surface.TextArea.Caret.BringCaretToView ();

		public int EnsureCaretIsNotVirtual () => 0;

		public void FixVirtualIndentation ()
		{
		}

		public string GetVirtualIndentationString (int lineNumber) => IndentationTracker?.GetIndentationString (lineNumber) ?? "";

		public string FormatString (int offset, string code)
		{
			if (string.IsNullOrEmpty (code))
				return "";
			var location = document.OffsetToLocation (offset);
			var column = location.Column;
			var tabSize = Math.Max (1, options?.TabSize ?? 4);
			var convertTabs = options?.TabsToSpaces ?? true;
			var eol = options?.DefaultEolMarker ?? "\n";
			var result = new StringBuilder (code.Length);
			for (var i = 0; i < code.Length; i++) {
				var c = code[i];
				switch (c) {
				case '\u00A0':
					result.Append (' ');
					column++;
					break;
				case '\t' when convertTabs:
					var width = ((column - 1) / tabSize + 1) * tabSize + 1 - column;
					result.Append (' ', width);
					column += width;
					break;
				case '\r':
					if (i + 1 < code.Length && code[i + 1] == '\n')
						i++;
					result.Append (eol);
					column = 1;
					break;
				case '\n':
					result.Append (eol);
					column = 1;
					break;
				default:
					result.Append (c);
					column++;
					break;
				}
			}
			return result.ToString ();
		}

		public DocumentLocation PointToLocation (double xp, double yp, bool endAtEol = false)
		{
			var view = surface.TextArea.TextView;
			var visual = new Point (xp + view.HorizontalOffset, yp + view.VerticalOffset);
			var position = endAtEol ? view.GetPosition (visual) : view.GetPositionFloor (visual);
			return position == null ? DocumentLocation.Empty : new DocumentLocation (position.Value.Line, position.Value.Column);
		}

		public Xwt.Point LocationToPoint (int line, int column)
		{
			var view = surface.TextArea.TextView;
			line = Math.Clamp (line, 1, surface.Document.LineCount);
			var visual = view.GetVisualPosition (new AvaloniaEdit.TextViewPosition (line, Math.Max (1, column)), AvaloniaEdit.Rendering.VisualYPosition.LineTop);
			return new Xwt.Point (visual.X - view.HorizontalOffset, visual.Y - view.VerticalOffset);
		}

		public Xwt.Point GetEditorWindowOrigin ()
		{
			var view = surface.TextArea.TextView;
			var origin = view.PointToScreen (new Point (0, 0));
			return new Xwt.Point (origin.X, origin.Y);
		}

		public Xwt.Rectangle GetEditorAllocation ()
		{
			var bounds = surface.TextArea.TextView.Bounds;
			return new Xwt.Rectangle (0, 0, bounds.Width, bounds.Height);
		}

		public IEnumerable<IDocumentLine> VisibleLines {
			get {
				var view = surface.TextArea.TextView;
				if (!view.VisualLinesValid)
					yield break;
				foreach (var line in view.VisualLines)
					yield return document.GetLine (line.FirstDocumentLine.LineNumber);
			}
		}

		public double ZoomLevel {
			get => zoomLevel;
			set {
				var clamped = Math.Clamp (value, MinimumZoom, MaximumZoom);
				if (Math.Abs (clamped - zoomLevel) < 0.001)
					return;
				zoomLevel = clamped;
				ApplyZoom ();
				ZoomLevelChanged?.Invoke (this, EventArgs.Empty);
			}
		}

		void ApplyZoom ()
		{
			if (baseFontSize <= 0)
				baseFontSize = surface.FontSize;
			surface.FontSize = baseFontSize * zoomLevel;
		}

		public Task<ScopeStack> GetScopeStackAsync (int offset, CancellationToken cancellationToken)
			=> SyntaxHighlighting?.GetScopeStackAsync (offset, cancellationToken) ?? Task.FromResult (ScopeStack.Empty);

		public void SetUsageTaskProviders (IEnumerable<UsageProviderEditorExtension> providers)
		{
		}

		public void SetQuickTaskProviders (IEnumerable<IQuickTaskProvider> providers)
		{
		}

		public void AddOverlay (MonoDevelop.Components.Control messageOverlayContent, Func<int> sizeFunc)
		{
			if (messageOverlayContent?.GetNativeWidget<Avalonia.Controls.Control> () is Avalonia.Controls.Control native && !overlays.Children.Contains (native))
				overlays.Children.Add (native);
		}

		public void RemoveOverlay (MonoDevelop.Components.Control messageOverlayContent)
		{
			if (messageOverlayContent?.GetNativeWidget<Avalonia.Controls.Control> () is Avalonia.Controls.Control native)
				overlays.Children.Remove (native);
		}

		void OnCaretPositionChanged (object sender, EventArgs e)
		{
			if (mirror.IsApplyingBufferChange)
				return;
			caret.RaisePositionChanged ();
			CaretPositionChanged?.Invoke (this, EventArgs.Empty);
		}

		void OnSelectionChanged (object sender, EventArgs e)
		{
			if (mirror.IsApplyingBufferChange)
				return;
			SelectionChanged?.Invoke (this, EventArgs.Empty);
		}

		void OnScrollOffsetChanged (object sender, EventArgs e)
		{
			VAdjustmentChanged?.Invoke (this, EventArgs.Empty);
			HAdjustmentChanged?.Invoke (this, EventArgs.Empty);
		}

		void OnVisualLinesChanged (object sender, EventArgs e)
		{
			var handler = LineShowing;
			if (handler == null || !surface.TextArea.TextView.VisualLinesValid)
				return;
			foreach (var line in surface.TextArea.TextView.VisualLines)
				handler (this, new LineEventArgs (document.GetLine (line.FirstDocumentLine.LineNumber)));
		}

		void OnLostFocus (object sender, Avalonia.Interactivity.RoutedEventArgs e) => FocusLost?.Invoke (this, EventArgs.Empty);

		void OnPointerMoved (object sender, Avalonia.Input.PointerEventArgs e)
		{
			var handler = MouseMoved;
			if (handler == null)
				return;
			var point = e.GetPosition (surface.TextArea.TextView);
			handler (this, new Xwt.MouseMovedEventArgs (DateTime.Now.Ticks / TimeSpan.TicksPerMillisecond, point.X, point.Y));
		}

		void OnOptionsChanged (object sender, EventArgs e) => ApplyOptions ();

		void ApplyOptions ()
		{
			if (options == null)
				return;
			surface.Options.IndentationSize = Math.Max (1, options.IndentationSize);
			surface.Options.ConvertTabsToSpaces = options.TabsToSpaces;
			surface.Options.HighlightCurrentLine = options.HighlightCaretLine;
			surface.Options.ShowSpaces = options.ShowWhitespaces != ShowWhitespaces.Never;
			surface.Options.ShowTabs = options.ShowWhitespaces != ShowWhitespaces.Never;
			surface.Options.ShowColumnRulers = options.ShowRuler;
			surface.Options.ColumnRulerPositions = new[] { Math.Max (1, options.RulerColumn) };
			surface.ShowLineNumbers = options.ShowLineNumberMargin;
			surface.WordWrap = options.WrapLines;
			colorizer.Enabled = options.EnableSyntaxHighlighting;
			ApplyOptionsToTextView ();
		}

		void ApplyOptionsToTextView ()
		{
			if (textView == null || options == null)
				return;
			var editorOptions = textView.Options;
			editorOptions.SetOptionValue (DefaultOptions.TabSizeOptionId, Math.Max (1, options.TabSize));
			editorOptions.SetOptionValue (DefaultOptions.IndentSizeOptionId, Math.Max (1, options.IndentationSize));
			editorOptions.SetOptionValue (DefaultOptions.ConvertTabsToSpacesOptionId, options.TabsToSpaces);
			if (!string.IsNullOrEmpty (options.DefaultEolMarker))
				editorOptions.SetOptionValue (DefaultOptions.NewLineCharacterOptionId, options.DefaultEolMarker);
		}

		void OnThemeChanged (object sender, EventArgs e)
		{
			ApplyTheme ();
			surface.TextArea.TextView.Redraw ();
		}

		void ApplyTheme ()
		{
			ModernEditorAppearance.Apply (surface);
			colorizer.ThemeChanged ();
		}

		public void Cut () => surface.Cut ();

		public void Copy () => surface.Copy ();

		public void Paste () => PasteAsync ().Ignore ();

		public void Delete ()
		{
			if (IsSomethingSelected)
				surface.SelectedText = "";
			else if (CaretOffset < surface.Document.TextLength)
				surface.Document.Remove (CaretOffset, 1);
		}

		public void SelectAll () => surface.SelectAll ();

		public bool EnableCut => IsSomethingSelected && !document.IsReadOnly;

		public bool EnableCopy => IsSomethingSelected;

		public bool EnablePaste => !document.IsReadOnly;

		public bool EnableDelete => !document.IsReadOnly;

		public bool EnableSelectAll => true;

		public void Undo ()
		{
			LeaveEditModesForUndo ();
			actions?.Undo ();
		}

		public void Redo ()
		{
			LeaveEditModesForUndo ();
			actions?.Redo ();
		}

		public bool EnableUndo => actions?.CanUndo ?? false;

		public bool EnableRedo => actions?.CanRedo ?? false;

		public IDisposable OpenUndoGroup ()
		{
			BeginAtomicUndoOperation?.Invoke (this, EventArgs.Empty);
			var group = document.OpenUndoGroup ();
			return new UndoGroupScope (this, group);
		}

		sealed class UndoGroupScope : IDisposable
		{
			ModernTextEditorView view;
			readonly IDisposable group;

			public UndoGroupScope (ModernTextEditorView view, IDisposable group)
			{
				this.view = view;
				this.group = group;
			}

			public void Dispose ()
			{
				if (view == null)
					return;
				group.Dispose ();
				view.EndAtomicUndoOperation?.Invoke (view, EventArgs.Empty);
				view = null;
			}
		}

		public bool EnableZoomIn => zoomLevel < MaximumZoom;

		public bool EnableZoomOut => zoomLevel > MinimumZoom;

		public bool EnableZoomReset => Math.Abs (zoomLevel - 1.0) > 0.001;

		public void ZoomIn () => ZoomLevel = zoomLevel * ZoomStep;

		public void ZoomOut () => ZoomLevel = zoomLevel / ZoomStep;

		public void ZoomReset () => ZoomLevel = 1.0;

		FilePath ITextFile.Name => ContentName;

		string ITextFile.Text => document.Text;

		int ITextFile.Length => document.Length;

		string ITextFile.GetText (int startPosition, int endPosition) => document.GetTextBetween (startPosition, endPosition);

		char ITextFile.GetCharAt (int position) => document.GetCharAt (position);

		int ITextFile.GetPositionFromLineColumn (int line, int column) => document.LocationToOffset (line, column);

		void ITextFile.GetLineColumnFromPosition (int position, out int line, out int column)
		{
			var location = document.OffsetToLocation (position);
			line = location.Line;
			column = location.Column;
		}

		[CommandHandler (EditCommands.Undo)]
		void OnUndo () => Undo ();

		[CommandUpdateHandler (EditCommands.Undo)]
		void OnUpdateUndo (CommandInfo info) => info.Enabled = EnableUndo;

		[CommandHandler (EditCommands.Redo)]
		void OnRedo () => Redo ();

		[CommandUpdateHandler (EditCommands.Redo)]
		void OnUpdateRedo (CommandInfo info) => info.Enabled = EnableRedo;

		[CommandHandler (EditCommands.Cut)]
		void OnCut () => Cut ();

		[CommandUpdateHandler (EditCommands.Cut)]
		void OnUpdateCut (CommandInfo info) => info.Enabled = EnableCut;

		[CommandHandler (EditCommands.Copy)]
		void OnCopy () => Copy ();

		[CommandUpdateHandler (EditCommands.Copy)]
		void OnUpdateCopy (CommandInfo info) => info.Enabled = EnableCopy;

		[CommandHandler (EditCommands.Paste)]
		void OnPaste () => Paste ();

		[CommandUpdateHandler (EditCommands.Paste)]
		void OnUpdatePaste (CommandInfo info) => info.Enabled = EnablePaste;

		[CommandHandler (EditCommands.Delete)]
		void OnDelete () => Delete ();

		[CommandHandler (EditCommands.SelectAll)]
		void OnSelectAll () => SelectAll ();

		[CommandHandler (ViewCommands.ZoomIn)]
		void OnZoomIn () => ZoomIn ();

		[CommandHandler (ViewCommands.ZoomOut)]
		void OnZoomOut () => ZoomOut ();

		[CommandHandler (ViewCommands.ZoomReset)]
		void OnZoomReset () => ZoomReset ();

		public void Dispose ()
		{
			if (disposed)
				return;
			disposed = true;
			ModernTheme.Changed -= OnThemeChanged;
			if (options is DefaultSourceEditorOptions current)
				current.Changed -= OnOptionsChanged;
			document.TextBuffer.Changed -= OnBufferChanged;
			document.TextBufferChanged -= OnDocumentBufferReplaced;
			document.MimeTypeChanged -= UpdateDefaultSyntax;
			document.FileNameChanged -= UpdateDefaultSyntax;
			ReleaseDefaultSyntax ();
			surface.TextArea.Caret.PositionChanged -= OnCaretPositionChanged;
			surface.TextArea.SelectionChanged -= OnSelectionChanged;
			surface.TextArea.TextView.ScrollOffsetChanged -= OnScrollOffsetChanged;
			surface.TextArea.TextView.VisualLinesChanged -= OnVisualLinesChanged;
			DisposeEditModes ();
			DisposeHostExtensions ();
			DisposeChrome ();
			DisposeSearch ();
			DisposeCompletion ();
			DisposeKeys ();
			DisposeFoldings ();
			DisposeMarkers ();
			colorizer.Dispose ();
			mirror.Dispose ();
			if (ownsDocument)
				document.Dispose ();
		}
	}
}
