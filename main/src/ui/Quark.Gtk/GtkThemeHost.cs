//
// GtkThemeHost.cs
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
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Ide.Presentation;
using Xwt.Drawing;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	sealed class GtkThemeHost : IThemeHost
	{
		public static readonly GtkThemeHost Instance = new GtkThemeHost ();

		GtkThemeHost ()
		{
		}

		public double ScaleFactor => GtkWorkarounds.GetScaleFactor ();

		public Theme DetectUserInterfaceTheme ()
		{
			var bgColor = IdeApp.Workbench.RootWindow.GetStyleBackgroundColor (Gtk.StateType.Normal);
			return HslColor.Brightness (bgColor) < 0.5 ? Theme.Dark : Theme.Light;
		}

		public void LoadWidgetStyle ()
		{
			Gtk.Widget styledWidget;
			if (IdeApp.Workbench == null || IdeApp.Workbench.RootWindow == null) {
				styledWidget = new Gtk.Label (String.Empty);
			} else {
				styledWidget = IdeApp.Workbench.RootWindow;
			}

			// GTK3: the theme colors come from the widget's StyleContext (see Gtk3IdeCompat)
			Styles.BackgroundColor = styledWidget.GetStyleBackground (Gtk.StateType.Normal).ToXwtColor ();  // must be the bg color from the theme
			Styles.BaseBackgroundColor = styledWidget.GetStyleBase (Gtk.StateType.Normal).ToXwtColor ();    // must be the base color from the theme
			Styles.BaseForegroundColor = styledWidget.GetStyleForeground (Gtk.StateType.Normal).ToXwtColor ();  // must be the text color from the theme
			Styles.BaseSelectionBackgroundColor = styledWidget.GetStyleBase (Gtk.StateType.Selected).ToXwtColor ();
			Styles.BaseSelectionTextColor = styledWidget.GetStyleText (Gtk.StateType.Selected).ToXwtColor ();

			// GTK3: the "link-color" style property is deprecated (null); the theme gives links the :link state
			Styles.LinkForegroundColor = styledWidget.StyleContext.GetColor (Gtk.StateFlags.Link).ToGdkColor ().ToXwtColor ();
			if (Styles.LinkForegroundColor == Colors.Black) // the style returs black when not initialized
				Styles.LinkForegroundColor = Colors.Blue;   // set the link color to generic blue until initialization is finished

			StylesGtkExtensions.defaultFont = styledWidget.GetStyleFont ().Copy ();
			Styles.DefaultFontName = Styles.DefaultFont.ToString ();
		}
	}
}
