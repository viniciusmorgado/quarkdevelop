//
// ModernTheme.cs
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
using Avalonia.Media;
using Avalonia.Styling;
using MonoDevelop.Components;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using Styles = MonoDevelop.Ide.Gui.Styles;

namespace Quark.Modern.Styling
{
	static class ModernTheme
	{
		public const string DarkName = "Dark";
		public const string LightName = "Light";

		public static event EventHandler Changed;

		public static bool IsDark => Application.Current?.ActualThemeVariant != ThemeVariant.Light;

		public static void ApplyPreference ()
		{
			var name = IdeApp.Preferences?.UserInterfaceThemeName.Value;
			App.UseDarkTheme (name != LightName);
		}

		public static void Toggle () => Use (!IsDark);

		public static void Use (bool dark)
		{
			App.UseDarkTheme (dark);
			IdeApp.Preferences.UserInterfaceThemeName.Value = dark ? DarkName : LightName;
			IdeTheme.UpdateStyles ();
			Changed?.Invoke (null, EventArgs.Empty);
		}

		public static Color Color (string token)
		{
			var app = Application.Current;
			if (app != null && app.TryGetResource ("Color." + token, app.ActualThemeVariant, out var value) && value is Color color)
				return color;
			return Colors.Magenta;
		}

		public static IBrush Brush (string token)
		{
			var app = Application.Current;
			if (app != null && app.TryGetResource ("Brush." + token, app.ActualThemeVariant, out var value) && value is IBrush brush)
				return brush;
			return Brushes.Magenta;
		}

		public static Xwt.Drawing.Color Xwt (string token)
		{
			var c = Color (token);
			return global::Xwt.Drawing.Color.FromBytes (c.R, c.G, c.B, c.A);
		}

		public static void ApplyToIdeStyles ()
		{
			Styles.BackgroundColor = Xwt ("Surface.Dock");
			Styles.BaseBackgroundColor = Xwt ("Surface.Editor");
			Styles.BaseForegroundColor = Xwt ("Text.Primary");
			Styles.BaseSelectionBackgroundColor = Xwt ("Accent.Selection");
			Styles.BaseSelectionTextColor = Xwt ("Text.Primary");
			Styles.LinkForegroundColor = Xwt ("Accent.Text");
			Styles.DefaultFontName = "Inter 10.5";
		}
	}
}
