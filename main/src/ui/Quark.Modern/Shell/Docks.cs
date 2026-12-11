//
// Docks.cs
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
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Components.Commands;
using MonoDevelop.Components.Docking;
using MonoDevelop.Core;
using MonoDevelop.Ide.Codons;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Hosting;

namespace Quark.Modern.Shell
{
	enum DockSide
	{
		Left,
		Right,
		Bottom,
	}

	sealed class DockFrame : Border
	{
		readonly StackPanel tabStrip = new StackPanel { Orientation = Orientation.Horizontal };
		readonly Border contentHost = new Border ();
		readonly List<PadWindow> pads = new List<PadWindow> ();
		readonly Border header;
		readonly Button collapse;
		PadWindow current;

		public DockFrame (DockSide side)
		{
			Side = side;
			CornerRadius = new CornerRadius (6);
			BorderThickness = new Thickness (1);
			ClipToBounds = true;
			this.Bind (BackgroundProperty, this.GetResourceObservable ("Brush.Surface.Dock"));
			this.Bind (BorderBrushProperty, this.GetResourceObservable ("Brush.Border.Subtle"));

			collapse = new Button {
				Classes = { "tool", "dock" },
				Content = Icons.Create (side == DockSide.Left ? "chevrons-left" : side == DockSide.Right ? "chevrons-right" : "chevrons-down", 16),
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness (0, 0, 6, 0),
				Focusable = false,
			};
			ToolTip.SetTip (collapse, GettextCatalog.GetString ("Hide"));
			collapse.Click += (sender, args) => CollapseRequested?.Invoke (this, EventArgs.Empty);
			var headerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto") };
			headerGrid.Children.Add (tabStrip);
			Grid.SetColumn (collapse, 1);
			headerGrid.Children.Add (collapse);
			header = new Border { Height = 36, Child = headerGrid, BorderThickness = new Thickness (0, 0, 0, 1) };
			header.Bind (BorderBrushProperty, header.GetResourceObservable ("Brush.Border.Subtle"));
			var layout = new DockPanel { LastChildFill = true };
			DockPanel.SetDock (header, Dock.Top);
			layout.Children.Add (header);
			layout.Children.Add (contentHost);
			Child = layout;
		}

		public DockSide Side { get; }

		public IReadOnlyList<PadWindow> Pads => pads;

		public PadWindow Current => current;

		public event EventHandler CollapseRequested;

		public event EventHandler VisibilityChanged;

		public void Add (PadWindow pad)
		{
			if (pads.Contains (pad))
				return;
			pads.Add (pad);
			pad.Frame = this;
			tabStrip.Children.Add (pad.Tab);
			UpdateHeaderStyle ();
			if (current == null)
				Select (pad);
			VisibilityChanged?.Invoke (this, EventArgs.Empty);
		}

		public void Remove (PadWindow pad)
		{
			if (!pads.Remove (pad))
				return;
			tabStrip.Children.Remove (pad.Tab);
			if (current == pad) {
				current = null;
				contentHost.Child = null;
				pad.RaiseContentHidden ();
				if (pads.Count > 0)
					Select (pads[0]);
			}
			UpdateHeaderStyle ();
			VisibilityChanged?.Invoke (this, EventArgs.Empty);
		}

		public void Select (PadWindow pad)
		{
			if (pad == current) {
				pad?.EnsureContent ();
				return;
			}
			var previous = current;
			current = pad;
			foreach (var p in pads)
				p.SetActive (p == pad, pads.Count == 1);
			contentHost.Child = pad?.EnsureContent ();
			previous?.RaiseContentHidden ();
			pad?.RaiseContentShown ();
		}

		void UpdateHeaderStyle ()
		{
			foreach (var p in pads)
				p.SetActive (p == current, pads.Count == 1);
		}
	}

	sealed class PadContentHost : Border, ICommandDelegatorRouter
	{
		public PadContentHost (PadWindow window)
		{
			Window = window;
		}

		public PadWindow Window { get; }

		public object GetDelegatedCommandTarget () => Window.Content;

		public object GetNextCommandTarget () => Parent;
	}

