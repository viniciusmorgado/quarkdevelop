//
// GtkNativeWidgetHost.cs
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
using MonoDevelop.Components.Commands;
using Quark.Gtk.Components.Commands;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk.Components
{
	using Gtk = global::Gtk;
	using MonoDevelop.Components;

	sealed class GtkNativeWidgetHost : INativeWidgetHost
	{
		public static readonly GtkNativeWidgetHost Instance = new GtkNativeWidgetHost ();

		public object CreateCommandRouter (object widget, Control owner, EventHandler destroyed)
		{
			if (!(widget is Gtk.Widget gtkWidget))
				return null;
			var router = new CommandRouterContainer (gtkWidget.ToControl (), owner, true);
			router.FocusChain = new[] { gtkWidget };
			router.Show ();
			router.Destroyed += destroyed;
			return router;
		}

		public Control ToControl (object widget)
		{
			return ((Gtk.Widget)widget).ToControl ();
		}

		public void AddDestroyedHandler (object widget, EventHandler handler)
		{
			if (widget is Gtk.Widget gtkWidget)
				gtkWidget.Destroyed += handler;
		}

		public void RemoveDestroyedHandler (object widget, EventHandler handler)
		{
			if (widget is Gtk.Widget gtkWidget)
				gtkWidget.Destroyed -= handler;
		}

		public bool Destroy (object widget)
		{
			if (!(widget is Gtk.Widget gtkWidget))
				return false;
			gtkWidget.Destroy ();
			return true;
		}

		public void GrabFocus (object widget)
		{
			if (widget is Gtk.Widget gtkWidget)
				gtkWidget.GrabFocus ();
		}

		public bool HasFocus (object widget)
		{
			return widget is Gtk.Widget gtkWidget && gtkWidget.HasFocus;
		}

		public Xwt.Widget ToXwtWidget (Control control)
		{
			object nativeWidget;
			if (Xwt.Toolkit.CurrentEngine.Type == Xwt.ToolkitType.Gtk3 && (nativeWidget = control?.GetNativeWidget<Gtk.Widget> ()) != null)
				return Xwt.Toolkit.CurrentEngine.WrapWidget (nativeWidget, Xwt.NativeWidgetSizing.DefaultPreferredSize);
			return null;
		}

		public bool? IsWindowRealized (object window)
		{
			return window is Gtk.Window gtkWindow ? gtkWindow.IsRealized : null;
		}

		public bool? IsWindowVisible (object window)
		{
			return window is Gtk.Window gtkWindow ? gtkWindow.Visible : null;
		}

		public bool? WindowHasToplevelFocus (object window)
		{
			return window is Gtk.Window gtkWindow ? gtkWindow.HasToplevelFocus : null;
		}

		public bool TryGetWindowTitle (object window, out string title)
		{
			title = (window as Gtk.Window)?.Title;
			return window is Gtk.Window;
		}

		public bool SetWindowTitle (object window, string title)
		{
			if (!(window is Gtk.Window gtkWindow))
				return false;
			gtkWindow.Title = title;
			return true;
		}

		public bool PresentWindow (object window)
		{
			if (!(window is Gtk.Window gtkWindow))
				return false;
			gtkWindow.Present ();
			return true;
		}

		public Xwt.WindowFrame ToXwtWindowFrame (Window window)
		{
			if (!(window.nativeWidget is Gtk.Window))
				return null;
			return Xwt.Toolkit.Load (Xwt.ToolkitType.Gtk3).WrapWindow (window.GetNativeWidget<Gtk.Window> ());
		}
	}
}
