//
// ModernWindows.cs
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
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonoDevelop.Components;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide.Presentation;
using Quark.Modern.Drawing;
using Quark.Modern.Input;

namespace Quark.Modern.Hosting
{
	static class ModernWindows
	{
		static readonly List<Avalonia.Controls.Window> windows = new List<Avalonia.Controls.Window> ();
		static readonly HashSet<Avalonia.Controls.Window> dialogs = new HashSet<Avalonia.Controls.Window> ();
		static readonly Stack<Avalonia.Controls.Window> modals = new Stack<Avalonia.Controls.Window> ();
		static CommandManager commands;

		public static Avalonia.Controls.Window Main { get; private set; }

		public static IReadOnlyList<Avalonia.Controls.Window> All => windows;

		public static Avalonia.Controls.Window ActiveModal => modals.Count > 0 ? modals.Peek () : null;

		public static bool IsDialog (Avalonia.Controls.Window window) => dialogs.Contains (window);

		public static void SetMain (Avalonia.Controls.Window window, CommandManager manager)
		{
			Main = window;
			commands = manager;
			AvaloniaDesktopBackend.ScreenSource = window;
			Register (window);
		}

		public static void Track (Avalonia.Controls.Window window, CommandManager manager)
		{
			commands = manager;
			Register (window);
		}

		static void Register (Avalonia.Controls.Window window)
		{
			if (windows.Contains (window))
				return;
			windows.Add (window);
			window.AddHandler (InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, true);
			window.AddHandler (InputElement.KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel, true);
			window.AddHandler (InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, true);
			window.AddHandler (InputElement.PointerPressedEvent, OnPointerMoved, RoutingStrategies.Tunnel, true);
			window.Closed += (sender, args) => {
				windows.Remove (window);
				dialogs.Remove (window);
			};
		}

		static void OnPointerMoved (object sender, PointerEventArgs e)
		{
			ModernInput.Track (e.KeyModifiers);
			if (sender is Visual visual) {
				var point = e.GetPosition (visual);
				var screen = visual.PointToScreen (point);
				ModernInput.TrackPointer (screen);
			}
		}

		static void OnKeyUp (object sender, KeyEventArgs e) => ModernInput.Track (e.KeyModifiers);

		static void OnKeyDown (object sender, KeyEventArgs e)
		{
			ModernInput.Track (e.KeyModifiers);
			if (!e.Handled && sender == Main && e.Key == Key.K && e.KeyModifiers == Avalonia.Input.KeyModifiers.Control && Shell.ModernWorkbench.Instance?.Toolbar?.Search is { } search) {
				search.Quick.Focus ();
				e.Handled = true;
				return;
			}
			if (e.Handled || commands == null || KeyRouting.ShouldLeaveToFocusedControl (e))
				return;
			if (commands.ProcessKeyEvent (new ModernCommandKeyEvent (e)))
				e.Handled = true;
		}

		public static int RunModal (Avalonia.Controls.Window dialog, Avalonia.Controls.Window owner)
		{
			owner ??= ActiveModal ?? Main;
			dialogs.Add (dialog);
			Register (dialog);
			modals.Push (dialog);
			var frame = new DispatcherFrame ();
			dialog.Closed += (sender, args) => frame.Continue = false;
			try {
				if (owner != null && owner.IsVisible)
					dialog.ShowDialog (owner).Ignore ();
				else
					dialog.Show ();
				Dispatcher.UIThread.PushFrame (frame);
			} finally {
				modals.Pop ();
				if (owner != null && owner.IsVisible)
					owner.Activate ();
			}
			return dialog.Tag is int result ? result : 0;
		}
	}

	static class KeyRouting
	{
		static readonly HashSet<Key> textEditingKeys = new HashSet<Key> {
			Key.A, Key.C, Key.V, Key.X, Key.Z, Key.Y, Key.Left, Key.Right, Key.Back, Key.Delete, Key.Home, Key.End,
		};

		public static bool ShouldLeaveToFocusedControl (KeyEventArgs e)
		{
			var plain = (e.KeyModifiers & (Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Alt | Avalonia.Input.KeyModifiers.Meta)) == 0;
			if (!plain)
				return e.Source is TextBox && e.KeyModifiers.HasFlag (Avalonia.Input.KeyModifiers.Control) && textEditingKeys.Contains (e.Key);
			if (e.Key >= Key.F1 && e.Key <= Key.F24)
				return false;
			return e.Source is TextBox || e.Source is AvaloniaEdit.Editing.TextArea || e.Key == Key.Escape || e.Key == Key.Tab || e.Key == Key.Enter;
		}
	}

	sealed class ModernCommandKeyEvent : ICommandKeyEvent
	{
		readonly KeyEventArgs args;

		public ModernCommandKeyEvent (KeyEventArgs args)
		{
			this.args = args;
			Time = (uint)Environment.TickCount;
		}

		public uint Time { get; }

		public KeyboardShortcut[] GetShortcuts (out bool complete) => KeyValueNames.Shortcuts (args.Key, args.KeySymbol, args.KeyModifiers, out complete);

		public string GetLabel ()
		{
			var shortcuts = GetShortcuts (out var complete);
			var shortcut = shortcuts[0];
			return KeyBindingManager.AccelLabelFromKey (shortcut.Key, shortcut.Modifier);
		}

		public KeyPressArgs CreateKeyPressArgs ()
		{
			var value = KeyValueNames.FromKey (args.Key);
			return new KeyPressArgs { Key = value, KeyValue = value, Modifiers = KeyValueNames.ToModifiers (args.KeyModifiers) };
		}
	}

	static class ModernLayout
	{
		public static void Detach (Avalonia.Controls.Control control)
		{
			switch (control.Parent) {
			case Panel panel:
				panel.Children.Remove (control);
				break;
			case ContentControl content when content.Content == control:
				content.Content = null;
				break;
			case Decorator decorator when decorator.Child == control:
				decorator.Child = null;
				break;
			case ContentPresenter presenter when presenter.Content == control:
				presenter.Content = null;
				break;
			}
		}
	}
}
