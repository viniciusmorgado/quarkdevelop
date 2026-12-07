//
// GtkCommandHost.cs
//
// Author:
//   Lluis Sanchez Gual
//
// Copyright (C) 2005 Novell, Inc (http://www.novell.com)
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

using System;
using System.Reflection;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.Commands;
using Quark.Gtk.Components.Commands;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk.Components.Commands
{
	using Gtk = global::Gtk;

	sealed class GtkCommandHost : ICommandHost
	{
		public static readonly GtkCommandHost Instance = new GtkCommandHost ();

		GtkCommandHost ()
		{
		}

		public ICommandWindowTracker CreateWindowTracker (CommandManager manager)
		{
			return new GtkCommandWindowTracker (manager);
		}

		public void StartAutomation (CommandManager manager, bool publishServer)
		{
			Quark.Gtk.Components.AutoTest.AutoTestService.Start (manager, publishServer);
		}

		public void NotifyAutomationEvent (string eventName)
		{
			Quark.Gtk.Components.AutoTest.AutoTestService.NotifyEvent (eventName);
		}

		public Assembly ToolkitAssembly => typeof (Gtk.Widget).Assembly;

		public bool TryGetParentWidget (object target, out object parent)
		{
			if (target is Gtk.Widget) {
				parent = ((Gtk.Widget)target).Parent;
				return true;
			}
			parent = null;
			return false;
		}

		public bool ScanToplevels (Window lastFocused, ref Window win, out Window focusedWindow, out bool lastFocusedExists)
		{
			bool hasFocus = false;
			lastFocusedExists = false;

			Gtk.Window[] wins = Gtk.Window.ListToplevels ();
			Gtk.Window newFocused = null;
			foreach (Gtk.Window w in wins) {
				if (w.Visible) {
					if (w.HasToplevelFocus) {
						hasFocus = true;
						newFocused = w;
					}
					if (w.IsActive && w.Type == Gtk.WindowType.Toplevel && !(w is Gtk.Dialog)) {
						if (win == null)
							win = w.ToWindow ();
					}

					lastFocusedExists |= lastFocused?.nativeWidget == w;
				}
			}

			focusedWindow = newFocused.ToWindow ();
			return hasFocus;
		}

		public Control GetFocusedChild (Control widget)
		{
			Gtk.Container container;
#if MAC
			if (widget?.nativeWidget is AppKit.NSWindow window)
				widget = Mac.GtkMacInterop.GetGtkWindow (window)?.Child;
#endif
			do {
				container = widget?.nativeWidget is Gtk.Container ? widget.GetNativeWidget<Gtk.Container> () : null;
				if (container != null) {
					Gtk.Widget child = container.FocusChild;
					if (child != null)
						widget = child.ToControl ();
					else
						break;
				}
			} while (container != null);

			return (widget?.nativeWidget is Gtk.Widget ? widget : null).ToGtkWidget ().ToControl ();
		}

		public void GetPointerPosition (out int x, out int y)
		{
			Gdk.Display.Default.GetPointer (out x, out y);
		}

		public bool ShowContextMenu (CommandManager manager, Control parent, int x, int y, CommandEntrySet entrySet, object initialCommandTarget)
		{
#if MAC
			var menu = manager.CreateNSMenu (entrySet, initialCommandTarget ?? parent);
			if (parent.nativeWidget is AppKit.NSView)
				ContextMenuExtensionsMac.ShowContextMenu ((AppKit.NSView)parent.nativeWidget, x, y, menu);
			else
				ContextMenuExtensionsMac.ShowContextMenu ((Gtk.Widget)parent, x, y, menu);
#else
			var menu = manager.CreateMenu (entrySet);
			if (menu != null)
				manager.ShowContextMenu (parent, x, y, menu, initialCommandTarget);
#endif

			return true;
		}

		public bool ShowContextMenu (CommandManager manager, Xwt.Widget parent, int x, int y, CommandEntrySet entrySet, object initialCommandTarget)
		{
#if MAC
			var menu = manager.CreateNSMenu (entrySet, initialCommandTarget ?? parent);
			if (parent.Surface.NativeWidget is AppKit.NSView view)
				ContextMenuExtensionsMac.ShowContextMenu (view, x, y, menu);
			else
				ContextMenuExtensionsMac.ShowContextMenu ((Gtk.Widget)parent.Surface.NativeWidget, x, y, menu);
#else
			var menu = manager.CreateMenu (entrySet);
			if (menu != null)
				manager.ShowContextMenu (((Gtk.Widget)parent.Surface.NativeWidget).ToControl (), x, y, menu, initialCommandTarget);
#endif

			return true;
		}

		public bool IsWidgetType (Type type)
		{
			return typeof (Gtk.Widget).IsAssignableFrom (type);
		}

	}

	sealed class GtkCommandWindowTracker : ICommandWindowTracker
	{
		readonly CommandManager manager;
		Gtk.Window rootWidget;

		public GtkCommandWindowTracker (CommandManager manager)
		{
			this.manager = manager;
		}

		public Window RootWindow => rootWidget.ToWindow ();

		public void InitializeRootWindow (Window root)
		{
			rootWidget = root.ToGtkWindow ();
		}

		public void SetRootWindow (Window root)
		{
			if (rootWidget != null)
				rootWidget.KeyPressEvent -= OnKeyPressed;

			rootWidget = root.ToGtkWindow ();
			rootWidget.AddAccelGroup (manager.AccelGroup);
		}

		public void TrackWindow (Window win)
		{
			if (win.nativeWidget is Gtk.Window gtkWin) {
				gtkWin.KeyPressEvent += OnKeyPressed;
				gtkWin.KeyReleaseEvent += OnKeyReleased;
				gtkWin.ButtonPressEvent += HandleButtonPressEvent;
				gtkWin.Destroyed += TopLevelDestroyed;
			}
		}

		public void TrackUserInteraction (Window win)
		{
			if (!(win.nativeWidget is Gtk.Window gtkWindow))
				return;
			gtkWindow.MotionNotifyEvent += HandleWinMotionNotifyEvent;
			gtkWindow.FocusInEvent += HandleFocusInEventHandler;
		}

		public void UntrackUserInteraction (Window win)
		{
			if (!(win.nativeWidget is Gtk.Window gtkWindow))
				return;
			gtkWindow.MotionNotifyEvent -= HandleWinMotionNotifyEvent;
			gtkWindow.FocusInEvent -= HandleFocusInEventHandler;
		}

		[GLib.ConnectBefore]
		void OnKeyPressed (object o, Gtk.KeyPressEventArgs e)
		{
			e.RetVal = manager.ProcessKeyEvent (new GtkCommandKeyEvent (e.Event));
		}

		[GLib.ConnectBefore]
		void OnKeyReleased (object o, Gtk.KeyReleaseEventArgs e)
		{
#if MAC
			var currentEvent = AppKit.NSApplication.SharedApplication?.CurrentEvent;
			var window = currentEvent?.Window;
			var firstResponder = window?.FirstResponder;

			bool retVal = false;

			// GTK eats FlagsChanged events and this is just to inform
			// modifier keys changed state, hence always send it to
			// focused view
			if (currentEvent != null &&
				currentEvent.Type == AppKit.NSEventType.FlagsChanged &&
				firstResponder != null &&
				firstResponder != window.ContentView) {
				firstResponder.FlagsChanged (currentEvent);
			}
#else
			bool retVal = false;
#endif
			bool complete;
			// KeyboardShortcut[] accels =
			KeyBindingManager.AccelsFromKey (e.Event, out complete);

#if MAC
			if (currentEvent != null &&
				currentEvent.Type == AppKit.NSEventType.KeyUp &&
				firstResponder is AppKit.NSView view &&
				view != window.ContentView) {

				view.KeyUp (currentEvent);
				SimulateViewKeyActionBehaviour (view, currentEvent);
				retVal = true;
			}
#endif

			if (!complete) {
				// incomplete accel
				manager.NotifyIncompleteKeyReleased (new GtkCommandKeyEvent (e.Event));
			}

			e.RetVal = retVal;
		}

		[GLib.ConnectBefore]
		void HandleButtonPressEvent (object o, Gtk.ButtonPressEventArgs args)
		{
			manager.RegisterUserInteraction ();
		}

		void TopLevelDestroyed (object o, EventArgs args)
		{
			manager.RegisterUserInteraction ();

			Gtk.Window w = (Gtk.Window)o;
			w.Destroyed -= TopLevelDestroyed;
			w.KeyPressEvent -= OnKeyPressed;
			w.KeyReleaseEvent -= OnKeyReleased;
			w.ButtonPressEvent -= HandleButtonPressEvent;
			manager.RemoveTopLevelWindow (w.ToWindow (), w);
		}

		void HandleFocusInEventHandler (object o, Gtk.FocusInEventArgs args)
		{
			manager.RegisterUserInteraction ();
		}

		void HandleWinMotionNotifyEvent (object o, Gtk.MotionNotifyEventArgs args)
		{
			manager.RegisterUserInteraction ();
		}
	}

	sealed class GtkCommandKeyEvent : ICommandKeyEvent
	{
		readonly Gdk.EventKey ev;

		public GtkCommandKeyEvent (Gdk.EventKey ev)
		{
			this.ev = ev;
		}

		public uint Time => ev.Time;

		public KeyboardShortcut[] GetShortcuts (out bool complete)
		{
			return KeyBindingManager.AccelsFromKey (ev, out complete);
		}

		public string GetLabel ()
		{
			return KeyBindingManager.AccelLabelFromKey (ev);
		}

		public KeyPressArgs CreateKeyPressArgs ()
		{
			return new KeyPressArgs () { Key = (uint)ev.Key, KeyValue = ev.KeyValue, Modifiers = (KeyModifiers)ev.State };
		}
	}
}
