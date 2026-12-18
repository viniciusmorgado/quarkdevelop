//
// MainToolbar.cs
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
using Avalonia.Layout;
using Avalonia.Media;
using Mono.Addins;
using MonoDevelop.Components.Commands;
using MonoDevelop.Components.Commands.ExtensionNodes;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Projects;
using Quark.Modern.Styling;

namespace Quark.Modern.Shell
{
	sealed class MainToolbar : ICommandBar
	{
		const string DebugCommand = "MonoDevelop.Debugger.DebugCommands.Debug";
		const string CommandBarsPath = "/MonoDevelop/Ide/CommandBar";

		readonly List<(Control Control, object CommandId)> commandControls = new List<(Control, object)> ();
		readonly ComboBox configurations = new ComboBox { MinWidth = 96, Margin = new Thickness (4, 0) };
		readonly ComboBox targets = new ComboBox { MinWidth = 96, Margin = new Thickness (4, 0) };
		readonly ContentControl themeIcon = new ContentControl ();
		readonly StackPanel commandBars = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		readonly Dictionary<string, Control> visibleBars = new Dictionary<string, Control> ();
		bool updatingSelectors;
		bool enabled = true;

		public MainToolbar (ModernWorkbench workbench)
		{
			Workbench = workbench;
			var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (8, 0, 0, 0) };
			left.Children.Add (SplitButton ("file-new", FileCommands.NewFile, GettextCatalog.GetString ("New"), FileCommands.NewFile, FileCommands.NewProject));
			left.Children.Add (SplitButton ("folder-open", FileCommands.OpenFile, GettextCatalog.GetString ("Open"), FileCommands.OpenFile, FileCommands.OpenFolder));
			left.Children.Add (CommandButton ("save", FileCommands.Save, GettextCatalog.GetString ("Save")));
			left.Children.Add (Separator ());
			left.Children.Add (CommandButton ("undo", EditCommands.Undo, GettextCatalog.GetString ("Undo")));
			left.Children.Add (CommandButton ("redo", EditCommands.Redo, GettextCatalog.GetString ("Redo")));
			left.Children.Add (Separator ());
			left.Children.Add (CommandButton ("build", ProjectCommands.BuildSolution, GettextCatalog.GetString ("Build")));
			left.Children.Add (CommandButton ("rebuild", ProjectCommands.RebuildSolution, GettextCatalog.GetString ("Rebuild")));
			left.Children.Add (CommandButton ("clean", ProjectCommands.CleanSolution, GettextCatalog.GetString ("Clean")));
			left.Children.Add (Separator ());
			left.Children.Add (SplitButton ("run", ProjectCommands.Run, GettextCatalog.GetString ("Run"), ProjectCommands.Run, DebugCommand, RunWithMenu (), Command.Separator, ProjectCommands.BuildSolution, ProjectCommands.Stop));
			left.Children.Add (CommandButton ("debug", DebugCommand, GettextCatalog.GetString ("Debug")));
			left.Children.Add (configurations);
			left.Children.Add (targets);
			left.Children.Add (CommandButton ("stop", ProjectCommands.Stop, GettextCatalog.GetString ("Stop")));
			left.Children.Add (commandBars);

			var rightPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (0, 0, 8, 0), Spacing = 2 };
			rightPanel.Children.Add (DockToggle ("panel-left", DockSide.Left, GettextCatalog.GetString ("Solution Explorer")));
			rightPanel.Children.Add (DockToggle ("panel-bottom", DockSide.Bottom, GettextCatalog.GetString ("Bottom dock")));
			rightPanel.Children.Add (DockToggle ("panel-right", DockSide.Right, GettextCatalog.GetString ("Right dock")));
			rightPanel.Children.Add (Separator ());
			var theme = new Button { Classes = { "tool" }, Content = themeIcon, Focusable = false };
			ToolTip.SetTip (theme, GettextCatalog.GetString ("Switch theme"));
			theme.Click += (sender, args) => ModernTheme.Toggle ();
			rightPanel.Children.Add (theme);
			Search = new SearchBox (GettextCatalog.GetString ("Search (Ctrl+K)"));
			Search.Root.Width = 400;
			Search.Root.Margin = new Thickness (8, 0, 0, 0);
			rightPanel.Children.Add (Search.Root);

			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto") };
			grid.Children.Add (left);
			Grid.SetColumn (rightPanel, 1);
			grid.Children.Add (rightPanel);
			Root = new Border { Height = 44, Child = grid, BorderThickness = new Thickness (0, 0, 0, 1) };
			Root.Bind (Border.BorderBrushProperty, Root.GetResourceObservable ("Brush.Border.Subtle"));

