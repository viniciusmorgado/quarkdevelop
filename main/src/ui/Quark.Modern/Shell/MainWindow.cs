//
// MainWindow.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using MonoDevelop.Core;
using MonoDevelop.Ide;

namespace Quark.Modern.Shell
{
	sealed class MainWindow : Window
	{
		const double ResizeBorder = 6;
		static readonly Uri AppIcon = new Uri ("avares://Quark.Modern/Assets/Icons/quarkdevelop-256.png");
		readonly Grid root = new Grid ();
		readonly Border titleBar;
		readonly Border frame;
		readonly ContentControl menuHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
		readonly ContentControl maximizeIcon = new ContentControl ();

		public MainWindow ()
		{
			Title = BrandingService.ApplicationLongName;
			Width = 1440;
			Height = 900;
			MinWidth = 800;
			MinHeight = 520;
			WindowStartupLocation = WindowStartupLocation.CenterScreen;
			Icon = new WindowIcon (AssetLoader.Open (AppIcon));
			WindowDecorations = WindowDecorations.None;
			TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
			Classes.Add ("frameless");
			root.RowDefinitions = new RowDefinitions ("44,Auto,*,Auto");
			titleBar = CreateTitleBar ();
			root.Children.Add (titleBar);
			frame = new Border { Child = root, Classes = { "window-frame" } };
			Content = frame;
			AddResizeEdges ();
			PropertyChanged += (sender, args) => {
				if (args.Property == WindowStateProperty)
					UpdateWindowState ();
			};
			UpdateWindowState ();
		}

		public void SetMenu (Control menu) => menuHost.Content = menu;

		public void SetToolbar (Control toolbar) => SetRow (toolbar, 1);

		public void SetBody (Control body) => SetRow (body, 2);

		public void SetStatusBar (Control statusBar) => SetRow (statusBar, 3);

		void SetRow (Control control, int row)
		{
			for (var i = root.Children.Count - 1; i >= 0; i--) {
				if (Grid.GetRow (root.Children[i]) == row && root.Children[i] != titleBar && root.Children[i] is not ResizeEdge)
					root.Children.RemoveAt (i);
			}
			if (control == null)
				return;
			Grid.SetRow (control, row);
			root.Children.Insert (0, control);
		}

		Border CreateTitleBar ()
		{
			var brand = new StackPanel {
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness (14, 0, 12, 0),
				Spacing = 10,
				Children = {
					Icons.Logo (),
					new TextBlock { Text = ProductName.Display, Classes = { "title" }, VerticalAlignment = VerticalAlignment.Center },
				},
			};
			var minimize = CaptionButton ("minimize", () => WindowState = WindowState.Minimized);
			var maximize = new Button { Classes = { "caption" }, Content = maximizeIcon, Focusable = false };
			maximize.Click += (sender, args) => ToggleMaximize ();
			var close = CaptionButton ("close", Close);
			close.Classes.Add ("close");
			var captions = new StackPanel { Orientation = Orientation.Horizontal, Children = { minimize, maximize, close } };
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("Auto,Auto,*,Auto") };
			grid.Children.Add (brand);
			Grid.SetColumn (menuHost, 1);
			grid.Children.Add (menuHost);
			var drag = new Border { Background = Brushes.Transparent };
			Grid.SetColumn (drag, 2);
			grid.Children.Add (drag);
			Grid.SetColumn (captions, 3);
			grid.Children.Add (captions);
			var bar = new Border { Child = grid, Background = Brushes.Transparent };
			foreach (var handle in new Control[] { brand, drag }) {
				handle.PointerPressed += (sender, e) => {
					if (!e.GetCurrentPoint (this).Properties.IsLeftButtonPressed)
						return;
					if (e.ClickCount == 2)
						ToggleMaximize ();
					else
						BeginMoveDrag (e);
				};
			}
			return bar;
		}

		static Button CaptionButton (string icon, Action action)
		{
			var button = new Button { Classes = { "caption" }, Content = Icons.Create (icon, 16), Focusable = false };
			button.Click += (sender, args) => action ();
			return button;
		}

		void ToggleMaximize () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

		internal Border Frame => frame;

		void UpdateWindowState ()
		{
			maximizeIcon.Content = Icons.Create (WindowState == WindowState.Maximized ? "restore" : "maximize", 14);
			frame.Classes.Set ("rounded", WindowState == WindowState.Normal);
		}

		void AddResizeEdges ()
		{
			Add (WindowEdge.West, HorizontalAlignment.Left, VerticalAlignment.Stretch, ResizeBorder, double.NaN, StandardCursorType.LeftSide);
			Add (WindowEdge.East, HorizontalAlignment.Right, VerticalAlignment.Stretch, ResizeBorder, double.NaN, StandardCursorType.RightSide);
			Add (WindowEdge.North, HorizontalAlignment.Stretch, VerticalAlignment.Top, double.NaN, ResizeBorder / 2, StandardCursorType.TopSide);
			Add (WindowEdge.South, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, ResizeBorder, StandardCursorType.BottomSide);
			Add (WindowEdge.NorthWest, HorizontalAlignment.Left, VerticalAlignment.Top, ResizeBorder * 2, ResizeBorder, StandardCursorType.TopLeftCorner);
			Add (WindowEdge.NorthEast, HorizontalAlignment.Right, VerticalAlignment.Top, ResizeBorder * 2, ResizeBorder, StandardCursorType.TopRightCorner);
			Add (WindowEdge.SouthWest, HorizontalAlignment.Left, VerticalAlignment.Bottom, ResizeBorder * 2, ResizeBorder * 2, StandardCursorType.BottomLeftCorner);
			Add (WindowEdge.SouthEast, HorizontalAlignment.Right, VerticalAlignment.Bottom, ResizeBorder * 2, ResizeBorder * 2, StandardCursorType.BottomRightCorner);
		}

		void Add (WindowEdge edge, HorizontalAlignment horizontal, VerticalAlignment vertical, double width, double height, StandardCursorType cursor)
		{
			var handle = new ResizeEdge {
				HorizontalAlignment = horizontal,
				VerticalAlignment = vertical,
				Width = width,
				Height = height,
				Background = Brushes.Transparent,
				Cursor = new Cursor (cursor),
				ZIndex = 100,
			};
			Grid.SetRowSpan (handle, 4);
			handle.PointerPressed += (sender, e) => {
				if (WindowState == WindowState.Normal && e.GetCurrentPoint (this).Properties.IsLeftButtonPressed)
					BeginResizeDrag (edge, e);
			};
			root.Children.Add (handle);
		}

		sealed class ResizeEdge : Border
		{
		}
	}
}
