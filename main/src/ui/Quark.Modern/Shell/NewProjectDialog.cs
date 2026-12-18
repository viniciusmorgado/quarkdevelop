//
// NewProjectDialog.cs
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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Projects;
using MonoDevelop.Ide.Templates;
using Quark.Modern.Hosting;

namespace Quark.Modern.Shell
{
	sealed class ModernNewProjectBackend : INewProjectDialogBackend
	{
		INewProjectDialogController controller;
		NewProjectDialog window;
		bool canMoveToNextPage;

		public void RegisterController (INewProjectDialogController controller) => this.controller = controller;

		public void ShowDialog ()
		{
			window = new NewProjectDialog (controller);
			ModernWindows.RunModal (window, ModernWindows.Main);
			window = null;
		}

		public void CloseDialog () => window?.CloseFromController ();

		public bool CanMoveToNextPage {
			get => canMoveToNextPage;
			set {
				canMoveToNextPage = value;
				window?.UpdateButtons ();
			}
		}

		public Task MoveToNextPage () => window?.NextAsync () ?? Task.CompletedTask;
	}

	sealed class NewProjectDialog : ModernDialog
	{
		readonly INewProjectDialogController controller;
		readonly List<SolutionTemplate> templates = new List<SolutionTemplate> ();
		readonly ListBox list = new ListBox { Height = 340 };
		readonly TextBlock description = new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "secondary" }, MaxWidth = 300 };
		readonly TextBlock templateTitle = new TextBlock { Classes = { "strong" }, TextWrapping = TextWrapping.Wrap };
		readonly ComboBox language = new ComboBox { MinWidth = 120 };
		readonly TextBox projectName = new TextBox ();
		readonly TextBox solutionName = new TextBox ();
		readonly TextBox location = new TextBox ();
		readonly CheckBox projectDirectory = new CheckBox { Content = GettextCatalog.GetString ("Put the project in its own folder inside the solution folder") };
		readonly CheckBox gitIgnore = new CheckBox { Content = GettextCatalog.GetString ("Add a .gitignore file") };
		readonly CheckBox useGit = new CheckBox { Content = GettextCatalog.GetString ("Create a Git repository") };
		readonly TextBlock preview = new TextBlock { Classes = { "secondary", "small" }, TextWrapping = TextWrapping.Wrap };
		readonly Control templatePage;
		readonly Control configurationPage;
		readonly Button back;
		readonly Button next;
		bool closing;
		bool updating;

		public NewProjectDialog (INewProjectDialogController controller)
			: base (controller.IsNewSolution ? GettextCatalog.GetString ("New Solution") : GettextCatalog.GetString ("New Project"))
		{
			this.controller = controller;
			MaxWidth = 860;
			templatePage = CreateTemplatePage ();
			configurationPage = CreateConfigurationPage ();
			Body = templatePage;
			AddButton (GettextCatalog.GetString ("Cancel"), false, Cancel);
			back = AddButton (GettextCatalog.GetString ("Back"), false, Back);
			next = AddButton (GettextCatalog.GetString ("Next"), true, () => NextAsync ().Ignore ());
			FillTemplates ();
			UpdateButtons ();
		}

		protected override InputElement FocusTarget => list;

		Grid CreateTemplatePage ()
		{
			list.MinWidth = 440;
			list.SelectionChanged += (sender, args) => OnTemplateSelected ();
			list.DoubleTapped += (sender, args) => NextAsync ().Ignore ();
			language.SelectionChanged += (sender, args) => {
				if (!updating && language.SelectedItem is string value)
					controller.SelectedLanguage = value;
			};
			var details = new StackPanel {
				Spacing = 10,
				Width = 300,
				Margin = new Thickness (16, 0, 0, 0),
				Children = {
					templateTitle,
					description,
					new TextBlock { Text = GettextCatalog.GetString ("Language"), Classes = { "small", "secondary" } },
					language,
				},
			};
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto") };
			grid.Children.Add (list);
			Grid.SetColumn (details, 1);
			grid.Children.Add (details);
			return grid;
		}

		StackPanel CreateConfigurationPage ()
		{
			var browse = new Button { Content = GettextCatalog.GetString ("Browse…") };
			browse.Click += (sender, args) => Browse ();
			var locationLine = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto"), ColumnSpacing = 8 };
			locationLine.Children.Add (location);
			Grid.SetColumn (browse, 1);
			locationLine.Children.Add (browse);
			projectName.TextChanged += (sender, args) => Apply (() => controller.FinalConfiguration.ProjectName = projectName.Text);
			solutionName.TextChanged += (sender, args) => Apply (() => controller.FinalConfiguration.SolutionName = solutionName.Text);
			location.TextChanged += (sender, args) => Apply (() => controller.FinalConfiguration.Location = location.Text);
			projectDirectory.IsCheckedChanged += (sender, args) => Apply (() => controller.FinalConfiguration.CreateProjectDirectoryInsideSolutionDirectory = projectDirectory.IsChecked == true);
			gitIgnore.IsCheckedChanged += (sender, args) => Apply (() => controller.FinalConfiguration.CreateGitIgnoreFile = gitIgnore.IsChecked == true);
			useGit.IsCheckedChanged += (sender, args) => Apply (() => controller.FinalConfiguration.UseGit = useGit.IsChecked == true);
			return new StackPanel {
				Spacing = 6,
				Width = 560,
				Children = {
					Label (GettextCatalog.GetString ("Project name")),
					projectName,
					Label (GettextCatalog.GetString ("Solution name")),
					solutionName,
					Label (GettextCatalog.GetString ("Location")),
					locationLine,
					new StackPanel { Spacing = 4, Margin = new Thickness (0, 8, 0, 0), Children = { projectDirectory, gitIgnore, useGit } },
					preview,
				},
			};
		}

		static TextBlock Label (string text) => new TextBlock { Text = text, Classes = { "small", "secondary" }, Margin = new Thickness (0, 4, 0, 0) };

		void Apply (Action change)
		{
			if (updating)
				return;
			change ();
			UpdatePreview ();
			UpdateButtons ();
		}

		void FillTemplates ()
		{
			var rows = new List<Control> ();
			foreach (var top in controller.TemplateCategories) {
				foreach (var second in top.Categories) {
					var group = second.Templates.Concat (second.Categories.SelectMany (third => third.Templates)).Distinct ().ToList ();
					if (group.Count == 0)
						continue;
					rows.Add (new ListBoxItem {
						Content = new TextBlock { Text = top.Name + " › " + second.Name, Classes = { "small", "secondary" } },
						IsEnabled = false,
						Focusable = false,
					});
					templates.Add (null);
					foreach (var template in group) {
						rows.Add (new ListBoxItem { Content = new TextBlock { Text = template.Name, Margin = new Thickness (12, 0, 0, 0) } });
						templates.Add (template);
					}
				}
			}
			list.ItemsSource = rows;
			var selected = controller.SelectedTemplate;
			var index = selected == null ? -1 : templates.FindIndex (t => t != null && t.Id == selected.Id);
			list.SelectedIndex = index >= 0 ? index : templates.FindIndex (t => t != null);
		}

		SolutionTemplate SelectedTemplate => list.SelectedIndex >= 0 && list.SelectedIndex < templates.Count ? templates[list.SelectedIndex] : null;

		void OnTemplateSelected ()
		{
			var template = SelectedTemplate;
			if (template == null)
				return;
			controller.SelectedTemplate = template;
			templateTitle.Text = template.Name;
			description.Text = template.Description ?? "";
			updating = true;
			try {
				var languages = template.AvailableLanguages?.ToList () ?? new List<string> ();
				language.ItemsSource = languages;
				language.IsEnabled = languages.Count > 1;
				var current = languages.Contains (controller.SelectedLanguage) ? controller.SelectedLanguage : languages.FirstOrDefault ();
				language.SelectedItem = current;
				if (current != null)
					controller.SelectedLanguage = current;
			} finally {
				updating = false;
			}
			UpdateButtons ();
		}

		void Browse ()
		{
			var dialog = new MonoDevelop.Components.SelectFolderDialog (GettextCatalog.GetString ("Location of the new project")) {
				CurrentFolder = location.Text,
			};
			if (dialog.Run ())
				location.Text = dialog.SelectedFile;
		}

		bool OnConfigurationPage => Body == configurationPage;

		public void UpdateButtons ()
		{
			if (back == null || next == null)
				return;
			back.IsVisible = OnConfigurationPage;
			next.Content = OnConfigurationPage ? GettextCatalog.GetString ("Create") : GettextCatalog.GetString ("Next");
			next.IsEnabled = !closing && (OnConfigurationPage ? controller.FinalConfiguration.IsValid : SelectedTemplate != null);
		}

		void ShowConfiguration ()
		{
			var configuration = controller.FinalConfiguration;
			updating = true;
			try {
				projectName.Text = configuration.ProjectName ?? "";
				projectName.IsEnabled = configuration.IsProjectNameEnabled;
				solutionName.Text = configuration.SolutionName ?? "";
				solutionName.IsEnabled = configuration.IsSolutionNameEnabled;
				location.Text = configuration.Location ?? "";
				projectDirectory.IsChecked = configuration.CreateProjectDirectoryInsideSolutionDirectory;
				projectDirectory.IsEnabled = configuration.IsCreateProjectDirectoryInsideSolutionDirectoryEnabled;
				gitIgnore.IsChecked = configuration.CreateGitIgnoreFile;
				gitIgnore.IsEnabled = configuration.IsGitIgnoreEnabled;
				useGit.IsChecked = configuration.UseGit;
				useGit.IsEnabled = configuration.IsUseGitEnabled;
				useGit.IsVisible = configuration.IsUseGitEnabled;
			} finally {
				updating = false;
			}
			Body = configurationPage;
			UpdatePreview ();
			UpdateButtons ();
			projectName.Focus ();
			projectName.SelectAll ();
		}

		void UpdatePreview ()
		{
			var configuration = controller.FinalConfiguration;
			var lines = new List<string> ();
			if (configuration.IsNewSolution && !string.IsNullOrEmpty (configuration.SolutionFileName))
				lines.Add (GettextCatalog.GetString ("Solution: {0}", configuration.SolutionFileName));
			if (configuration.HasProjects && !string.IsNullOrEmpty (configuration.ProjectFileName))
				lines.Add (GettextCatalog.GetString ("Project: {0}", configuration.ProjectFileName));
			preview.Text = string.Join (Environment.NewLine, lines);
		}

		void Back ()
		{
			if (!OnConfigurationPage)
				return;
			controller.MoveToPreviousPage ();
			Body = templatePage;
			UpdateButtons ();
		}

		public async Task NextAsync ()
		{
			if (closing || !next.IsEnabled)
				return;
			if (!OnConfigurationPage) {
				if (SelectedTemplate == null)
					return;
				controller.MoveToNextPage ();
				for (var guard = 0; controller.IsWizardPage && guard < 10; guard++)
					controller.MoveToNextPage ();
				ShowConfiguration ();
				return;
			}
			next.IsEnabled = false;
			try {
				await controller.Create ();
			} catch (Exception ex) {
				LoggingService.LogError ("Could not create the project", ex);
				MessageService.ShowError (GettextCatalog.GetString ("The project could not be created."), ex.Message);
			} finally {
				if (!closing)
					UpdateButtons ();
			}
		}

		internal bool SelectTemplate (Func<SolutionTemplate, bool> match)
		{
			var index = templates.FindIndex (t => t != null && match (t));
			list.SelectedIndex = index;
			return index >= 0;
		}

		internal string ProjectName {
			set => projectName.Text = value;
		}

		internal IEnumerable<string> TemplateNames => templates.Where (t => t != null).Select (t => t.Name);

		public void CloseFromController ()
		{
			closing = true;
			Finish (1);
		}

		protected override void Cancel ()
		{
			closing = true;
			Finish (0);
		}
	}
}
