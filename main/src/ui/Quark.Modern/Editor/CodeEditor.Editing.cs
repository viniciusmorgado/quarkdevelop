//
// CodeEditor.Editing.cs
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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using AvaloniaEdit.Document;
using AvaloniaEdit.Indentation;
using AvaloniaEdit.Indentation.CSharp;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Text;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.CodeFormatting;
using MonoDevelop.Ide.Commands;
using Quark.Modern.Shell;

namespace Quark.Modern.Editor
{
	sealed partial class CodeEditor
	{
		public const string ContextMenuPath = "/MonoDevelop/Ide/ContextMenu/ModernEditor";

		static readonly char[] LineSeparators = { ':', ',' };

		void InitializeEditing ()
		{
			view.TextArea.TextEntering += OnTextEntering;
			view.TextArea.TextEntered += (sender, args) => OnTextEnteredForPairs (args.Text);
			view.TextArea.AddHandler (KeyDownEvent, OnEditorKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			view.TextArea.ContextRequested += OnContextRequested;
		}

		void UpdateIndentationStrategy ()
		{
			view.TextArea.IndentationStrategy = RoslynServices.IsCSharp (fileName)
				? new CSharpIndentationStrategy (view.Options)
				: new DefaultIndentationStrategy ();
		}

		static char ClosingFor (char opening) => opening switch {
			'(' => ')',
			'[' => ']',
			'{' => '}',
			_ => '\0',
		};

		bool PairsBrackets => RoslynServices.IsCSharp (fileName) || view.SyntaxHighlighting?.Name is "Json" or "JavaScript" or "CSS";

		char CharAt (int offset) => offset >= 0 && offset < view.Document.TextLength ? view.Document.GetCharAt (offset) : '\0';

		void OnTextEntering (object sender, TextInputEventArgs e)
		{
			if (!PairsBrackets || string.IsNullOrEmpty (e.Text) || e.Text.Length != 1 || view.SelectionLength > 0)
				return;
			var typed = e.Text[0];
			if (typed is ')' or ']' or '}' && CharAt (view.CaretOffset) == typed && pendingClosers > 0) {
				pendingClosers--;
				view.CaretOffset++;
				e.Handled = true;
			}
		}

		int pendingClosers;

		void OnTextEnteredForPairs (string text)
		{
			if (!PairsBrackets || string.IsNullOrEmpty (text) || text.Length != 1)
				return;
			var closing = ClosingFor (text[0]);
			if (closing == '\0')
				return;
			var next = CharAt (view.CaretOffset);
			if (next != '\0' && !char.IsWhiteSpace (next) && next is not (')' or ']' or '}' or ';' or ','))
				return;
			var caret = view.CaretOffset;
			view.Document.Insert (caret, closing.ToString ());
			view.CaretOffset = caret;
			pendingClosers++;
		}

		void OnEditorKeyDown (object sender, KeyEventArgs e)
		{
			if (completion.IsOpen)
				return;
			if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && ExpandBlock ())
				e.Handled = true;
			else if (e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None && RemovePair ())
				e.Handled = true;
		}

		bool ExpandBlock ()
		{
			if (!PairsBrackets || view.SelectionLength > 0)
				return false;
			var caret = view.CaretOffset;
			if (CharAt (caret - 1) != '{' || CharAt (caret) != '}')
				return false;
			var line = view.Document.GetLineByOffset (caret);
			var indentation = TextUtilities.GetLeadingWhitespace (view.Document, line);
			var lineIndentation = view.Document.GetText (indentation);
			var unit = view.Options.IndentationString;
			using (view.Document.RunUpdate ()) {
				view.Document.Insert (caret, Environment.NewLine + lineIndentation + unit + Environment.NewLine + lineIndentation);
			}
			view.CaretOffset = caret + Environment.NewLine.Length + lineIndentation.Length + unit.Length;
			pendingClosers = 0;
			return true;
		}

		bool RemovePair ()
		{
			if (!PairsBrackets || view.SelectionLength > 0 || pendingClosers == 0)
				return false;
			var caret = view.CaretOffset;
			var opening = CharAt (caret - 1);
			var closing = ClosingFor (opening);
			if (closing == '\0' || CharAt (caret) != closing)
				return false;
			view.Document.Remove (caret - 1, 2);
			pendingClosers--;
			return true;
		}

