//
// NewFileDialog.cs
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
using Avalonia.Media;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Templates;
using MonoDevelop.Projects;

namespace Quark.Modern.Shell
{
	sealed class NewFileDialog : ModernDialog
	{
		readonly Project project;
		readonly FilePath directory;
		readonly ListBox list = new ListBox { Height = 300, MinWidth = 520 };
		readonly TextBlock description = new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "secondary", "small" }, MinHeight = 34 };
		readonly TextBox name = new TextBox ();
		readonly TextBlock status = new TextBlock { Classes = { "secondary", "small" } };
		readonly Button create;
		IReadOnlyList<DotNetNewTemplateClassification> items = Array.Empty<DotNetNewTemplateClassification> ();
		bool nameEdited;
		bool creating;

		public NewFileDialog (Project project, FilePath directory) : base (GettextCatalog.GetString ("New File"))
		{
			this.project = project;
			this.directory = directory;
			MaxWidth = 720;
			list.SelectionChanged += (sender, args) => OnTemplateSelected ();
			list.DoubleTapped += (sender, args) => CreateAsync ().Ignore ();
			name.TextChanged += (sender, args) => {
				if (name.IsFocused)
					nameEdited = true;
				UpdateButtons ();
			};
			var location = new TextBlock {
				Text = GettextCatalog.GetString ("Location: {0}", directory.FullPath),
				Classes = { "secondary", "small" },
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			Body = new StackPanel {
				Spacing = 8,
				Children = {
					list,
					description,
					new TextBlock { Text = GettextCatalog.GetString ("Name"), Classes = { "small", "secondary" } },
					name,
					location,
					status,
				},
			};
			AddButton (GettextCatalog.GetString ("Cancel"), false, Cancel);
			create = AddButton (GettextCatalog.GetString ("Create"), true, () => CreateAsync ().Ignore ());
			create.IsEnabled = false;
			status.Text = GettextCatalog.GetString ("Reading the templates of dotnet new…");
			LoadAsync ().Ignore ();
		}

		public IReadOnlyList<FilePath> CreatedFiles { get; private set; } = Array.Empty<FilePath> ();

		protected override InputElement FocusTarget => name;

		async Task LoadAsync ()
		{
			try {
				var templates = await DotNetNewTemplateCatalog.Default.GetTemplatesAsync ();
				items = DotNetNewItemTemplates.GetItemTemplates (templates)
					.Where (item => DotNetNewItemTemplates.GetLanguages (item, project).Count > 0)
					.Where (item => project != null || !item.Template.NeedsProject)
					.OrderBy (item => Rank (item))
					.ThenBy (item => item.Template.Name, StringComparer.OrdinalIgnoreCase)
					.ToList ();
			} catch (Exception ex) {
				LoggingService.LogError ("Could not read the dotnet new item templates", ex);
			}
			list.ItemsSource = items.Select (CreateRow).ToList ();
			status.Text = items.Count == 0 ? GettextCatalog.GetString ("No item template of dotnet new was found.") : "";
			if (items.Count > 0)
				list.SelectedIndex = 0;
		}

		static int Rank (DotNetNewTemplateClassification item)
		{
			string[] first = { "class", "interface", "record", "struct", "enum" };
			var index = Array.FindIndex (first, n => item.Template.ShortNames.Contains (n, StringComparer.OrdinalIgnoreCase));
			return index < 0 ? first.Length : index;
		}

		static Control CreateRow (DotNetNewTemplateClassification item)
		{
			var title = new TextBlock { Text = item.Template.Name, VerticalAlignment = VerticalAlignment.Center };
			var shortName = new TextBlock { Text = item.Template.ShortName ?? "", Classes = { "secondary", "small" }, VerticalAlignment = VerticalAlignment.Center };
			var category = new TextBlock { Text = item.Category ?? "", Classes = { "secondary", "small" }, VerticalAlignment = VerticalAlignment.Center };
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,140,110"), Height = 26 };
			grid.Children.Add (title);
			Grid.SetColumn (shortName, 1);
			grid.Children.Add (shortName);
			Grid.SetColumn (category, 2);
			grid.Children.Add (category);
			return grid;
		}

		DotNetNewTemplateClassification Selected => list.SelectedIndex >= 0 && list.SelectedIndex < items.Count ? items[list.SelectedIndex] : null;

		void OnTemplateSelected ()
		{
			var item = Selected;
			description.Text = item?.Template.Description ?? "";
			if (item != null && !nameEdited)
				name.Text = DefaultName (item);
			name.IsEnabled = item?.Template.UsesName != false;
			UpdateButtons ();
		}

		static string DefaultName (DotNetNewTemplateClassification item)
		{
			if (!string.IsNullOrEmpty (item.Template.DefaultName))
				return item.Template.DefaultName;
			var shortName = item.Template.ShortName ?? "Item";
			return char.ToUpperInvariant (shortName[0]) + shortName.Substring (1) + "1";
		}

		void UpdateButtons () => create.IsEnabled = !creating && Selected != null && (Selected.Template.UsesName == false || !string.IsNullOrWhiteSpace (name.Text));

		internal bool TemplatesLoaded => list.ItemsSource != null;

		internal bool SelectTemplate (string shortName)
		{
			var index = items.ToList ().FindIndex (i => i.Template.ShortNames.Contains (shortName, StringComparer.OrdinalIgnoreCase));
			list.SelectedIndex = index;
			return index >= 0;
		}

		internal string ItemName {
			set {
				nameEdited = true;
				name.Text = value;
			}
		}

		internal async Task CreateAsync ()
		{
			var item = Selected;
			if (item == null || creating || !create.IsEnabled)
				return;
			creating = true;
			UpdateButtons ();
			status.Text = GettextCatalog.GetString ("Creating…");
			try {
				var languages = DotNetNewItemTemplates.GetLanguages (item, project);
				var language = languages.Count > 0 ? languages[0] : "";
				var itemName = item.Template.UsesName == false ? null : name.Text.Trim ();
				System.IO.Directory.CreateDirectory (directory);
				CreatedFiles = await DotNetNewItemTemplates.CreateAsync (item.Template, language, directory, itemName, project, CancellationToken.None);
				if (CreatedFiles.Count == 0) {
					status.Text = GettextCatalog.GetString ("dotnet new did not create any file (does it already exist?).");
					return;
				}
				Finish (1);
			} catch (Exception ex) {
				LoggingService.LogError ("Could not create the file", ex);
				status.Text = ex.Message;
			} finally {
				creating = false;
				if (IsVisible)
					UpdateButtons ();
			}
		}

		protected override void Cancel () => Finish (0);
	}
}
