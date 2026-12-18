//
// FindInFilesDialog.cs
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
using Avalonia.Layout;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Projects;

namespace Quark.Modern.Shell
{
	enum SearchScopeKind
	{
		Solution,
		Project,
		OpenFiles,
		Document,
		Directory,
	}

	sealed class FindInFilesRequest
	{
		public string Pattern { get; init; }

		public string ReplacePattern { get; init; }

		public SearchScopeKind Scope { get; init; }

		public string Directory { get; init; }

		public bool Recurse { get; init; } = true;

		public FilterOptions Options { get; init; } = new FilterOptions ();

		public Scope CreateScope ()
		{
			switch (Scope) {
			case SearchScopeKind.Project:
				var project = IdeApp.ProjectOperations.CurrentSelectedProject
					?? IdeApp.Workbench.ActiveDocument?.Owner as Project;
				return project == null ? new WholeSolutionScope () : new WholeProjectScope (project);
			case SearchScopeKind.OpenFiles:
				return new AllOpenFilesScope ();
			case SearchScopeKind.Document:
				return new DocumentScope ();
			case SearchScopeKind.Directory:
				return new DirectoryScope (Directory, Recurse);
			default:
				return new WholeSolutionScope ();
			}
		}
	}

	sealed class FindInFilesDialog : ModernDialog
	{
		const string SettingsPrefix = "Quark.Modern.FindInFiles.";

		readonly TextBox find = new TextBox { MinWidth = 420 };
		readonly TextBox replace = new TextBox ();
		readonly ComboBox scope = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
		readonly TextBox directory = new TextBox ();
		readonly CheckBox recurse = new CheckBox { Content = GettextCatalog.GetString ("Include subfolders"), IsChecked = true };
		readonly TextBox mask = new TextBox { PlaceholderText = "*.cs;*.axaml" };
		readonly CheckBox caseSensitive = new CheckBox { Content = GettextCatalog.GetString ("Match case") };
		readonly CheckBox wholeWord = new CheckBox { Content = GettextCatalog.GetString ("Whole word") };
		readonly CheckBox regex = new CheckBox { Content = GettextCatalog.GetString ("Regular expression") };
		readonly StackPanel directoryRow;
		readonly bool replaceMode;

		public FindInFilesDialog (bool replaceMode, string initialPattern, string initialDirectory)
			: base (replaceMode ? GettextCatalog.GetString ("Replace in Files") : GettextCatalog.GetString ("Find in Files"))
		{
			this.replaceMode = replaceMode;
			MaxWidth = 640;
			find.Text = initialPattern ?? PropertyService.Get (SettingsPrefix + "Pattern", "");
			replace.Text = PropertyService.Get (SettingsPrefix + "Replace", "");
			mask.Text = PropertyService.Get (SettingsPrefix + "Mask", "");
			caseSensitive.IsChecked = PropertyService.Get (SettingsPrefix + "CaseSensitive", false);
			wholeWord.IsChecked = PropertyService.Get (SettingsPrefix + "WholeWord", false);
			regex.IsChecked = PropertyService.Get (SettingsPrefix + "Regex", false);

			var scopes = new List<(SearchScopeKind Kind, string Label)> ();
			if (IdeApp.Workspace.IsOpen) {
				scopes.Add ((SearchScopeKind.Solution, GettextCatalog.GetString ("Whole solution")));
				scopes.Add ((SearchScopeKind.Project, GettextCatalog.GetString ("Current project")));
			}
			if (IdeApp.Workbench.Documents.Count > 0) {
				scopes.Add ((SearchScopeKind.OpenFiles, GettextCatalog.GetString ("All open files")));
				if (IdeApp.Workbench.ActiveDocument != null)
					scopes.Add ((SearchScopeKind.Document, GettextCatalog.GetString ("Current document")));
			}
			scopes.Add ((SearchScopeKind.Directory, GettextCatalog.GetString ("Folder")));
			foreach (var item in scopes)
				scope.Items.Add (new ComboBoxItem { Content = item.Label, Tag = item.Kind });
			var saved = (SearchScopeKind)PropertyService.Get (SettingsPrefix + "Scope", (int)SearchScopeKind.Solution);
			var start = initialDirectory != null ? SearchScopeKind.Directory : saved;
			scope.SelectedIndex = Math.Max (0, scopes.FindIndex (s => s.Kind == start));

			directory.Text = initialDirectory
				?? PropertyService.Get<string> (SettingsPrefix + "Directory", null)
				?? IdeApp.Workspace.GetAllSolutions ().FirstOrDefault ()?.BaseDirectory.ToString ()
				?? Environment.GetFolderPath (Environment.SpecialFolder.UserProfile);
			var browse = new Button { Content = GettextCatalog.GetString ("Browse…") };
			browse.Click += (sender, args) => Browse ();
			var directoryLine = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto"), ColumnSpacing = 8 };
			directoryLine.Children.Add (directory);
			Grid.SetColumn (browse, 1);
			directoryLine.Children.Add (browse);
			directoryRow = new StackPanel { Spacing = 6, Children = { directoryLine, recurse } };
			scope.SelectionChanged += (sender, args) => UpdateDirectoryRow ();

			var panel = new StackPanel { Spacing = 6 };
			panel.Children.Add (Label (GettextCatalog.GetString ("Find")));
			panel.Children.Add (find);
			if (replaceMode) {
				panel.Children.Add (Label (GettextCatalog.GetString ("Replace with")));
				panel.Children.Add (replace);
			}
			panel.Children.Add (Label (GettextCatalog.GetString ("Look in")));
			panel.Children.Add (scope);
			panel.Children.Add (directoryRow);
			panel.Children.Add (Label (GettextCatalog.GetString ("File mask")));
			panel.Children.Add (mask);
			panel.Children.Add (new WrapPanel { Margin = new Thickness (0, 6, 0, 0), ItemSpacing = 16, Children = { caseSensitive, wholeWord, regex } });
			Body = panel;
			UpdateDirectoryRow ();

			AddButton (GettextCatalog.GetString ("Cancel"), false, Cancel);
			AddButton (replaceMode ? GettextCatalog.GetString ("Replace All") : GettextCatalog.GetString ("Find"), true, Accept);
		}

