//
// StartPage.cs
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
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.Desktop;

namespace Quark.Modern.Shell
{
	sealed class StartPage : ScrollViewer
	{
		readonly StackPanel recent = new StackPanel { Spacing = 2 };
		readonly TextBlock emptyRecent;

		public StartPage ()
		{
			HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
			this.Bind (BackgroundProperty, this.GetResourceObservable ("Brush.Surface.Editor"));

			var logo = Icons.Logo ();
			logo.Width = 40;
			logo.Height = 40;
			var heading = new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = 14,
				Children = {
					logo,
					new StackPanel {
						VerticalAlignment = VerticalAlignment.Center,
						Children = {
							new TextBlock { Text = ProductName.Display, FontSize = 24, FontWeight = FontWeight.SemiBold },
							Secondary (GettextCatalog.GetString ("Open a solution or a folder to start working.")),
						},
					},
				},
			};

			var actions = new StackPanel {
				Spacing = 8,
				Children = {
					SectionTitle (GettextCatalog.GetString ("Get started")),
					Action ("folder-open", GettextCatalog.GetString ("Open a solution or project"), GettextCatalog.GetString ("Browse for a .sln, .slnx or project file"), FileCommands.OpenFile),
					Action ("folder", GettextCatalog.GetString ("Open a folder"), GettextCatalog.GetString ("Open the solution found in a folder"), FileCommands.OpenFolder),
					Action ("file-new", GettextCatalog.GetString ("New project"), GettextCatalog.GetString ("Create a project from a template"), FileCommands.NewProject),
				},
			};

			emptyRecent = Secondary (GettextCatalog.GetString ("Solutions you open will be listed here."));
			var recentSection = new StackPanel {
				Spacing = 8,
				Children = { SectionTitle (GettextCatalog.GetString ("Recent")), recent, emptyRecent },
			};

			var columns = new Grid {
				ColumnDefinitions = new ColumnDefinitions ("*,32,320"),
				Margin = new Thickness (0, 32, 0, 0),
			};
			columns.Children.Add (recentSection);
			Grid.SetColumn (actions, 2);
			columns.Children.Add (actions);

			Content = new StackPanel {
				MaxWidth = 960,
				Margin = new Thickness (48, 56),
				HorizontalAlignment = HorizontalAlignment.Stretch,
				Children = { heading, columns },
			};

			IdeServices.DesktopService.RecentFiles.Changed += OnRecentChanged;
			DetachedFromVisualTree += (sender, args) => IdeServices.DesktopService.RecentFiles.Changed -= OnRecentChanged;
			FillRecent ();
		}

		void OnRecentChanged (object sender, EventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post (FillRecent);

		void FillRecent ()
		{
			recent.Children.Clear ();
			var projects = IdeServices.DesktopService.RecentFiles.GetProjects ().Take (12).ToList ();
			foreach (var project in projects)
				recent.Children.Add (RecentItem (project));
			emptyRecent.IsVisible = projects.Count == 0;
		}

		static TextBlock SectionTitle (string text) => new TextBlock {
			Text = text,
			Classes = { "strong" },
			Margin = new Thickness (0, 0, 0, 4),
		};

		static TextBlock Secondary (string text)
		{
			var block = new TextBlock { Text = text, Classes = { "secondary" }, TextWrapping = TextWrapping.Wrap };
			return block;
		}

		static Button Action (string icon, string title, string description, object commandId)
		{
			var iconControl = Icons.Create (icon, 20, "Accent.Base");
			iconControl.VerticalAlignment = VerticalAlignment.Center;
			var text = new StackPanel {
				Spacing = 2,
				Children = {
					new TextBlock { Text = title, Classes = { "strong" } },
					new TextBlock { Text = description, Classes = { "small", "secondary" }, TextWrapping = TextWrapping.Wrap },
				},
			};
			var row = new Grid { ColumnDefinitions = new ColumnDefinitions ("Auto,*") };
			row.Children.Add (iconControl);
			Grid.SetColumn (text, 1);
			text.Margin = new Thickness (12, 0, 0, 0);
			row.Children.Add (text);
			var button = new Button {
				Content = row,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				Padding = new Thickness (14, 12),
				Focusable = true,
			};
			button.Click += (sender, args) => IdeApp.CommandService.DispatchCommand (commandId, CommandSource.WelcomePage);
			return button;
		}

		static Border RecentItem (RecentFile file)
		{
			var name = string.IsNullOrEmpty (file.DisplayName) ? Path.GetFileNameWithoutExtension (file.FileName) : file.DisplayName;
			var icon = Icons.Create ("solution", 16, "Accent.Base");
			icon.VerticalAlignment = VerticalAlignment.Center;
			var path = new TextBlock {
				Text = Path.GetDirectoryName (file.FileName),
				Classes = { "small", "tertiary" },
				TextTrimming = TextTrimming.PathSegmentEllipsis,
			};
			var text = new StackPanel {
				Margin = new Thickness (10, 0, 0, 0),
				Children = { new TextBlock { Text = name }, path },
			};
			var when = new TextBlock {
				Text = file.TimeStamp.ToShortDateString (),
				Classes = { "small", "tertiary" },
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness (12, 0, 0, 0),
			};
			var row = new Grid { ColumnDefinitions = new ColumnDefinitions ("Auto,*,Auto") };
			row.Children.Add (icon);
			Grid.SetColumn (text, 1);
			row.Children.Add (text);
			Grid.SetColumn (when, 2);
			row.Children.Add (when);
			var item = new Border {
				Child = row,
				Padding = new Thickness (10, 8),
				CornerRadius = new CornerRadius (6),
				Background = Brushes.Transparent,
				Cursor = new Cursor (StandardCursorType.Hand),
			};
			ToolTip.SetTip (item, file.FileName);
			item.PointerEntered += (sender, e) => item.Bind (Border.BackgroundProperty, item.GetResourceObservable ("Brush.Surface.Hover"));
			item.PointerExited += (sender, e) => item.Background = Brushes.Transparent;
			item.PointerReleased += (sender, e) => {
				if (e.InitialPressMouseButton == MouseButton.Left)
					IdeApp.Workspace.OpenWorkspaceItem (file.FileName).Ignore ();
			};
			return item;
		}
	}
}
