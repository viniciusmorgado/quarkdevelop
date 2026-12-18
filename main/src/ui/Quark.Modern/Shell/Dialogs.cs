//
// Dialogs.cs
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
using MonoDevelop.Core;
using MonoDevelop.Ide;

namespace Quark.Modern.Shell
{
	abstract class ModernDialog : Window
	{
		readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
		readonly ContentControl body = new ContentControl ();
		Button defaultButton;

		protected ModernDialog (string title)
		{
			Title = string.IsNullOrEmpty (title) ? ProductName.Display : title;
			WindowDecorations = WindowDecorations.None;
			SizeToContent = SizeToContent.WidthAndHeight;
			CanResize = false;
			ShowInTaskbar = false;
			WindowStartupLocation = WindowStartupLocation.CenterOwner;
			MinWidth = 380;
			MaxWidth = 560;

			var titleText = new TextBlock { Text = Title, Classes = { "strong" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (16, 0) };
			var close = new Button { Classes = { "tool" }, Width = 28, Height = 28, Content = Icons.Create ("close", 14), Focusable = false, Margin = new Thickness (0, 0, 8, 0) };
			close.Click += (sender, args) => Cancel ();
			var titleGrid = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto"), Height = 40 };
			titleGrid.Children.Add (titleText);
			Grid.SetColumn (close, 1);
			titleGrid.Children.Add (close);
			var titleBar = new Border { Child = titleGrid, Background = Brushes.Transparent };
			titleBar.PointerPressed += (sender, e) => {
				if (e.GetCurrentPoint (this).Properties.IsLeftButtonPressed)
					BeginMoveDrag (e);
			};

			var footer = new Border {
				Padding = new Thickness (16, 12),
				BorderThickness = new Thickness (0, 1, 0, 0),
				Child = buttons,
			};
			footer.Bind (Border.BorderBrushProperty, footer.GetResourceObservable ("Brush.Border.Subtle"));
			body.Margin = new Thickness (16, 4, 16, 16);
			var layout = new DockPanel ();
			DockPanel.SetDock (titleBar, Dock.Top);
			DockPanel.SetDock (footer, Dock.Bottom);
			layout.Children.Add (titleBar);
			layout.Children.Add (footer);
			layout.Children.Add (body);
			var frame = new Border { Child = layout, BorderThickness = new Thickness (1) };
			frame.Bind (Border.BorderBrushProperty, frame.GetResourceObservable ("Brush.Border.Default"));
			frame.Bind (Border.BackgroundProperty, frame.GetResourceObservable ("Brush.Surface.Overlay"));
			Content = frame;
			KeyDown += OnKeyDown;
		}

		protected Control Body {
			get => body.Content as Control;
			set => body.Content = value;
		}

		protected Button AddButton (string label, bool primary, Action action)
		{
			var button = new Button { Content = label, MinWidth = 80 };
			if (primary) {
				button.Classes.Add ("primary");
				defaultButton = button;
			}
			button.Click += (sender, args) => action ();
			buttons.Children.Add (button);
			return button;
		}

		protected abstract void Cancel ();

		void OnKeyDown (object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Escape) {
				e.Handled = true;
				Cancel ();
			} else if (e.Key == Key.Enter && defaultButton != null && e.Source is not TextBox { AcceptsReturn: true }) {
				e.Handled = true;
				defaultButton.RaiseEvent (new Avalonia.Interactivity.RoutedEventArgs (Button.ClickEvent));
			}
		}

		protected override void OnOpened (EventArgs e)
		{
			base.OnOpened (e);
			(FocusTarget ?? defaultButton)?.Focus ();
		}

		protected virtual InputElement FocusTarget => null;

		protected void Finish (int result)
		{
			Tag = result;
			Close ();
		}

		protected static Control IconFor (string icon)
		{
			var name = icon ?? "";
			var (glyph, token) = name.Contains ("error", StringComparison.OrdinalIgnoreCase) ? ("error", "State.Error")
				: name.Contains ("warning", StringComparison.OrdinalIgnoreCase) ? ("warning", "State.Warning")
				: name.Contains ("question", StringComparison.OrdinalIgnoreCase) ? ("info", "Accent.Base")
				: ("info", "Accent.Base");
			var control = Icons.Create (glyph, 28, token);
			control.VerticalAlignment = VerticalAlignment.Top;
			control.Margin = new Thickness (0, 2, 14, 0);
			return control;
		}

		public static string ButtonLabel (AlertButton button)
		{
			var label = button.Label ?? "";
			if (button.IsStockButton)
				label = StockLabel (label);
			return label.Replace ("__", "\u0001").Replace ("_", "").Replace ("\u0001", "_");
		}

