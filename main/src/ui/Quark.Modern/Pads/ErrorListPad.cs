//
// ErrorListPad.cs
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
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Pads;
using MonoDevelop.Ide.Tasks;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Pads
{
	sealed class ErrorListPad : PadContent, IErrorListPad
	{
		const string Columns = "84,96,*,170,210,72";

		readonly DockPanel root = new DockPanel ();
		readonly SeverityFilter errors = new SeverityFilter ("error", "State.Error");
		readonly SeverityFilter warnings = new SeverityFilter ("warning", "State.Warning");
		readonly SeverityFilter messages = new SeverityFilter ("info", "Accent.Base");
		readonly TextBox search = new TextBox ();
		readonly ListBox list = new ListBox ();
		readonly ObservableCollection<TaskListEntry> rows = new ObservableCollection<TaskListEntry> ();
		bool refreshScheduled;

		public ErrorListPad ()
		{
			search.Classes.Add ("search");
			search.Classes.Add ("small");
			search.PlaceholderText = GettextCatalog.GetString ("Search in Error List (Ctrl+F)");
			search.InnerLeftContent = Icons.Create ("search", 14, "Text.Tertiary");
			search.HorizontalAlignment = HorizontalAlignment.Stretch;
			search.TextChanged += (sender, args) => Refresh ();
			search.KeyDown += (sender, args) => {
				if (args.Key == Key.Escape) {
					search.Text = "";
					args.Handled = true;
				}
			};

			foreach (var filter in new[] { errors, warnings, messages })
				filter.Toggled += (sender, args) => Refresh ();

			var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { errors.Button, warnings.Button, messages.Button } };
			var toolbar = new DockPanel { Margin = new Thickness (8, 6), LastChildFill = true };
			DockPanel.SetDock (filters, Dock.Left);
			search.Margin = new Thickness (8, 0, 0, 0);
			search.MaxWidth = 460;
			search.HorizontalAlignment = HorizontalAlignment.Left;
			toolbar.Children.Add (filters);
			toolbar.Children.Add (search);
			DockPanel.SetDock (toolbar, Dock.Top);

			var header = CreateHeader ();
			DockPanel.SetDock (header, Dock.Top);

			list.Classes.Add ("table");
			list.ItemsSource = rows;
			list.ItemTemplate = new FuncDataTemplate<TaskListEntry> ((entry, scope) => CreateRow (entry), true);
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
			root.Children.Add (header);
			root.Children.Add (list);
			root.KeyDown += (sender, args) => {
				if (args.Key == Key.F && args.KeyModifiers == KeyModifiers.Control) {
					search.Focus ();
					search.SelectAll ();
					args.Handled = true;
				}
			};

			var store = IdeServices.TaskService.Errors;
			store.TasksAdded += OnTasksChanged;
			store.TasksRemoved += OnTasksChanged;
			store.TasksChanged += OnTasksChanged;
			Refresh ();
		}

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public IReadOnlyList<TaskListEntry> VisibleEntries => rows;

		public int ErrorCount => errors.Count;

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			window.Title = GettextCatalog.GetString ("Error List");
		}

		public void SelectTaskListEntry (TaskListEntry taskListEntry)
		{
			if (!rows.Contains (taskListEntry)) {
				search.Text = "";
				SeverityFor (taskListEntry).Show ();
				RefreshNow ();
			}
			list.SelectedItem = taskListEntry;
			list.ScrollIntoView (taskListEntry);
		}

		public void FocusOutputView ()
		{
			var pad = IdeApp.Workbench.Pads.FirstOrDefault (p => p.Content is OutputPad output && output.TypeTag == ModernProgressMonitorManager.BuildOutputId);
			pad?.BringToFront (true);
		}

		public void JumpTo (TaskListEntry entry)
		{
			list.SelectedItem = entry;
			JumpToSelected ();
		}

		public override void Dispose ()
		{
			var store = IdeServices.TaskService.Errors;
			store.TasksAdded -= OnTasksChanged;
			store.TasksRemoved -= OnTasksChanged;
			store.TasksChanged -= OnTasksChanged;
			base.Dispose ();
		}

		void OnTasksChanged (object sender, TaskEventArgs e) => Refresh ();

		void Refresh ()
		{
			if (refreshScheduled)
				return;
			refreshScheduled = true;
			Dispatcher.UIThread.Post (RefreshNow, DispatcherPriority.Background);
		}

		void RefreshNow ()
		{
			refreshScheduled = false;
			var all = IdeServices.TaskService.Errors.ToList ();
			errors.Count = all.Count (e => e.Severity == TaskSeverity.Error);
			warnings.Count = all.Count (e => e.Severity == TaskSeverity.Warning);
			messages.Count = all.Count (e => IsMessage (e.Severity));
			errors.Label = GettextCatalog.GetPluralString ("{0} Error", "{0} Errors", errors.Count, errors.Count);
			warnings.Label = GettextCatalog.GetPluralString ("{0} Warning", "{0} Warnings", warnings.Count, warnings.Count);
			messages.Label = GettextCatalog.GetPluralString ("{0} Message", "{0} Messages", messages.Count, messages.Count);

			var text = search.Text?.Trim () ?? "";
			var selected = list.SelectedItem as TaskListEntry;
			var visible = all
				.Where (e => SeverityFor (e).IsShown)
				.Where (e => text.Length == 0 || Matches (e, text))
				.OrderBy (e => e.Severity)
				.ThenBy (e => e.FileName.FileName, StringComparer.OrdinalIgnoreCase)
				.ThenBy (e => e.Line)
				.ToList ();
			rows.Clear ();
			foreach (var entry in visible)
				rows.Add (entry);
			if (selected != null && rows.Contains (selected))
				list.SelectedItem = selected;
		}

		SeverityFilter SeverityFor (TaskListEntry entry) => entry.Severity switch {
			TaskSeverity.Error => errors,
			TaskSeverity.Warning => warnings,
			_ => messages,
		};

		static bool IsMessage (TaskSeverity severity) => severity != TaskSeverity.Error && severity != TaskSeverity.Warning;

		static bool Matches (TaskListEntry entry, string text)
			=> Contains (entry.Description, text)
			|| Contains (entry.Code, text)
			|| Contains (entry.FileName.FileName, text)
			|| Contains (ProjectName (entry), text);

		static bool Contains (string value, string text) => value != null && value.Contains (text, StringComparison.OrdinalIgnoreCase);

		static string ProjectName (TaskListEntry entry) => entry.WorkspaceObject?.Name ?? "";

		void JumpToSelected ()
		{
			if (list.SelectedItem is TaskListEntry entry)
				entry.JumpToPosition ();
		}

		static Border CreateHeader ()
		{
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions (Columns), Height = 28 };
			grid.Classes.Add ("tableHeader");
			string[] titles = {
				GettextCatalog.GetString ("Severity"),
				GettextCatalog.GetString ("Code"),
				GettextCatalog.GetString ("Description"),
				GettextCatalog.GetString ("Project"),
				GettextCatalog.GetString ("File"),
				GettextCatalog.GetString ("Line"),
			};
			for (var i = 0; i < titles.Length; i++) {
				var title = new TextBlock { Text = titles[i], Classes = { "secondary" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (10, 0) };
				Grid.SetColumn (title, i);
				grid.Children.Add (title);
			}
			var border = new Border { BorderThickness = new Thickness (0, 1), Child = grid };
			border.Bind (Border.BorderBrushProperty, border.GetResourceObservable ("Brush.Border.Subtle"));
			return border;
		}

		static Control CreateRow (TaskListEntry entry)
		{
			if (entry == null)
				return new Panel ();
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions (Columns), Height = 24, Background = Brushes.Transparent };
			var (icon, color) = entry.Severity switch {
				TaskSeverity.Error => ("error", "State.Error"),
				TaskSeverity.Warning => ("warning", "State.Warning"),
				_ => ("info", "Accent.Base"),
			};
			var glyph = Icons.Create (icon, 14, color);
			glyph.Margin = new Thickness (10, 0);
			glyph.HorizontalAlignment = HorizontalAlignment.Left;
			glyph.VerticalAlignment = VerticalAlignment.Center;
			grid.Children.Add (glyph);
			AddCell (grid, 1, entry.Code ?? "", "codeSmall", "Brush.Accent.Base");
			AddCell (grid, 2, DescriptionOf (entry), null, null);
			AddCell (grid, 3, ProjectName (entry), null, null);
			AddCell (grid, 4, entry.FileName.IsNullOrEmpty ? "" : entry.FileName.FileName, null, null);
			AddCell (grid, 5, entry.Line > 0 ? GettextCatalog.GetString ("Ln {0}", entry.Line) : "", null, null);
			ToolTip.SetTip (grid, entry.Description);
			return grid;
		}

		static string DescriptionOf (TaskListEntry entry)
		{
			var description = entry.Description ?? "";
			var suffix = " (" + entry.Code + ")";
			return !string.IsNullOrEmpty (entry.Code) && description.EndsWith (suffix, StringComparison.Ordinal) ? description[..^suffix.Length] : description;
		}

		static void AddCell (Grid grid, int column, string text, string textClass, string brush)
		{
			var cell = new TextBlock {
				Text = text,
				Margin = new Thickness (10, 0),
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			if (textClass != null)
				cell.Classes.Add (textClass);
			if (brush != null)
				cell.Bind (TextBlock.ForegroundProperty, cell.GetResourceObservable (brush));
			Grid.SetColumn (cell, column);
			grid.Children.Add (cell);
		}

		sealed class SeverityFilter
		{
			readonly TextBlock label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
			public SeverityFilter (string icon, string color)
			{
				var glyph = Icons.Create (icon, 14, color);
				glyph.VerticalAlignment = VerticalAlignment.Center;
				Button = new ToggleButton {
					IsChecked = true,
					Classes = { "chip" },
					Focusable = true,
					Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { glyph, label } },
				};
				Button.IsCheckedChanged += (sender, args) => Toggled?.Invoke (this, EventArgs.Empty);
			}

			public event EventHandler Toggled;

			public ToggleButton Button { get; }

			public bool IsShown => Button.IsChecked == true;

			public int Count { get; set; }

			public string Label {
				set => label.Text = value;
			}

			public void Show () => Button.IsChecked = true;
		}
	}
}
