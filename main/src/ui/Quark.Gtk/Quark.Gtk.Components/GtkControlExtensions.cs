//
// GtkControlExtensions.cs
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
using System.Diagnostics;
using MonoDevelop.Core;
#if MAC
using AppKit;
#endif

namespace Quark.Gtk.Components
{
	using Gtk = global::Gtk;
	using MonoDevelop.Components;

	public static class GtkControlExtensions
	{
		public static Control ToControl (this Gtk.Widget widget)
		{
			if (widget == null)
				return null;

			var control = Control.GetImplicit<Control, Gtk.Widget> (widget);
			if (control == null) {
				Debug.Assert (!(widget is Gtk.Window));

				control = Control.CreateForNativeWidget (widget);
				control.TrackNativeWidgetDestroyed (widget);
			}
			return control;
		}

		public static Gtk.Widget ToGtkWidget (this Control control)
		{
			return control?.GetNativeWidget<Gtk.Widget> ();
		}

		public static Window ToWindow (this Gtk.Window window)
		{
			if (window == null)
				return null;

			var control = Control.GetImplicit<Window, Gtk.Window> (window);
			if (control == null) {
				control = Window.CreateForNativeWindow (window);
				control.TrackNativeWidgetDestroyed (window);
			}
			return control;
		}

		public static Gtk.Window ToGtkWindow (this Window window)
		{
			if (window is XwtWindowControl xwtWindow)
				return xwtWindow.ToGtkWindow ();
			return window?.GetNativeWidget<Gtk.Window> ();
		}

		public static Gtk.Window ToGtkWindow (this XwtWindowControl window)
		{
			return Xwt.Toolkit.Load (Xwt.ToolkitType.Gtk3).GetNativeWindow (window.Window) as Gtk.Window;
		}

		public static Dialog ToDialog (this Gtk.Dialog dialog)
		{
			if (dialog == null)
				return null;

			var control = Control.GetImplicit<Dialog, Gtk.Dialog> (dialog);
			if (control == null) {
				control = Dialog.CreateForNativeDialog (dialog);
				control.TrackNativeWidgetDestroyed (dialog);
			}
			return control;
		}

		public static Gtk.Dialog ToGtkDialog (this Dialog dialog)
		{
			return dialog?.GetNativeWidget<Gtk.Dialog> ();
		}
	}

	public static class WindowExt
	{
		public static void SetParentToWindow (this Gtk.Window window, MonoDevelop.Components.Window parent)
		{
			try {
#if MAC
				if (parent.TryGetNativeWidget<NSWindow> (out var nsWindow)) {
					var myNSWindow = MonoDevelop.Components.Mac.GtkMacInterop.GetNSWindow (window);
					myNSWindow.ParentWindow = nsWindow;
				} else {
					window.TransientFor = parent;
				}
#else
				window.TransientFor = parent.ToGtkWindow ();
#endif
			} catch (Exception e) {
				LoggingService.LogInternalError ("Error while setting parent.", e);
			}
		}
	}
}