		void OnContextRequested (object sender, ContextRequestedEventArgs e)
		{
			if (e.TryGetPosition (view.TextArea.TextView, out var point)) {
				var position = view.TextArea.TextView.GetPosition (point + view.TextArea.TextView.ScrollOffset);
				if (position != null) {
					var offset = view.Document.GetOffset (position.Value.Location);
					if (view.SelectionLength == 0 || offset < view.SelectionStart || offset > view.SelectionStart + view.SelectionLength)
						view.CaretOffset = offset;
				}
			}
			var entries = IdeApp.CommandService.CreateCommandEntrySet (ContextMenuPath);
			CommandMenus.ShowContextMenu (IdeApp.CommandService, view.TextArea, default, entries, this);
			e.Handled = true;
		}

		public string SearchSeed => SelectedWordOrText ();

		string SelectedWordOrText ()
		{
			if (view.SelectionLength > 0) {
				var selected = view.SelectedText;
				return selected.Contains ('\n') ? null : selected;
			}
			var caret = view.CaretOffset;
			var start = TextUtilities.GetNextCaretPosition (view.Document, Math.Min (caret + 1, view.Document.TextLength), LogicalDirection.Backward, CaretPositioningMode.WordStart);
			var end = TextUtilities.GetNextCaretPosition (view.Document, Math.Max (caret - 1, 0), LogicalDirection.Forward, CaretPositioningMode.WordBorder);
			if (start < 0 || end <= start || caret < start || caret > end)
				return null;
			var word = view.Document.GetText (start, end - start);
			return word.All (c => char.IsLetterOrDigit (c) || c == '_') ? word : null;
		}

		void OpenSearch (bool replace)
		{
			var panel = view.SearchPanel;
			if (panel == null)
				return;
			var initial = SelectedWordOrText ();
			if (!string.IsNullOrEmpty (initial))
				panel.SearchPattern = initial;
			panel.IsReplaceMode = replace;
			panel.Open ();
			panel.Reactivate ();
		}

		[CommandHandler (SearchCommands.Find)]
		internal void Find () => OpenSearch (false);

		[CommandHandler (SearchCommands.Replace)]
		internal void Replace () => OpenSearch (true);

		[CommandHandler (SearchCommands.FindNext)]
		internal void FindNext ()
		{
			if (string.IsNullOrEmpty (view.SearchPanel?.SearchPattern))
				OpenSearch (false);
			else
				OpenedSearchPanel ().FindNext ();
		}

		[CommandHandler (SearchCommands.FindPrevious)]
		internal void FindPrevious ()
		{
			if (string.IsNullOrEmpty (view.SearchPanel?.SearchPattern))
				OpenSearch (false);
			else
				OpenedSearchPanel ().FindPrevious ();
		}

		[CommandHandler (SearchCommands.FindNextSelection)]
		internal void FindNextSelection ()
		{
			var text = SelectedWordOrText ();
			if (string.IsNullOrEmpty (text) || view.SearchPanel == null)
				return;
			var start = view.SelectionStart;
			var panel = OpenedSearchPanel ();
			panel.SearchPattern = text;
			if (view.SelectionStart == start)
				panel.FindNext ();
		}

		AvaloniaEdit.Search.SearchPanel OpenedSearchPanel ()
		{
			var panel = view.SearchPanel;
			if (panel.IsClosed) {
				var (start, length, caret) = (view.SelectionStart, view.SelectionLength, view.CaretOffset);
				panel.Open ();
				view.Select (start, length);
				view.CaretOffset = caret;
			}
			return panel;
		}

		[CommandHandler (SearchCommands.UseSelectionForFind)]
		internal void UseSelectionForFind ()
		{
			var text = SelectedWordOrText ();
			if (!string.IsNullOrEmpty (text) && view.SearchPanel != null)
				view.SearchPanel.SearchPattern = text;
		}

