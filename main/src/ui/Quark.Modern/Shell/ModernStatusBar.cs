//
// ModernStatusBar.cs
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
using System.Text.RegularExpressions;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Components.MainToolbar;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;

namespace Quark.Modern.Shell
{
	sealed class ModernStatusBar : StatusBar
	{
		static readonly Regex markup = new Regex ("<[^>]+>");
		readonly StatusBarContextHandler contexts;
		readonly TextBlock message = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
		readonly ContentControl messageIcon = new ContentControl { Width = 14, Height = 14, Margin = new Thickness (0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
		readonly StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right };
		readonly Border stateDot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius (4), Margin = new Thickness (0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
		readonly TextBlock stateText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
		readonly ProgressBar progress = new ProgressBar { Width = 80, Height = 4, Minimum = 0, Maximum = 1, IsVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (0, 0, 8, 0) };
		CancellationTokenSource cancellation;
		bool busy;

		public ModernStatusBar ()
		{
			contexts = new StatusBarContextHandler (this);
			Configuration = StatusButton ("");
			Position = StatusButton ("");
			Indentation = StatusButton ("");
			Encoding = StatusButton ("UTF-8");
			Language = StatusButton ("");
			var state = new Button { Classes = { "status" }, Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { stateDot, stateText } } };
			right.Children.Add (progress);
			right.Children.Add (Configuration);
			right.Children.Add (Position);
			right.Children.Add (Indentation);
			right.Children.Add (Encoding);
			right.Children.Add (Language);
			right.Children.Add (state);
			message.Classes.Add ("small");
			stateText.Classes.Add ("small");
			var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness (8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { messageIcon, message } };
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto"), Margin = new Thickness (4, 0) };
			grid.Children.Add (left);
			Grid.SetColumn (right, 1);
			grid.Children.Add (right);
			Root = new Border { Height = 28, Child = grid };
			message.Bind (TextBlock.ForegroundProperty, message.GetResourceObservable ("Brush.Text.Secondary"));
			stateText.Bind (TextBlock.ForegroundProperty, stateText.GetResourceObservable ("Brush.Text.Secondary"));
			SetState (false, GettextCatalog.GetString ("Ready"));
			SetEditorInfo (null, null, null, null);
		}

		public Border Root { get; }

		public Button Configuration { get; }

		public Button Position { get; }

		public Button Indentation { get; }

		public Button Encoding { get; }

		public Button Language { get; }

		public StatusBar MainContext => contexts.MainContext;

		static Button StatusButton (string text) => new Button { Classes = { "status" }, Content = text, Focusable = false };

		public void SetEditorInfo (string position, string indentation, string encoding, string language)
		{
			Set (Position, position);
			Set (Indentation, indentation);
			Set (Encoding, encoding);
			Set (Language, language);
		}

		public void SetConfiguration (string configuration) => Set (Configuration, configuration);

		static void Set (Button button, string text)
		{
			button.Content = text;
			button.IsVisible = !string.IsNullOrEmpty (text);
		}

		void SetState (bool isBusy, string text)
		{
			busy = isBusy;
			stateText.Text = text;
			stateDot.Bind (Border.BackgroundProperty, stateDot.GetResourceObservable (isBusy ? "Brush.State.Warning" : "Brush.State.Success"));
		}

		void SetMessage (string text, bool isMarkup, string iconName = null, string colorToken = null)
		{
			var plain = isMarkup ? System.Net.WebUtility.HtmlDecode (markup.Replace (text ?? "", "")) : text;
			message.Text = (plain ?? "").Replace ('\n', ' ');
			messageIcon.Content = iconName == null ? null : Icons.Create (iconName, 14, colorToken);
			messageIcon.IsVisible = iconName != null;
		}

		public StatusBarIcon ShowStatusIcon (Xwt.Drawing.Image pixbuf) => new HiddenStatusIcon ();

		public StatusBarContext CreateContext () => contexts.CreateContext ();

		public void ShowReady ()
		{
			ShowMessage ("");
			SetMessageSourcePad (null);
		}

		public void SetMessageSourcePad (Pad pad)
		{
		}

		public void SetCancellationTokenSource (CancellationTokenSource source) => cancellation = source;

		public void ShowError (string error) => SetMessage (error, false, "error", "State.Error");

		public void ShowWarning (string warning) => SetMessage (warning, false, "warning", "State.Warning");

		public void ShowMessage (string message) => SetMessage (message, false);

		public void ShowMessage (string message, bool isMarkup) => SetMessage (message, isMarkup);

		public void ShowMessage (IconId image, string message) => SetMessage (message, false);

		public void ShowMessage (IconId image, string message, bool isMarkup) => SetMessage (message, isMarkup);

		public void BeginProgress (string name) => BeginProgress (IconId.Null, name);

		public void BeginProgress (IconId image, string name)
		{
			SetState (true, string.IsNullOrEmpty (name) ? GettextCatalog.GetString ("Working") : name.TrimEnd ('.', '…'));
			progress.IsVisible = true;
			progress.IsIndeterminate = true;
			SetMessage ("", false);
		}

		public void SetProgressFraction (double work)
		{
			progress.IsIndeterminate = false;
			progress.Value = Math.Clamp (work, 0, 1);
		}

		public void EndProgress ()
		{
			progress.IsVisible = false;
			AutoPulse = false;
			SetState (false, GettextCatalog.GetString ("Ready"));
		}

		public void Pulse () => progress.IsIndeterminate = true;

		public bool AutoPulse { get; set; }

		public void Dispose ()
		{
		}

		sealed class HiddenStatusIcon : StatusBarIcon
		{
			public string Title { get; set; }

			public string ToolTip { get; set; }

			public string Help { get; set; }

			public Xwt.Drawing.Image Image { get; set; }

			public event EventHandler<StatusBarIconClickedEventArgs> Clicked {
				add { }
				remove { }
			}

			public void SetAlertMode (int seconds)
			{
			}

			public void Dispose ()
			{
			}
		}
	}
}
