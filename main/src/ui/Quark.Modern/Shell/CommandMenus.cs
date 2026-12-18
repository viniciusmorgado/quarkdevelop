//
// CommandMenus.cs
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
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;

namespace Quark.Modern.Shell
{
	static class CommandMenus
	{
		public const string MainMenuPath = "/MonoDevelop/Ide/MainMenu";

		static WeakReference<Control> lastFocused;

		public static object CommandTarget => lastFocused != null && lastFocused.TryGetTarget (out var control) && control.IsAttachedToVisualTree () ? control : null;

		public static void TrackFocus (Window window)
		{
			window.AddHandler (InputElement.GotFocusEvent, (sender, e) => {
				if (e.Source is Control control && !IsMenuElement (control))
					lastFocused = new WeakReference<Control> (control);
			}, RoutingStrategies.Bubble, true);
		}

		static bool IsMenuElement (Control control)
		{
			for (StyledElement current = control; current != null; current = current.Parent) {
				if (current is MenuBase || current is MenuItem || current is Popup)
					return true;
			}
			return false;
		}

		public static Menu CreateMenuBar (CommandManager manager)
		{
			var menu = new Menu ();
			var entries = manager.CreateCommandEntrySet (MainMenuPath);
			foreach (var entry in entries) {
				if (entry is CommandEntrySet set)
					menu.Items.Add (CreateLazySubmenu (manager, set, () => CommandTarget, CommandSource.MainMenu));
			}
			return menu;
		}

		static MenuItem CreateLazySubmenu (CommandManager manager, CommandEntrySet set, Func<object> target, CommandSource source)
		{
			var item = new MenuItem { Header = set.Name ?? "" };
			item.Items.Add (new MenuItem { Header = "", IsVisible = false });
			item.SubmenuOpened += (sender, args) => {
				if (args.Source != item)
					return;
				Fill (manager, item.Items, set, target (), source);
			};
			return item;
		}

		public static void ShowContextMenu (CommandManager manager, Control anchor, Point position, CommandEntrySet entrySet, object initialTarget)
		{
			if (anchor == null)
				return;
			var menu = new ContextMenu {
				Placement = PlacementMode.Pointer,
			};
			Fill (manager, menu.Items, entrySet, initialTarget ?? CommandTarget, CommandSource.ContextMenu);
			menu.Closed += (sender, args) => anchor.ContextMenu = anchor.ContextMenu == menu ? null : anchor.ContextMenu;
			menu.Open (anchor);
		}

		public static void Fill (CommandManager manager, ItemCollection items, CommandEntrySet set, object target, CommandSource source)
		{
			items.Clear ();
			var route = new CommandTargetRoute (target);
			foreach (var entry in set) {
				if (entry is CommandEntrySet child) {
					if (child.Count > 0)
						items.Add (CreateLazySubmenu (manager, child, () => target, source));
					continue;
				}
				if (entry is LinkCommandEntry link) {
					var linkItem = new MenuItem { Header = link.Text };
					linkItem.Click += (sender, e) => IdeServices.DesktopService.ShowUrl (link.Url);
					items.Add (linkItem);
					continue;
				}
				if (entry.CommandId == Command.Separator) {
					items.Add (new Separator ());
					continue;
				}
				var command = entry.GetCommand (manager);
				if (command == null)
					continue;
				CommandInfo info;
				try {
					info = manager.GetCommandInfo (command.Id, route);
				} catch (Exception ex) {
					LoggingService.LogError ("Could not update the command " + command.Id, ex);
					continue;
				}
				if (command is ActionCommand action && action.CommandArray) {
					if (info.ArrayInfo == null)
						continue;
					foreach (CommandInfo arrayItem in info.ArrayInfo) {
						if (arrayItem.IsArraySeparator) {
							items.Add (new Separator ());
							continue;
						}
						if (arrayItem.Visible)
							items.Add (CreateItem (manager, command, entry, arrayItem, arrayItem.DataItem, target, source));
					}
					continue;
				}
				if (!info.Visible || (!info.Enabled && !entry.DisabledVisible))
					continue;
				items.Add (CreateItem (manager, command, entry, info, null, target, source));
			}
			CollapseSeparators (items);
		}

		static MenuItem CreateItem (CommandManager manager, Command command, CommandEntry entry, CommandInfo info, object dataItem, object target, CommandSource source)
		{
			var label = entry.OverrideLabel ?? info.Text ?? command.Text ?? command.Id?.ToString () ?? "";
			var item = new MenuItem {
				Header = label,
				IsEnabled = info.Enabled,
			};
			var gesture = Gesture (info.AccelKey ?? command.AccelKey);
			if (gesture != null)
				item.InputGesture = gesture;
			if (command is ActionCommand action && (action.ActionType == ActionType.Check || action.ActionType == ActionType.Radio)) {
				item.ToggleType = action.ActionType == ActionType.Radio ? MenuItemToggleType.Radio : MenuItemToggleType.CheckBox;
				item.IsChecked = info.Checked;
			}
			var id = command.Id;
			item.Click += (sender, e) => {
				e.Handled = true;
				manager.DispatchCommand (id, dataItem, target, source);
			};
			return item;
		}

		public static KeyGesture Gesture (string accelKey)
		{
			if (string.IsNullOrEmpty (accelKey))
				return null;
			var label = KeyBindingManager.BindingToDisplayLabel (accelKey.Split (' ')[0], false);
			if (string.IsNullOrEmpty (label) || label.Contains ('|'))
				return null;
			try {
				return KeyGesture.Parse (label.Replace ("Control", "Ctrl"));
			} catch {
				return null;
			}
		}

		public static string ShortcutLabel (object commandId)
		{
			var command = IdeApp.CommandService?.GetCommand (commandId);
			if (command == null || string.IsNullOrEmpty (command.AccelKey))
				return null;
			return KeyBindingManager.BindingToDisplayLabel (command.AccelKey, false);
		}

		static void CollapseSeparators (ItemCollection items)
		{
			var previousWasSeparator = true;
			for (var i = 0; i < items.Count; i++) {
				var isSeparator = items[i] is Separator;
				if (isSeparator && previousWasSeparator) {
					items.RemoveAt (i--);
					continue;
				}
				previousWasSeparator = isSeparator;
			}
			while (items.Count > 0 && items[items.Count - 1] is Separator)
				items.RemoveAt (items.Count - 1);
		}

		public static bool IsAttachedToVisualTree (this Visual visual) => TopLevel.GetTopLevel (visual) != null;
	}
}