			configurations.SelectionChanged += (sender, args) => OnConfigurationSelected ();
			ModernTheme.Changed += (sender, args) => UpdateThemeIcon ();
			UpdateThemeIcon ();
			IdeApp.Workspace.ConfigurationsChanged += (sender, args) => UpdateSelectors ();
			IdeApp.Workspace.ActiveConfigurationChanged += (sender, args) => UpdateSelectors ();
			IdeApp.Workspace.SolutionLoaded += (sender, args) => UpdateSelectors ();
			IdeApp.Workspace.SolutionUnloaded += (sender, args) => UpdateSelectors ();
			IdeApp.ProjectOperations.CurrentSelectedSolutionChanged += (sender, args) => UpdateSelectors ();
			UpdateSelectors ();
		}

		public ModernWorkbench Workbench { get; }

		public Border Root { get; }

		public SearchBox Search { get; }

		void UpdateThemeIcon () => themeIcon.Content = Icons.Create (ModernTheme.IsDark ? "sun" : "moon", 18);

		Button CommandButton (string icon, object commandId, string tooltip)
		{
			var button = new Button { Classes = { "tool" }, Content = Icons.Create (icon, 18, IconColor (icon)), Focusable = false };
			if (IconColor (icon) != null) {
				button.PropertyChanged += (sender, args) => {
					if (args.Property == Avalonia.Input.InputElement.IsEnabledProperty)
						button.Content = Icons.Create (icon, 18, button.IsEnabled ? IconColor (icon) : null);
				};
			}
			ToolTip.SetTip (button, Tooltip (tooltip, commandId));
			button.Click += (sender, args) => IdeApp.CommandService.DispatchCommand (commandId, CommandSource.MainToolbar);
			commandControls.Add ((button, commandId));
			return button;
		}

		static string IconColor (string icon) => icon switch {
			"run" => "State.Success",
			"stop" => "State.Error",
			_ => null,
		};

		static string Tooltip (string text, object commandId)
		{
			var shortcut = CommandMenus.ShortcutLabel (commandId);
			return string.IsNullOrEmpty (shortcut) ? text : $"{text} ({shortcut})";
		}

		StackPanel SplitButton (string icon, object commandId, string tooltip, params object[] menuCommands)
		{
			var main = CommandButton (icon, commandId, tooltip);
			main.Width = 26;
			main.CornerRadius = new CornerRadius (6, 0, 0, 6);
			var arrow = new Button {
				Classes = { "tool" },
				Width = 16,
				CornerRadius = new CornerRadius (0, 6, 6, 0),
				Content = Icons.Create ("chevron-down", 12),
				Focusable = false,
			};
			arrow.Click += (sender, args) => {
				var set = new CommandEntrySet ();
				foreach (var item in menuCommands) {
					if (item is CommandEntry entry)
						set.Add (entry);
					else
						set.AddItem (item);
				}
				CommandMenus.ShowContextMenu (IdeApp.CommandService, arrow, default, set, CommandMenus.CommandTarget);
			};
			return new StackPanel { Orientation = Orientation.Horizontal, Children = { main, arrow } };
		}

		static CommandEntrySet RunWithMenu ()
		{
			var runWith = new CommandEntrySet (GettextCatalog.GetString ("Run With"), null);
			runWith.AddItem (ProjectCommands.RunWithList);
			return runWith;
		}

		ToggleButton DockToggle (string icon, DockSide side, string tooltip)
		{
			var toggle = new ToggleButton { Classes = { "tool" }, Content = Icons.Create (icon, 18), IsChecked = true, Focusable = false };
			ToolTip.SetTip (toggle, tooltip);
			toggle.IsCheckedChanged += (sender, args) => Workbench.SetDockVisible (side, toggle.IsChecked == true);
			Workbench.DockVisibilityChanged += (sender, changed) => {
				if (changed == side)
					toggle.IsChecked = Workbench.IsDockVisible (side);
			};
			return toggle;
		}

		static Border Separator ()
		{
			var line = new Border { Width = 1, Height = 20, Margin = new Thickness (6, 0), VerticalAlignment = VerticalAlignment.Center };
			line.Bind (Border.BackgroundProperty, line.GetResourceObservable ("Brush.Border.Subtle"));
			return line;
		}

		void UpdateSelectors ()
		{
			updatingSelectors = true;
			try {
				IReadOnlyList<string> configs = IdeApp.Workspace.IsOpen ? IdeApp.Workspace.GetConfigurations () : Array.Empty<string> ();
				configurations.ItemsSource = configs.Select (c => c.Split ('|')[0]).Distinct ().ToList ();
				configurations.SelectedItem = (IdeApp.Workspace.ActiveConfigurationId ?? "").Split ('|')[0];
				configurations.IsEnabled = configs.Count > 0;
				var project = IdeApp.ProjectOperations.CurrentSelectedSolution?.StartupItem as DotNetProject;
				var frameworks = project == null ? new List<string> () : TargetFrameworks (project);
				targets.ItemsSource = frameworks;
				targets.SelectedIndex = frameworks.Count > 0 ? 0 : -1;
				targets.IsEnabled = frameworks.Count > 1;
				Workbench.StatusBarView.SetConfiguration (configurations.SelectedItem as string);
			} finally {
				updatingSelectors = false;
			}
		}

		static List<string> TargetFrameworks (DotNetProject project)
		{
			var monikers = project.TargetFrameworkMonikers;
			if (monikers != null && monikers.Any ())
				return monikers.Select (m => m.ShortName).Distinct ().ToList ();
			return new List<string> { project.TargetFramework.Id.ShortName };
		}

		void OnConfigurationSelected ()
		{
			if (updatingSelectors || configurations.SelectedItem is not string name)
				return;
			var match = IdeApp.Workspace.GetConfigurations ().FirstOrDefault (c => c.Split ('|')[0] == name);
			if (match != null)
				IdeApp.Workspace.ActiveConfigurationId = match;
			Workbench.StatusBarView.SetConfiguration (name);
		}

		public bool IsCommandBarVisible (string barId) => visibleBars.ContainsKey (barId);

		public IEnumerable<object> CommandBarCommands (string barId) =>
			visibleBars.TryGetValue (barId, out var bar) ? commandControls.Where (c => c.Control.Parent == bar).Select (c => c.CommandId) : Enumerable.Empty<object> ();

		public void ShowCommandBar (string barId)
		{
			if (visibleBars.ContainsKey (barId))
				return;
			var codon = AddinManager.GetExtensionNodes<ItemSetCodon> (CommandBarsPath).FirstOrDefault (n => n.Id == barId);
			if (codon == null)
				return;
			var bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			bar.Children.Add (Separator ());
			foreach (var item in codon.GetChildNodes ().OfType<CommandItemCodon> ()) {
				var command = IdeApp.CommandService.GetCommand (item.Id);
				if (command == null)
					continue;
				bar.Children.Add (CommandButton (CommandBarIcon (command.Icon), item.Id, command.Text.Replace ("_", "")));
			}
			visibleBars[barId] = bar;
			commandBars.Children.Add (bar);
			Update (CommandMenus.CommandTarget);
		}

		public void HideCommandBar (string barId)
		{
			if (!visibleBars.Remove (barId, out var bar))
				return;
			commandControls.RemoveAll (c => c.Control.Parent == bar);
			commandBars.Children.Remove (bar);
		}

		static string CommandBarIcon (MonoDevelop.Core.IconId icon) => icon.Name switch {
			"md-continue-debug" => "continue",
			"md-pause-debug" => "pause",
			"md-step-over-debug" => "step-over",
			"md-step-into-debug" => "step-into",
			"md-step-out-debug" => "step-out",
			_ => "dot",
		};

		public void Update (object activeTarget)
		{
			if (!enabled)
				return;
			var route = new CommandTargetRoute (activeTarget);
			foreach (var (control, commandId) in commandControls) {
				try {
					var info = IdeApp.CommandService.GetCommandInfo (commandId, route);
					control.IsEnabled = info.Enabled && info.Visible && !(info.Command == null);
				} catch (Exception) {
					control.IsEnabled = false;
				}
			}
		}

		public void SetEnabled (bool value)
		{
			enabled = value;
			foreach (var (control, _) in commandControls)
				control.IsEnabled = value && control.IsEnabled;
		}
	}

	sealed class SearchBox
	{
		public SearchBox (string watermark)
		{
			var icon = new ContentControl { Content = Icons.Create ("search", 16), Margin = new Thickness (8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
			Text = new TextBox {
				Classes = { "search" },
				PlaceholderText = watermark,
				InnerLeftContent = icon,
			};
			icon.Bind (TextBlock.ForegroundProperty, Text.GetResourceObservable ("Brush.Text.Tertiary"));
			Quick = new QuickSearch (Text);
			Root = new Panel { Children = { Text, Quick.Popup } };
		}

		public TextBox Text { get; }

		public QuickSearch Quick { get; }

		public Control Root { get; }
	}
}