		static string StockLabel (string stock) => stock switch {
			"gtk-ok" => GettextCatalog.GetString ("OK"),
			"gtk-yes" => GettextCatalog.GetString ("Yes"),
			"gtk-no" => GettextCatalog.GetString ("No"),
			"gtk-close" => GettextCatalog.GetString ("Close"),
			"gtk-cancel" => GettextCatalog.GetString ("Cancel"),
			"gtk-delete" => GettextCatalog.GetString ("Delete"),
			"gtk-remove" => GettextCatalog.GetString ("Remove"),
			"gtk-clear" => GettextCatalog.GetString ("Clear"),
			"gtk-revert-to-saved" => GettextCatalog.GetString ("Revert"),
			"gtk-copy" => GettextCatalog.GetString ("Copy"),
			"gtk-save" => GettextCatalog.GetString ("Save"),
			"gtk-save-as" => GettextCatalog.GetString ("Save As"),
			"gtk-stop" => GettextCatalog.GetString ("Stop"),
			"gtk-refresh" => GettextCatalog.GetString ("Refresh"),
			_ => stock.StartsWith ("gtk-", StringComparison.Ordinal) ? stock.Substring (4) : stock,
		};
	}

	sealed class AlertWindow : ModernDialog
	{
		static readonly System.Text.RegularExpressions.Regex markup = new System.Text.RegularExpressions.Regex ("<[^>]+>");
		readonly MessageDescription message;
		readonly CheckBox applyToAll;
		readonly Dictionary<string, CheckBox> options = new Dictionary<string, CheckBox> ();

		public AlertWindow (MessageDescription message, string title) : base (title)
		{
			this.message = message;
			var text = new StackPanel { Spacing = 8, MaxWidth = 440 };
			text.Children.Add (new TextBlock { Text = Plain (message.Text), Classes = { "strong" }, TextWrapping = TextWrapping.Wrap });
			if (!string.IsNullOrEmpty (message.SecondaryText))
				text.Children.Add (new TextBlock { Text = Plain (message.SecondaryText), Classes = { "secondary" }, TextWrapping = TextWrapping.Wrap });
			foreach (var option in message.Options) {
				var check = new CheckBox { Content = option.Text, IsChecked = option.Value };
				options[option.Id] = check;
				text.Children.Add (check);
			}
			if (message.AllowApplyToAll) {
				applyToAll = new CheckBox { Content = GettextCatalog.GetString ("Apply to all") };
				text.Children.Add (applyToAll);
			}
			var row = new Grid { ColumnDefinitions = new ColumnDefinitions ("Auto,*") };
			row.Children.Add (IconFor (message.Icon));
			Grid.SetColumn (text, 1);
			row.Children.Add (text);
			Body = row;

			var buttons = message.Buttons.ToList ();
			var defaultIndex = message.DefaultButton >= 0 && message.DefaultButton < buttons.Count ? message.DefaultButton : buttons.Count - 1;
			for (var i = 0; i < buttons.Count; i++) {
				var button = buttons[i];
				AddButton (ButtonLabel (button), i == defaultIndex, () => Choose (button));
			}
			if (buttons.Count == 0)
				AddButton (GettextCatalog.GetString ("OK"), true, () => Choose (AlertButton.Ok));
		}

		public AlertButton Result { get; private set; }

		public bool ApplyToAll { get; private set; }

		void Choose (AlertButton button)
		{
			foreach (var pair in options)
				message.SetOptionValue (pair.Key, pair.Value.IsChecked == true);
			ApplyToAll = applyToAll?.IsChecked == true;
			if (!message.NotifyClicked (button))
				return;
			Result = button;
			Finish (1);
		}

		protected override void Cancel ()
		{
			Result = message.Buttons.Contains (AlertButton.Cancel) ? AlertButton.Cancel : null;
			Finish (0);
		}

		string Plain (string text)
		{
			if (string.IsNullOrEmpty (text) || !message.UseMarkup)
				return text ?? "";
			return System.Net.WebUtility.HtmlDecode (markup.Replace (text, ""));
		}
	}

	sealed class TextQuestionWindow : ModernDialog
	{
		readonly TextBox entry;

		public TextQuestionWindow (string title, string question, string caption, string value, bool isPassword) : base (title)
		{
			entry = new TextBox { Text = value ?? "", MinWidth = 340 };
			if (isPassword)
				entry.PasswordChar = '•';
			var panel = new StackPanel { Spacing = 8 };
			if (!string.IsNullOrEmpty (question))
				panel.Children.Add (new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap });
			if (!string.IsNullOrEmpty (caption))
				panel.Children.Add (new TextBlock { Text = caption, Classes = { "small", "secondary" } });
			panel.Children.Add (entry);
			Body = panel;
			AddButton (GettextCatalog.GetString ("Cancel"), false, Cancel);
			AddButton (GettextCatalog.GetString ("OK"), true, () => {
				Accepted = true;
				Finish (1);
			});
		}

		public bool Accepted { get; private set; }

		public string Value => entry.Text;

		protected override InputElement FocusTarget => entry;

		protected override void OnOpened (EventArgs e)
		{
			base.OnOpened (e);
			entry.SelectAll ();
		}

		protected override void Cancel () => Finish (0);
	}
}