	sealed class PadWindow : IPadWindow
	{
		readonly TextBlock label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
		readonly ContentControl iconHost = new ContentControl { Width = 16, Height = 16, Margin = new Thickness (0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
		readonly Border underline = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom };
		readonly PadContentHost host;
		string title;
		IconId icon;
		bool visible;
		bool active;
		bool single;

		public PadWindow (PadCodon codon)
		{
			Codon = codon;
			title = codon.Label;
			icon = codon.Icon;
			host = new PadContentHost (this);
			Tab = CreateTab ();
			UpdateLabel ();
		}

		public PadCodon Codon { get; }

		public DockFrame Frame { get; set; }

		public Border Tab { get; }

		public string Id => Codon.PadId;

		public string Title {
			get => title;
			set {
				title = value;
				UpdateLabel ();
			}
		}

		public IconId Icon {
			get => icon;
			set => icon = value;
		}

		public bool Visible {
			get => visible;
			set {
				if (visible == value)
					return;
				visible = value;
				VisibleChanged?.Invoke (this, EventArgs.Empty);
				if (value)
					PadShown?.Invoke (this, new VisibilityChangeEventArgs { SwitchingLayout = false });
				else
					PadHidden?.Invoke (this, new VisibilityChangeEventArgs { SwitchingLayout = false });
			}
		}

		public event EventHandler VisibleChanged;

		public bool AutoHide { get; set; }

		public bool ContentVisible => Visible && Frame?.Current == this && Frame.IsEffectivelyVisible;

		public bool Sticky { get; set; }

		public bool IsWorking { get; set; }

		public bool HasErrors { get; set; }

		public bool HasNewData { get; set; }

		public bool HasFocus => host.IsKeyboardFocusWithin;

		public PadContent Content {
			get {
				EnsureContent ();
				return Codon.Initialized ? Codon.PadContent : null;
			}
		}

		public event EventHandler<VisibilityChangeEventArgs> PadShown;

		public event EventHandler<VisibilityChangeEventArgs> PadHidden;

		public event EventHandler PadContentShown;

		public event EventHandler PadContentHidden;

		public event EventHandler PadDestroyed;

		public event EventHandler ActivationRequested;

		public void Activate (bool giveFocus)
		{
			Visible = true;
			ActivationRequested?.Invoke (this, EventArgs.Empty);
			Frame?.Select (this);
			if (giveFocus)
				Avalonia.Threading.Dispatcher.UIThread.Post (() => FocusContent ());
		}

		void FocusContent ()
		{
			if (host.Child is InputElement element && !element.IsKeyboardFocusWithin)
				element.Focus ();
		}

		public Control EnsureContent ()
		{
			if (host.Child != null)
				return host;
			try {
				var content = Codon.InitializePadContent (this);
				host.Child = content.Control.ToAvalonia ();
			} catch (Exception ex) {
				LoggingService.LogError ("Could not create the pad " + Id, ex);
				host.Child = new TextBlock {
					Text = GettextCatalog.GetString ("{0} is not available in Quark Modern yet.", Codon.Label),
					Margin = new Thickness (16),
					TextWrapping = TextWrapping.Wrap,
					Classes = { "secondary" },
				};
			}
			return host;
		}

		public void RaiseContentShown () => PadContentShown?.Invoke (this, EventArgs.Empty);

		public void RaiseContentHidden () => PadContentHidden?.Invoke (this, EventArgs.Empty);

		public void Destroy () => PadDestroyed?.Invoke (this, EventArgs.Empty);

		Border CreateTab ()
		{
			var row = new StackPanel {
				Orientation = Orientation.Horizontal,
				Margin = new Thickness (12, 0),
				VerticalAlignment = VerticalAlignment.Center,
				Children = { iconHost, label },
			};
			var tab = new Border {
				Height = 36,
				Child = new Grid { Children = { row, underline } },
			};
			underline.Bind (Border.BackgroundProperty, underline.GetResourceObservable ("Brush.Accent.Base"));
			tab.PointerPressed += (sender, e) => {
				if (e.GetCurrentPoint (tab).Properties.IsLeftButtonPressed)
					Activate (false);
			};
			tab.PointerEntered += (sender, e) => UpdateBackground (true);
			tab.PointerExited += (sender, e) => UpdateBackground (false);
			return tab;
		}

		public void SetActive (bool value, bool singlePad)
		{
			active = value;
			single = singlePad;
			iconHost.IsVisible = singlePad;
			iconHost.Content = singlePad ? Icons.Create (IconFor (Id), 16, "Accent.Base") : null;
			underline.IsVisible = value && !singlePad;
			label.FontWeight = singlePad ? FontWeight.SemiBold : FontWeight.Normal;
			label.Bind (TextBlock.ForegroundProperty, label.GetResourceObservable (value ? "Brush.Text.Primary" : "Brush.Text.Secondary"));
			if (singlePad)
				Tab.HorizontalAlignment = HorizontalAlignment.Stretch;
			UpdateBackground (false);
		}

		void UpdateBackground (bool hover)
		{
			string key = active ? "Brush.Accent.Tint" : hover ? "Brush.Surface.Hover" : null;
			if (key == null)
				Tab.Background = Brushes.Transparent;
			else
				Tab.Bind (Border.BackgroundProperty, Tab.GetResourceObservable (key));
		}

		void UpdateLabel () => label.Text = Id == "ProjectPad" ? GettextCatalog.GetString ("Solution Explorer") : (title ?? Id ?? "").Replace ("_", "");

		static string IconFor (string id) => id switch {
			"ProjectPad" => "solution",
			_ => "list",
		};
	}
}
