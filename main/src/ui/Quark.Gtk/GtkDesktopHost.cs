//
// GtkDesktopHost.cs
//
// Author:
//   Geoff Norton  <gnorton@novell.com>
//
// Copyright (C) 2007 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System.Linq;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Desktop;
using Quark.Gtk.Desktop;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	sealed class GtkDesktopHost : IDesktopHost
	{
		public static readonly GtkDesktopHost Instance = new GtkDesktopHost ();

		GtkDesktopHost ()
		{
		}

		public Xwt.Rectangle GetUsableMonitorGeometry (int screenNumber, int monitorNumber)
		{
			var screen = Gdk.Display.Default.GetScreen (screenNumber);
			var rect = screen.GetMonitorGeometry (monitorNumber);

			return new Xwt.Rectangle {
				X = rect.X,
				Y = rect.Y,
				Width = rect.Width,
				Height = rect.Height,
			};
		}

		public Window FindFocusedModalWindow ()
		{
			foreach (var w in Gtk.Window.ListToplevels ())
				if (w.Visible && w.HasToplevelFocus && w.Modal)
					return w.ToWindow ();

			return null;
		}

		public Window GetFocusedTopLevelWindow ()
		{
			// use the first "normal" toplevel window (skipping docks, popups, etc.) or the main IDE window
			Window gtkToplevel = Gtk.Window.ListToplevels ().FirstOrDefault (w => w.Visible && w.HasToplevelFocus &&
																(w.TypeHint == Gdk.WindowTypeHint.Dialog ||
																 w.TypeHint == Gdk.WindowTypeHint.Normal ||
																 w.TypeHint == Gdk.WindowTypeHint.Utility)).ToWindow ();
			return gtkToplevel ?? IdeApp.Workbench.RootWindow.ToWindow ();
		}

		public bool GetIsFullscreen (Window window)
		{
			return ((bool?)window.GetNativeWidget<Gtk.Window> ().Data["isFullScreen"]) ?? false;
		}

		public bool IsModalDialogRunning ()
		{
			var windows = Gtk.Window.ListToplevels ();
			return windows.Any (w => w.Modal && w.Visible);
		}

		public void SetIsFullscreen (PlatformService platform, Window window, bool isFullscreen)
		{
			Gtk.Window windowControl = window.ToGtkWindow ();
			windowControl.Data["isFullScreen"] = isFullscreen;
			if (isFullscreen) {
				windowControl.Fullscreen ();
			} else {
				windowControl.Unfullscreen ();
				platform.SetMainWindowDecorations (windowControl);
			}
		}

		public void RemoveWindowShadow (PlatformService platform, Window window)
		{
			platform.RemoveWindowShadow (window.ToGtkWindow ());
		}

		public void SetMainWindowDecorations (PlatformService platform, Window window)
		{
			platform.SetMainWindowDecorations (window.ToGtkWindow ());
		}

		public string ToolkitVersion {
			get {
				// GTK 3 reports its version (probing with CheckVersion from 2.0 failed on GTK 3: major mismatch)
				return Gtk.Global.MajorVersion + "." + Gtk.Global.MinorVersion + "." + Gtk.Global.MicroVersion;
			}
		}

		public string ToolkitThemeName {
			get {
				var settings = Gtk.Settings.Default;
				return settings != null ? settings.ThemeName : null;
			}
		}

		public bool IsRunFromBundle ()
		{
			return GtkWorkarounds.IsRunFromBundle ();
		}
	}
}
