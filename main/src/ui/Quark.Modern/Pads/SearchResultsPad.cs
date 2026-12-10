//
// SearchResultsPad.cs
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
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Editor;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Pads
{
	abstract class SearchResultRow
	{
		public abstract string FileName { get; }
	}

	sealed class SearchFileRow : SearchResultRow
	{
		public SearchFileRow (string fileName) => FileName = fileName;

		public override string FileName { get; }

		public int Count { get; set; }

		public string Display { get; set; }
	}

	sealed class SearchMatchRow : SearchResultRow
	{
		public SearchMatchRow (SearchResult result, int line, int column, string before, string match, string after)
		{
			Result = result;
			Line = line;
			Column = column;
			Before = before;
			Match = match;
			After = after;
		}

		public SearchResult Result { get; }

		public override string FileName => Result.FileName;

		public int Line { get; }

		public int Column { get; }

		public string Before { get; }

		public string Match { get; }

		public string After { get; }
	}

	sealed class SearchResultsPad : PadContent, ISearchResultView
	{
		public const string PadId = "Quark.Modern.SearchResults";
		const int PreviewLength = 160;

		readonly DockPanel root = new DockPanel ();
		readonly TextBlock status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Classes = { "secondary" } };
		readonly Button stop = new Button { Classes = { "tool", "dock" }, Content = Icons.Create ("stop", 14), Focusable = false, IsEnabled = false };
		readonly Button clear = new Button { Classes = { "tool", "dock" }, Content = Icons.Create ("clean", 16), Focusable = false };
		readonly ListBox list = new ListBox ();
		readonly ObservableCollection<SearchResultRow> rows = new ObservableCollection<SearchResultRow> ();
		readonly Dictionary<string, SearchFileRow> files = new Dictionary<string, SearchFileRow> (StringComparer.Ordinal);
		readonly Dictionary<string, FileLines> texts = new Dictionary<string, FileLines> (StringComparer.Ordinal);
		readonly List<SearchResult> pending = new List<SearchResult> ();
		PathMode pathMode = PathMode.Relative;
		bool flushScheduled;
		int matchCount;

		public SearchResultsPad ()
		{
			ToolTip.SetTip (stop, GettextCatalog.GetString ("Stop"));
			ToolTip.SetTip (clear, GettextCatalog.GetString ("Clear"));
			stop.Click += (sender, args) => CancellationTokenSource?.Cancel ();
			clear.Click += (sender, args) => Clear ();
			var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { stop, clear } };
			var toolbar = new DockPanel { Margin = new Thickness (6, 4) };
			DockPanel.SetDock (buttons, Dock.Left);
			status.Margin = new Thickness (8, 0);
			toolbar.Children.Add (buttons);
			toolbar.Children.Add (status);
			DockPanel.SetDock (toolbar, Dock.Top);

			list.Classes.Add ("table");
			list.ItemsSource = rows;
			list.ItemTemplate = new FuncDataTemplate<SearchResultRow> ((row, scope) => CreateRow (row), true);
			list.SelectionMode = SelectionMode.Single;
			list.DoubleTapped += (sender, args) => JumpToSelected ();
			list.KeyDown += (sender, args) => {
				if (args.Key == Key.Enter) {
					JumpToSelected ();
					args.Handled = true;
				}
			};
			ScrollViewer.SetHorizontalScrollBarVisibility (list, ScrollBarVisibility.Disabled);
			root.Children.Add (toolbar);
			root.Children.Add (list);
		}

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public CancellationTokenSource CancellationTokenSource { get; set; }

		public IReadOnlyList<SearchResultRow> Rows => rows;

		public string StatusText => status.Text;

		public bool IsSearching { get; private set; }

		public PathMode PathMode {
			set {
				pathMode = value;
				foreach (var file in files.Values)
					file.Display = DisplayPath (file.FileName);
			}
		}

		public void BeginProgress (string title)
		{
			Clear ();
			IsSearching = true;
			stop.IsEnabled = true;
			status.Text = GettextCatalog.GetString ("Searching…");
		}

		public void ReportResult (SearchResult result)
		{
			if (result == null)
				return;
			pending.Add (result);
			ScheduleFlush ();
		}

		public void ReportResults (IEnumerable<SearchResult> results)
		{
			pending.AddRange (results.Where (r => r != null));
			ScheduleFlush ();
		}

		public void ReportStatus (string statusText)
		{
			status.Text = (statusText ?? "").Replace (Environment.NewLine, " ");
		}

		public void WriteText (string text)
		{
		}

		public void EndProgress ()
		{
			Flush ();
			IsSearching = false;
			stop.IsEnabled = false;
			CancellationTokenSource = null;
		}

		public void Clear ()
		{
			pending.Clear ();
			rows.Clear ();
			files.Clear ();
			texts.Clear ();
			matchCount = 0;
			status.Text = "";
		}

		void ScheduleFlush ()
		{
			if (flushScheduled)
				return;
			flushScheduled = true;
			Dispatcher.UIThread.Post (Flush, DispatcherPriority.Background);
		}

		void Flush ()
		{
			flushScheduled = false;
			if (pending.Count == 0)
				return;
			var batch = pending.ToList ();
			pending.Clear ();
			foreach (var group in batch.GroupBy (r => r.FileName ?? "")) {
				var matches = group.OrderBy (r => r.Offset).Select (CreateMatch).Where (m => m != null).ToList ();
				if (matches.Count == 0)
					continue;
				if (!files.TryGetValue (group.Key, out var fileRow)) {
					fileRow = new SearchFileRow (group.Key) { Display = DisplayPath (group.Key) };
					files[group.Key] = fileRow;
					rows.Add (fileRow);
					foreach (var match in matches)
						rows.Add (match);
				} else {
					var index = LastIndexOfFile (group.Key) + 1;
					foreach (var match in matches)
						rows.Insert (index++, match);
				}
				fileRow.Count += matches.Count;
				matchCount += matches.Count;
				var position = rows.IndexOf (fileRow);
				rows[position] = fileRow;
			}
			if (list.SelectedItem == null && rows.Count > 1)
				list.SelectedIndex = 1;
		}

		int LastIndexOfFile (string fileName)
		{
			for (var i = rows.Count - 1; i >= 0; i--) {
				if (rows[i].FileName == fileName)
					return i;
			}
			return rows.Count - 1;
		}

		SearchMatchRow CreateMatch (SearchResult result)
		{
			var lines = LinesOf (result);
			if (lines == null)
				return null;
			var offset = Math.Clamp (result.Offset, 0, lines.Text.Length);
			var (line, start, end) = lines.LineAt (offset);
			var column = offset - start + 1;
			var length = Math.Clamp (result.Length, 0, end - offset);
			var indentation = 0;
			while (start + indentation < offset && char.IsWhiteSpace (lines.Text[start + indentation]))
				indentation++;
			var before = lines.Text.Substring (start + indentation, offset - start - indentation);
			var match = lines.Text.Substring (offset, length);
			var after = lines.Text.Substring (offset + length, end - offset - length);
			if (before.Length > PreviewLength / 2)
				before = "…" + before[^(PreviewLength / 2)..];
			if (after.Length > PreviewLength)
				after = after[..PreviewLength] + "…";
			return new SearchMatchRow (result, line, column, before, match, after.TrimEnd ());
		}

		FileLines LinesOf (SearchResult result)
		{
			var file = result.FileName ?? "";
			if (texts.TryGetValue (file, out var lines))
				return lines;
			string text = null;
			try {
				using var reader = IdeApp.IsInitialized ? result.FileProvider?.ReadString (true) : null;
				text = reader?.ReadToEnd ();
			} catch (Exception ex) {
				LoggingService.LogError ("Could not read " + file, ex);
			}
			if (text == null && File.Exists (file))
				text = File.ReadAllText (file);
			lines = text == null ? null : new FileLines (text);
			texts[file] = lines;
			return lines;
		}

		string DisplayPath (string fileName)
		{
			if (string.IsNullOrEmpty (fileName))
				return "";
			var path = (FilePath)fileName;
			switch (pathMode) {
			case PathMode.Hidden:
				return path.FileName;
			case PathMode.Absolute:
				return path.FullPath;
			}
			var solution = IdeApp.IsInitialized ? IdeApp.ProjectOperations.CurrentSelectedSolution ?? IdeApp.Workspace.GetAllSolutions ().FirstOrDefault () : null;
			if (solution != null && path.IsChildPathOf (solution.BaseDirectory))
				return path.ToRelative (solution.BaseDirectory);
			return path.FullPath;
		}

		void JumpToSelected ()
		{
			switch (list.SelectedItem) {
			case SearchMatchRow match:
				JumpTo (match);
				break;
			case SearchFileRow file:
				var first = rows.OfType<SearchMatchRow> ().FirstOrDefault (m => m.FileName == file.FileName);
				if (first != null)
					JumpTo (first);
				break;
			}
		}

		static void JumpTo (SearchMatchRow match)
		{
			var result = match.Result;
			EditorNavigation.OpenAndSelectAsync (result.FileName, result.FileProvider?.Project, result.Offset, result.Length).Ignore ();
		}

		static Control CreateRow (SearchResultRow row)
		{
			switch (row) {
			case SearchFileRow file: {
					var icon = Icons.ForFile (file.FileName);
					icon.VerticalAlignment = VerticalAlignment.Center;
					var name = new TextBlock { Text = file.Display, VerticalAlignment = VerticalAlignment.Center, Classes = { "strong" }, TextTrimming = TextTrimming.CharacterEllipsis };
					var count = new TextBlock { Text = file.Count.ToString (System.Globalization.CultureInfo.CurrentCulture), VerticalAlignment = VerticalAlignment.Center, Classes = { "secondary", "small" } };
					return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Height = 24, Margin = new Thickness (8, 0), Children = { icon, name, count } };
				}
			case SearchMatchRow match: {
					var line = new TextBlock {
						Text = match.Line.ToString (System.Globalization.CultureInfo.CurrentCulture),
						Width = 56,
						TextAlignment = TextAlignment.Right,
						VerticalAlignment = VerticalAlignment.Center,
						Classes = { "codeSmall", "secondary" },
					};
					var preview = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Classes = { "codeSmall" } };
					preview.Inlines = new InlineCollection {
						new Run (match.Before),
						CreateHighlight (match.Match, preview),
						new Run (match.After),
					};
					var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("Auto,*"), Height = 22, Background = Brushes.Transparent };
					preview.Margin = new Thickness (12, 0, 8, 0);
					grid.Children.Add (line);
					Grid.SetColumn (preview, 1);
					grid.Children.Add (preview);
					return grid;
				}
			}
			return new Panel ();
		}

		static Run CreateHighlight (string text, TextBlock owner)
		{
			var run = new Run (text) { FontWeight = FontWeight.SemiBold };
			run.Bind (TextElement.ForegroundProperty, owner.GetResourceObservable ("Brush.Accent.Base"));
			return run;
		}

		sealed class FileLines
		{
			readonly List<int> starts = new List<int> { 0 };

			public FileLines (string text)
			{
				Text = text;
				for (var i = 0; i < text.Length; i++) {
					if (text[i] == '\n')
						starts.Add (i + 1);
				}
			}

			public string Text { get; }

			public (int Line, int Start, int End) LineAt (int offset)
			{
				var index = starts.BinarySearch (offset);
				if (index < 0)
					index = ~index - 1;
				var start = starts[index];
				var end = index + 1 < starts.Count ? starts[index + 1] - 1 : Text.Length;
				if (end > start && Text[end - 1] == '\r')
					end--;
				return (index + 1, start, Math.Max (start, end));
			}
		}
	}
}