		public FindInFilesRequest Request { get; private set; }

		protected override InputElement FocusTarget => find;

		protected override void OnOpened (EventArgs e)
		{
			base.OnOpened (e);
			find.SelectAll ();
		}

		static TextBlock Label (string text) => new TextBlock { Text = text, Classes = { "small", "secondary" }, Margin = new Thickness (0, 4, 0, 0) };

		SearchScopeKind SelectedScope => (scope.SelectedItem as ComboBoxItem)?.Tag is SearchScopeKind kind ? kind : SearchScopeKind.Solution;

		void UpdateDirectoryRow () => directoryRow.IsVisible = SelectedScope == SearchScopeKind.Directory;

		void Browse ()
		{
			var dialog = new MonoDevelop.Components.SelectFolderDialog (GettextCatalog.GetString ("Folder to search")) {
				CurrentFolder = directory.Text,
			};
			if (dialog.Run ())
				directory.Text = dialog.SelectedFile;
		}

		void Accept ()
		{
			if (string.IsNullOrEmpty (find.Text))
				return;
			var options = new FilterOptions {
				FileMask = string.IsNullOrWhiteSpace (mask.Text) ? "*" : mask.Text.Trim (),
				CaseSensitive = caseSensitive.IsChecked == true,
				WholeWordsOnly = wholeWord.IsChecked == true,
				RegexSearch = regex.IsChecked == true,
			};
			var finder = new FindReplace ();
			if (!finder.ValidatePattern (options, find.Text)) {
				MessageService.ShowError (GettextCatalog.GetString ("The search pattern is invalid."));
				return;
			}
			if (SelectedScope == SearchScopeKind.Directory && !System.IO.Directory.Exists (directory.Text)) {
				MessageService.ShowError (GettextCatalog.GetString ("The folder '{0}' does not exist.", directory.Text));
				return;
			}
			PropertyService.Set (SettingsPrefix + "Pattern", find.Text);
			PropertyService.Set (SettingsPrefix + "Mask", mask.Text ?? "");
			PropertyService.Set (SettingsPrefix + "CaseSensitive", options.CaseSensitive);
			PropertyService.Set (SettingsPrefix + "WholeWord", options.WholeWordsOnly);
			PropertyService.Set (SettingsPrefix + "Regex", options.RegexSearch);
			PropertyService.Set (SettingsPrefix + "Scope", (int)SelectedScope);
			if (SelectedScope == SearchScopeKind.Directory)
				PropertyService.Set (SettingsPrefix + "Directory", directory.Text);
			if (replaceMode)
				PropertyService.Set (SettingsPrefix + "Replace", replace.Text ?? "");
			Request = new FindInFilesRequest {
				Pattern = find.Text,
				ReplacePattern = replaceMode ? replace.Text ?? "" : null,
				Scope = SelectedScope,
				Directory = directory.Text,
				Recurse = recurse.IsChecked == true,
				Options = options,
			};
			Finish (1);
		}

		protected override void Cancel () => Finish (0);
	}

	static class FindInFilesRunner
	{
		public static Task RunAsync (FindInFilesRequest request)
		{
			var scope = request.CreateScope ();
			return RunAsync (scope, request.Pattern, request.ReplacePattern, request.Options);
		}

		public static Task RunAsync (Scope scope, string pattern, string replacePattern, FilterOptions options)
		{
			var finder = new FindReplace ();
			var monitor = IdeApp.Workbench.ProgressMonitors.GetSearchProgressMonitor (true);
			monitor.PathMode = scope.PathMode;
			monitor.ReportStatus (scope.GetDescription (options, pattern, replacePattern));
			var token = monitor.CancellationToken;
			return Task.Run (() => {
				using (monitor) {
					var results = new List<SearchResult> ();
					string error = null;
					try {
						foreach (var result in finder.FindAll (scope, monitor, pattern, replacePattern, options, token)) {
							if (token.IsCancellationRequested)
								return;
							results.Add (result);
						}
						monitor.ReportResults (results);
					} catch (Exception ex) {
						error = ex.Message;
						LoggingService.LogError ("The search failed", ex);
					}
					if (error != null) {
						monitor.ReportStatus (GettextCatalog.GetString ("The search could not be finished: {0}", error));
					} else if (!token.IsCancellationRequested) {
						var matches = GettextCatalog.GetPluralString ("{0} match", "{0} matches", finder.FoundMatchesCount, finder.FoundMatchesCount);
						var matchedFiles = results.Select (r => r.FileName).Distinct ().Count ();
						var files = GettextCatalog.GetPluralString ("in {0} file", "in {0} files", matchedFiles, matchedFiles);
						monitor.ReportStatus (replacePattern == null
							? GettextCatalog.GetString ("{0} {1}.", matches, files)
							: GettextCatalog.GetString ("Replaced {0} {1}.", matches, files));
					}
				}
			}, CancellationToken.None);
		}
	}
}
