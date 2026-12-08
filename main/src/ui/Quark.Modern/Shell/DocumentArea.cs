//
// DocumentArea.cs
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
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Documents;
using MonoDevelop.Ide.Gui.Shell;

namespace Quark.Modern.Shell
{
	sealed class DocumentArea : DockPanel, IShellNotebook, ICommandDelegatorRouter
	{
		readonly StackPanel tabStrip = new StackPanel { Orientation = Orientation.Horizontal };
		readonly Border breadcrumbHost = new Border ();
		readonly Border contentHost = new Border ();
		readonly List<DocumentTab> tabs = new List<DocumentTab> ();
		DocumentTab current;

		public DocumentArea ()
		{
			LastChildFill = true;
			var strip = new Border {
				Height = 36,
				BorderThickness = new Thickness (0, 0, 0, 1),
				Child = new ScrollViewer {
					HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden,
					VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
					Content = tabStrip,
				},
			};
			strip.Bind (Border.BorderBrushProperty, strip.GetResourceObservable ("Brush.Border.Subtle"));
			SetDock (strip, Dock.Top);
			SetDock (breadcrumbHost, Dock.Top);
			Children.Add (strip);
			Children.Add (breadcrumbHost);
			Children.Add (contentHost);
			this.Bind (BackgroundProperty, this.GetResourceObservable ("Brush.Surface.Editor"));
		}

		public IReadOnlyList<DocumentTab> Tabs => tabs;

		public DocumentTab Current => current;

		public event EventHandler CurrentChanged;

		public event EventHandler TabsChanged;

		public DocumentTab Add (DocumentController controller, object viewCommandHandler)
		{
			var tab = new DocumentTab (this, controller, viewCommandHandler);
			tabs.Add (tab);
			tabStrip.Children.Add (tab.Header);
			TabsChanged?.Invoke (this, EventArgs.Empty);
			return tab;
		}

		public void Remove (DocumentTab tab)
		{
			var index = tabs.IndexOf (tab);
			if (index < 0)
				return;
			tabs.RemoveAt (index);
			tabStrip.Children.Remove (tab.Header);
			if (current == tab) {
				current = null;
				Select (tabs.Count == 0 ? null : tabs[Math.Min (index, tabs.Count - 1)]);
			}
			TabsChanged?.Invoke (this, EventArgs.Empty);
		}

		public void Reorder (int oldIndex, int newIndex)
		{
			if (oldIndex < 0 || oldIndex >= tabs.Count)
				return;
			var tab = tabs[oldIndex];
			tabs.RemoveAt (oldIndex);
			tabStrip.Children.RemoveAt (oldIndex);
			newIndex = Math.Clamp (newIndex, 0, tabs.Count);
			tabs.Insert (newIndex, tab);
			tabStrip.Children.Insert (newIndex, tab.Header);
		}

		public void Select (DocumentTab tab)
		{
			if (tab == current) {
				tab?.Root?.LoadAsync ().Ignore ();
				return;
			}
			current = tab;
			foreach (var t in tabs)
				t.SetActive (t == tab);
			contentHost.Child = tab?.Host;
			UpdateBreadcrumb ();
			tab?.Root?.LoadAsync ().Ignore ();
			CurrentChanged?.Invoke (this, EventArgs.Empty);
		}

		public void UpdateBreadcrumb ()
		{
			breadcrumbHost.Child = current == null ? null : Breadcrumb.Create (current);
		}

		public object GetDelegatedCommandTarget () => current?.ViewCommandHandler;

		public object GetNextCommandTarget () => Parent;
	}

