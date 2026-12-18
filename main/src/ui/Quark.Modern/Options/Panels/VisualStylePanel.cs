//
// VisualStylePanel.cs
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

using System.Linq;
using MonoDevelop.Components;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Modern.Hosting;
using Quark.Modern.Styling;
using static Quark.Modern.Options.Panels.ModernOptionsLayout;

namespace Quark.Modern.Options.Panels
{
	sealed class VisualStylePanel : OptionsPanel
	{
		Avalonia.Controls.ComboBox theme;
		Avalonia.Controls.ComboBox language;

		public override Control CreatePanelWidget ()
		{
			var page = Page ();
			theme = Combo (ModernTheme.IsDark ? 0 : 1, GettextCatalog.GetString ("Dark"), GettextCatalog.GetString ("Light"));
			page.Children.Add (Field (GettextCatalog.GetString ("Theme:"), theme));

			var locales = LocalizationService.CurrentLocaleSet;
			language = Combo (FindLocale (IdeApp.Preferences.UserInterfaceLanguage), locales.Select (locale => locale.DisplayName).ToArray ());
			page.Children.Add (Field (GettextCatalog.GetString ("User Interface Language:"), language));
			page.Children.Add (Note (GettextCatalog.GetString ("The language takes effect next time you start {0}.", BrandingService.ApplicationName)));
			return page.ToControl ();
		}

		static int FindLocale (string culture)
		{
			var index = LocalizationService.CurrentLocaleSet.ToList ().FindIndex (locale => locale.Culture == culture);
			return index < 0 ? 0 : index;
		}

		public override void ApplyChanges ()
		{
			var dark = theme.SelectedIndex == 0;
			if (dark != ModernTheme.IsDark)
				ModernTheme.Use (dark);
			if (language.SelectedIndex >= 0) {
				var culture = LocalizationService.CurrentLocaleSet[language.SelectedIndex].Culture;
				if (culture != IdeApp.Preferences.UserInterfaceLanguage)
					IdeApp.Preferences.UserInterfaceLanguage.Value = culture;
			}
		}
	}
}
