//
// QuickSearch.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Projects;

namespace Quark.Modern.Shell
{
	sealed record QuickSearchItem (string Title, string Detail, string Kind, Func<Control> CreateIcon, Action Activate, int Rank);

	sealed class QuickSearch
	{
		const int MaxResults = 14;

		readonly TextBox input;
		readonly Popup popup;
		readonly ListBox list = new ListBox ();

		public QuickSearch (TextBox input)
		{
			this.input = input;
			list.Classes.Add ("palette");
			list.MaxHeight = 420;
			list.ItemTemplate = new FuncDataTemplate<QuickSearchItem> ((item, scope) => CreateRow (item), true);
			list.Tapped += (sender, args) => ActivateSelected ();
			ScrollViewer.SetHorizontalScrollBarVisibility (list, ScrollBarVisibility.Disabled);
			var frame = new Border { Classes = { "popup" }, Padding = new Thickness (4), Child = list };
			popup = new Popup {
				PlacementTarget = input,
				Placement = PlacementMode.BottomEdgeAlignedLeft,
				VerticalOffset = 4,
				IsLightDismissEnabled = true,
				Child = frame,
			};
			input.TextChanged += (sender, args) => Update ();
			input.GotFocus += (sender, args) => Update ();
			input.KeyDown += OnKeyDown;
			input.LostFocus += (sender, args) => Dispatcher.UIThread.Post (() => {
				if (!input.IsKeyboardFocusWithin && !list.IsKeyboardFocusWithin)
					popup.IsOpen = false;
			});
		}

		public Popup Popup => popup;

		public IReadOnlyList<QuickSearchItem> Results { get; private set; } = Array.Empty<QuickSearchItem> ();

		public void Focus ()
		{
			input.Focus ();
			input.SelectAll ();
		}

		public static IReadOnlyList<QuickSearchItem> Find (string query)
		{
			query = query?.Trim () ?? "";
			if (query.Length == 0)
				return Array.Empty<QuickSearchItem> ();
			return Files (query).Concat (Commands (query))
				.OrderBy (item => item.Rank)
				.ThenBy (item => item.Title.Length)
				.ThenBy (item => item.Title, StringComparer.CurrentCultureIgnoreCase)
				.Take (MaxResults)
				.ToList ();
		}

		void Update ()
		{
			Results = Find (input.Text);
			list.ItemsSource = Results;
			if (Results.Count > 0)
				list.SelectedIndex = 0;
			popup.Width = Math.Max (input.Bounds.Width, 360);
			popup.IsOpen = Results.Count > 0 && input.IsKeyboardFocusWithin;
		}

		void OnKeyDown (object sender, KeyEventArgs e)
		{
			switch (e.Key) {
			case Key.Down:
				Move (1);
				e.Handled = true;
				break;
			case Key.Up:
				Move (-1);
				e.Handled = true;
				break;
			case Key.Enter:
				ActivateSelected ();
				e.Handled = true;
				break;
			case Key.Escape:
				Dismiss ();
				e.Handled = true;
				break;
			}
		}

		void Move (int delta)
		{
			if (Results.Count == 0)
				return;
			list.SelectedIndex = (Math.Max (list.SelectedIndex, 0) + delta + Results.Count) % Results.Count;
			list.ScrollIntoView (list.SelectedIndex);
		}

		void ActivateSelected ()
		{
			var item = list.SelectedItem as QuickSearchItem ?? (Results.Count > 0 ? Results[0] : null);
			if (item == null)
				return;
			Dismiss ();
			Dispatcher.UIThread.Post (() => item.Activate ());
		}

		void Dismiss ()
		{
			popup.IsOpen = false;
			input.Text = "";
			IdeApp.Workbench.ActiveDocument?.Select ();
		}

		static IEnumerable<QuickSearchItem> Files (string query)
		{
			foreach (var project in IdeApp.Workspace.GetAllProjects ()) {
				foreach (var file in project.Files) {
					if (file.Subtype == Subtype.Directory || file.IsHidden || file.IsLink && !file.FilePath.IsChildPathOf (project.BaseDirectory))
						continue;
					var name = file.FilePath.FileName;
					var relative = file.ProjectVirtualPath.ToString ();
					var rank = name.StartsWith (query, StringComparison.CurrentCultureIgnoreCase) ? 0
						: name.Contains (query, StringComparison.CurrentCultureIgnoreCase) ? 1
						: relative.Contains (query, StringComparison.CurrentCultureIgnoreCase) ? 3
						: -1;
					if (rank < 0)
						continue;
					var path = file.FilePath;
					var owner = project;
					yield return new QuickSearchItem (name, project.Name + " · " + relative, GettextCatalog.GetString ("File"),
						() => Icons.ForFile (path), () => IdeApp.Workbench.OpenDocument (path, owner, true).Ignore (), rank);
				}
			}
		}

		static IEnumerable<QuickSearchItem> Commands (string query)
		{
			var manager = IdeApp.CommandService;
			foreach (var command in manager.GetCommands ()) {
				if (command is not ActionCommand || string.IsNullOrEmpty (command.Text))
					continue;
				var title = command.Text.Replace ("_", "", StringComparison.Ordinal).Replace ("...", "", StringComparison.Ordinal).Trim ();
				var rank = title.StartsWith (query, StringComparison.CurrentCultureIgnoreCase) ? 2
					: title.Contains (query, StringComparison.CurrentCultureIgnoreCase) ? 4
					: -1;
				if (rank < 0)
					continue;
				var info = manager.GetCommandInfo (command.Id, new CommandTargetRoute (CommandMenus.CommandTarget));
				if (info == null || !info.Enabled || !info.Visible)
					continue;
				var id = command.Id;
				var shortcut = CommandMenus.ShortcutLabel (id);
				var detail = string.IsNullOrEmpty (command.Category) ? shortcut : string.IsNullOrEmpty (shortcut) ? command.Category : command.Category + " · " + shortcut;
				yield return new QuickSearchItem (title, detail, GettextCatalog.GetString ("Command"),
					() => Icons.Create ("command", 16, "Text.Secondary"), () => manager.DispatchCommand (id, CommandSource.MainMenu), rank);
			}
		}

		static Control CreateRow (QuickSearchItem item)
		{
			if (item == null)
				return new Panel ();
			var icon = item.CreateIcon ();
			icon.VerticalAlignment = VerticalAlignment.Center;
			var title = new TextBlock { Text = item.Title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
			var detail = new TextBlock { Text = item.Detail, Classes = { "small", "tertiary" }, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness (8, 0, 0, 0) };
			var kind = new TextBlock { Text = item.Kind, Classes = { "small", "tertiary" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (8, 0, 4, 0) };
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("Auto,Auto,*,Auto"), Height = 28 };
			icon.Margin = new Thickness (4, 0, 8, 0);
			Grid.SetColumn (title, 1);
			Grid.SetColumn (detail, 2);
			Grid.SetColumn (kind, 3);
			grid.Children.Add (icon);
			grid.Children.Add (title);
			grid.Children.Add (detail);
			grid.Children.Add (kind);
			return grid;
		}
	}
}