		[CommandHandler (SearchCommands.GotoLineNumber)]
		internal void GotoLineNumber ()
		{
			var answer = MessageService.GetTextResponse (
				GettextCatalog.GetString ("Line number (1 – {0}):", view.Document.LineCount),
				GettextCatalog.GetString ("Go to Line"),
				view.TextArea.Caret.Line.ToString (System.Globalization.CultureInfo.InvariantCulture));
			if (string.IsNullOrWhiteSpace (answer))
				return;
			var parts = answer.Split (LineSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (parts.Length == 0 || !int.TryParse (parts[0], out var line))
				return;
			var column = parts.Length > 1 && int.TryParse (parts[1], out var c) ? c : 1;
			GoTo (line, column);
		}

		internal string LineCommentPrefix ()
		{
			var extension = fileName.Extension.ToLowerInvariant ();
			return extension switch {
				".cs" or ".csx" or ".js" or ".ts" or ".java" or ".c" or ".h" or ".cpp" or ".hpp" or ".rs" or ".go" or ".fs" or ".fsx" or ".kt" or ".swift" or ".jsonc" or ".slang" => "//",
				".sh" or ".bash" or ".yml" or ".yaml" or ".toml" or ".editorconfig" or ".gitignore" or ".gitattributes" or ".ps1" or ".rb" or ".pl" or ".r" or ".mk" => "#",
				".lua" or ".sql" => "--",
				_ => fileName.FileName is "Makefile" or "Dockerfile" ? "#" : null,
			};
		}

		[CommandUpdateHandler (EditCommands.ToggleCodeComment)]
		internal void UpdateToggleCodeComment (CommandInfo info) => info.Enabled = LineCommentPrefix () != null;

		[CommandHandler (EditCommands.ToggleCodeComment)]
		internal void ToggleCodeComment ()
		{
			var prefix = LineCommentPrefix ();
			if (prefix == null)
				return;
			var document = view.Document;
			var firstLine = document.GetLineByOffset (view.SelectionLength > 0 ? view.SelectionStart : view.CaretOffset);
			var lastOffset = view.SelectionLength > 0 ? view.SelectionStart + view.SelectionLength : view.CaretOffset;
			var lastLine = document.GetLineByOffset (lastOffset);
			if (view.SelectionLength > 0 && lastLine.Offset == lastOffset && lastLine.LineNumber > firstLine.LineNumber)
				lastLine = lastLine.PreviousLine;
			var lines = Enumerable.Range (firstLine.LineNumber, lastLine.LineNumber - firstLine.LineNumber + 1)
				.Select (document.GetLineByNumber)
				.Where (line => document.GetText (line).Trim ().Length > 0)
				.ToList ();
			if (lines.Count == 0)
				return;
			var commented = lines.All (line => document.GetText (line).TrimStart ().StartsWith (prefix, StringComparison.Ordinal));
			var column = lines.Min (line => TextUtilities.GetLeadingWhitespace (document, line).Length);
			using (document.RunUpdate ()) {
				foreach (var line in lines.AsEnumerable ().Reverse ()) {
					if (commented) {
						var start = TextUtilities.GetLeadingWhitespace (document, line).EndOffset;
						var length = prefix.Length + (CharAt (start + prefix.Length) == ' ' ? 1 : 0);
						document.Remove (start, length);
					} else {
						document.Insert (line.Offset + column, prefix + " ");
					}
				}
			}
		}

		[CommandUpdateHandler (CodeFormattingCommands.FormatBuffer)]
		internal void UpdateFormatBuffer (CommandInfo info) => info.Enabled = RoslynServices.IsCSharp (fileName);

		[CommandHandler (CodeFormattingCommands.FormatBuffer)]
		internal void FormatBuffer () => FormatAsync ().Ignore ();

		internal async Task FormatAsync ()
		{
			var document = await CurrentRoslynDocumentAsync ();
			if (document == null)
				return;
			var span = view.SelectionLength > 0 ? new TextSpan (view.SelectionStart, view.SelectionLength) : (TextSpan?)null;
			try {
				var formatted = span.HasValue
					? await Formatter.FormatAsync (document, span.Value, cancellationToken: CancellationToken.None)
					: await Formatter.FormatAsync (document, cancellationToken: CancellationToken.None);
				var changes = await formatted.GetTextChangesAsync (document);
				ApplyChanges (changes);
			} catch (Exception ex) {
				LoggingService.LogError ("Could not format " + fileName, ex);
			}
		}

		internal void ApplyChanges (System.Collections.Generic.IEnumerable<TextChange> changes)
		{
			var ordered = changes.OrderByDescending (c => c.Span.Start).ToList ();
			if (ordered.Count == 0)
				return;
			var caret = view.CaretOffset;
			using (view.Document.RunUpdate ()) {
				foreach (var change in ordered) {
					view.Document.Replace (change.Span.Start, change.Span.Length, change.NewText ?? "");
					if (change.Span.Start < caret)
						caret += (change.NewText?.Length ?? 0) - Math.Min (change.Span.Length, caret - change.Span.Start);
				}
			}
			view.CaretOffset = Math.Clamp (caret, 0, view.Document.TextLength);
		}

		internal async Task<Microsoft.CodeAnalysis.Document> CurrentRoslynDocumentAsync ()
		{
			var document = RoslynDocument;
			if (document == null)
				return null;
			var text = await document.GetTextAsync ();
			var current = view.Document.Text;
			if (text.Length == current.Length && text.ToString () == current)
				return document;
			return document.WithText (SourceText.From (current));
		}
	}
}