	sealed class DocumentTab : IWorkbenchWindow
	{
		readonly DocumentArea area;
		readonly Border underline = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom };
		readonly TextBlock label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
		readonly Border dirtyDot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius (3), Margin = new Thickness (6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
		readonly ContentControl iconHost = new ContentControl { Width = 16, Height = 16, Margin = new Thickness (0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
		bool active;
		bool showNotification;

		public DocumentTab (DocumentArea area, DocumentController controller, object viewCommandHandler)
		{
			this.area = area;
			Controller = controller;
			ViewCommandHandler = viewCommandHandler;
			Host = new Border ();
			Header = CreateHeader ();
			controller.DocumentTitleChanged += (sender, args) => UpdateTitle ();
			controller.HasUnsavedChangesChanged += (sender, args) => UpdateTitle ();
			UpdateTitle ();
		}

		public DocumentController Controller { get; }

		public object ViewCommandHandler { get; }

		public Border Host { get; }

		public Control Header { get; }

		public ShellViewItem Root { get; private set; }

		public Document Document { get; set; }

		public string Title => Controller.DocumentTitle;

		public bool ShowNotification {
			get => showNotification;
			set {
				showNotification = value;
				UpdateTitle ();
			}
		}

		public IShellNotebook Notebook => area;

		public bool ContentVisible => area.Current == this;

		public event EventHandler CloseRequested;

		public event EventHandler<NotebookChangeEventArgs> NotebookChanged {
			add { }
			remove { }
		}

		public void SelectWindow () => area.Select (this);

		public IShellDocumentViewContent CreateViewContent () => new ShellViewContent ();

		public IShellDocumentViewContainer CreateViewContainer () => new ShellViewContainer ();

		public void SetRootView (IShellDocumentViewItem view)
		{
			if (Root is ShellViewContent oldContent)
				oldContent.PathChanged -= OnPathChanged;
			Root = view as ShellViewItem;
			Host.Child = Root;
			if (Root is ShellViewContent content)
				content.PathChanged += OnPathChanged;
			if (ContentVisible)
				Root?.LoadAsync ().Ignore ();
		}

		void OnPathChanged (object sender, EventArgs e)
		{
			if (ContentVisible)
				area.UpdateBreadcrumb ();
		}

		public void RequestClose () => CloseRequested?.Invoke (this, EventArgs.Empty);

		Border CreateHeader ()
		{
			var close = new Button {
				Classes = { "tool" },
				Width = 20,
				Height = 20,
				CornerRadius = new CornerRadius (4),
				Margin = new Thickness (8, 0, 0, 0),
				Content = Icons.Create ("close", 12),
				Focusable = false,
			};
			close.Click += (sender, args) => RequestClose ();
			var row = new StackPanel {
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness (12, 0, 8, 0),
				Children = { iconHost, label, dirtyDot, close },
			};
			var grid = new Grid { Children = { row, underline } };
			var header = new Border {
				Height = 36,
				Child = grid,
				Cursor = new Cursor (StandardCursorType.Arrow),
			};
			header.Bind (Border.BorderBrushProperty, header.GetResourceObservable ("Brush.Border.Subtle"));
			header.BorderThickness = new Thickness (0, 0, 1, 0);
			dirtyDot.Bind (Border.BackgroundProperty, dirtyDot.GetResourceObservable ("Brush.Text.Secondary"));
			underline.Bind (Border.BackgroundProperty, underline.GetResourceObservable ("Brush.Accent.Base"));
			header.PointerPressed += (sender, e) => {
				var point = e.GetCurrentPoint (header);
				if (point.Properties.IsMiddleButtonPressed)
					RequestClose ();
				else if (point.Properties.IsLeftButtonPressed)
					SelectWindow ();
			};
			header.PointerEntered += (sender, e) => UpdateBackground (header, true);
			header.PointerExited += (sender, e) => UpdateBackground (header, false);
			close.Opacity = 0.9;
			SetActive (false, header);
			return header;
		}

		void UpdateBackground (Border header, bool hover)
		{
			var key = active ? "Brush.Surface.Editor" : hover ? "Brush.Surface.Hover" : null;
			if (key == null)
				header.Background = Brushes.Transparent;
			else
				header.Bind (Border.BackgroundProperty, header.GetResourceObservable (key));
		}

		public void SetActive (bool value) => SetActive (value, (Border)Header);

		void SetActive (bool value, Border header)
		{
			active = value;
			underline.IsVisible = value;
			label.Bind (TextBlock.ForegroundProperty, label.GetResourceObservable (value ? "Brush.Text.Primary" : "Brush.Text.Secondary"));
			UpdateBackground (header, false);
		}

		void UpdateTitle ()
		{
			label.Text = Controller.DocumentTitle;
			dirtyDot.IsVisible = Controller.HasUnsavedChanges;
			iconHost.Content = Icons.ForFile (Controller.DocumentTitle);
		}
	}

	static class Breadcrumb
	{
		static readonly Regex markup = new Regex ("<[^>]+>");

		public static Control Create (DocumentTab tab)
		{
			if (tab.Root is not ShellViewContent content || content.PathedDocument?.CurrentPath == null || content.PathedDocument.CurrentPath.Length == 0)
				return FileBreadcrumb (tab);
			var items = content.PathedDocument.CurrentPath.Select (entry => (System.Net.WebUtility.HtmlDecode (markup.Replace (entry.Markup ?? "", "")), "type"));
			return Build (items);
		}

		static Control FileBreadcrumb (DocumentTab tab)
		{
			if (tab.Controller is not FileDocumentController fileController || fileController.FilePath.IsNullOrEmpty)
				return null;
			var parts = new List<(string, string)> ();
			var file = fileController.FilePath;
			var project = fileController.Owner as MonoDevelop.Projects.Project;
			if (project != null) {
				parts.Add ((project.Name, "folder"));
				var relative = file.ToRelative (project.BaseDirectory).ToString ();
				var segments = relative.Split (System.IO.Path.DirectorySeparatorChar);
				for (var i = 0; i < segments.Length - 1; i++)
					parts.Add ((segments[i], "folder"));
			}
			var symbols = (tab.Controller as Quark.Modern.Editor.ModernTextEditorController)?.Editor?.SymbolPath.Where (s => s.Icon != "namespace").ToList ();
			if (symbols != null && symbols.Count > 0)
				parts.AddRange (symbols.Select (s => (s.Text, s.Icon)));
			else
				parts.Add ((file.FileName, "file"));
			return Build (parts);
		}

		public static Control Build (IEnumerable<(string Text, string Icon)> items)
		{
			var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness (12, 0), VerticalAlignment = VerticalAlignment.Center };
			var first = true;
			foreach (var (text, icon) in items) {
				if (!first)
					panel.Children.Add (WithColor (Icons.Create ("chevron-right", 12), "Brush.Text.Tertiary", new Thickness (6, 0)));
				first = false;
				var itemIcon = icon == "file" ? Icons.ForFile (text) : Icons.Create (icon, 16, icon == "type" ? "Syntax.Type" : "Text.Secondary");
				itemIcon.Margin = new Thickness (0, 0, 6, 0);
				var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { itemIcon, new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } } };
				var hover = new Border { Padding = new Thickness (4, 2), CornerRadius = new CornerRadius (4), Child = row };
				hover.PointerEntered += (s, e) => hover.Bind (Border.BackgroundProperty, hover.GetResourceObservable ("Brush.Surface.Hover"));
				hover.PointerExited += (s, e) => hover.Background = Brushes.Transparent;
				row.Children[1].Bind (TextBlock.ForegroundProperty, row.GetResourceObservable ("Brush.Text.Secondary"));
				panel.Children.Add (hover);
			}
			var border = new Border { Height = 32, Child = panel, BorderThickness = new Thickness (0, 0, 0, 1) };
			border.Bind (Border.BorderBrushProperty, border.GetResourceObservable ("Brush.Border.Subtle"));
			return border;
		}

		static Control WithColor (Control control, string brush, Thickness margin)
		{
			control.Margin = margin;
			control.Bind (TextBlock.ForegroundProperty, control.GetResourceObservable (brush));
			return control;
		}
	}
}
