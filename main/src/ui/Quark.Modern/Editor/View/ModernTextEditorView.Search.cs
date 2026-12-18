//
// ModernTextEditorView.Search.cs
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
using Avalonia.Controls;
using Avalonia.Input;
using AvaloniaEdit.Document;
using SearchPanel = AvaloniaEdit.Search.SearchPanel;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using Quark.Modern.Shell;

namespace Quark.Modern.Editor
{
	sealed partial class ModernTextEditorView
	{
		internal const string ModernContextMenuPath = "/MonoDevelop/Ide/ContextMenu/ModernEditor";

		static readonly char[] LineSeparators = { ':', ',' };

		public string SearchSeed => SelectedWordOrText ();

		internal SearchPanel SearchPanel => surface.SearchPanel;

		void InitializeSearch () => surface.TextArea.ContextRequested += OnContextRequested;

		void DisposeSearch () => surface.TextArea.ContextRequested -= OnContextRequested;

		void OnContextRequested (object sender, ContextRequestedEventArgs e)
		{
			var textView = surface.TextArea.TextView;
			if (e.TryGetPosition (textView, out var point)) {
				var position = textView.GetPosition (point + textView.ScrollOffset);
				if (position != null) {
					var offset = surface.Document.GetOffset (position.Value.Location);
					if (surface.SelectionLength == 0 || offset < surface.SelectionStart || offset > surface.SelectionStart + surface.SelectionLength)
						surface.CaretOffset = offset;
				}
			}
			var entries = string.IsNullOrEmpty (ContextMenuPath) ? null : IdeApp.CommandService.CreateCommandEntrySet (ContextMenuPath);
			if (entries == null || entries.Count == 0)
				entries = IdeApp.CommandService.CreateCommandEntrySet (ModernContextMenuPath);
			CommandMenus.ShowContextMenu (IdeApp.CommandService, surface.TextArea, default, entries, null);
			e.Handled = true;
		}

		string SelectedWordOrText ()
		{
			if (surface.SelectionLength > 0) {
				var selected = surface.SelectedText;
				return selected.Contains ('\n') ? null : selected;
			}
			var textDocument = surface.Document;
			var caret = surface.CaretOffset;
			var start = TextUtilities.GetNextCaretPosition (textDocument, Math.Min (caret + 1, textDocument.TextLength), LogicalDirection.Backward, CaretPositioningMode.WordStart);
			var end = TextUtilities.GetNextCaretPosition (textDocument, Math.Max (caret - 1, 0), LogicalDirection.Forward, CaretPositioningMode.WordBorder);
			if (start < 0 || end <= start || caret < start || caret > end)
				return null;
			var word = textDocument.GetText (start, end - start);
			return word.All (c => char.IsLetterOrDigit (c) || c == '_') ? word : null;
		}

		void OpenSearch (bool replace)
		{
			var panel = surface.SearchPanel;
			if (panel == null)
				return;
			var initial = SelectedWordOrText ();
			if (!string.IsNullOrEmpty (initial))
				panel.SearchPattern = initial;
			panel.IsReplaceMode = replace;
			panel.Open ();
			panel.Reactivate ();
		}

		SearchPanel OpenedSearchPanel ()
		{
			var panel = surface.SearchPanel;
			if (panel.IsClosed) {
				var (start, length, caretOffset) = (surface.SelectionStart, surface.SelectionLength, surface.CaretOffset);
				panel.Open ();
				surface.Select (start, length);
				surface.CaretOffset = caretOffset;
			}
			return panel;
		}

		[CommandHandler (SearchCommands.Find)]
		internal void Find () => OpenSearch (false);

		[CommandHandler (SearchCommands.Replace)]
		internal void Replace () => OpenSearch (true);

		[CommandHandler (SearchCommands.FindNext)]
		internal void FindNext ()
		{
			if (string.IsNullOrEmpty (surface.SearchPanel?.SearchPattern))
				OpenSearch (false);
			else
				OpenedSearchPanel ().FindNext ();
		}

		[CommandHandler (SearchCommands.FindPrevious)]
		internal void FindPrevious ()
		{
			if (string.IsNullOrEmpty (surface.SearchPanel?.SearchPattern))
				OpenSearch (false);
			else
				OpenedSearchPanel ().FindPrevious ();
		}

		[CommandHandler (SearchCommands.FindNextSelection)]
		internal void FindNextSelection ()
		{
			var text = SelectedWordOrText ();
			if (string.IsNullOrEmpty (text) || surface.SearchPanel == null)
				return;
			var start = surface.SelectionStart;
			var panel = OpenedSearchPanel ();
			panel.SearchPattern = text;
			if (surface.SelectionStart == start)
				panel.FindNext ();
		}

		[CommandHandler (SearchCommands.UseSelectionForFind)]
		internal void UseSelectionForFind ()
		{
			var text = SelectedWordOrText ();
			if (!string.IsNullOrEmpty (text) && surface.SearchPanel != null)
				surface.SearchPanel.SearchPattern = text;
		}

		[CommandHandler (SearchCommands.GotoLineNumber)]
		internal void GotoLineNumber ()
		{
			var answer = MessageService.GetTextResponse (
				GettextCatalog.GetString ("Line number (1 – {0}):", surface.Document.LineCount),
				GettextCatalog.GetString ("Go to Line"),
				surface.TextArea.Caret.Line.ToString (System.Globalization.CultureInfo.InvariantCulture));
			if (string.IsNullOrWhiteSpace (answer))
				return;
			var parts = answer.Split (LineSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (parts.Length == 0 || !int.TryParse (parts[0], out var line))
				return;
			var column = parts.Length > 1 && int.TryParse (parts[1], out var c) ? c : 1;
			GoTo (line, column);
		}
	}
}
