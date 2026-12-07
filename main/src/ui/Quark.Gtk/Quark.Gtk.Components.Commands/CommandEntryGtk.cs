//
// CommandEntryGtk.cs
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
using Mono.Addins;
using MonoDevelop.Core;

namespace Quark.Gtk.Components.Commands
{
	using Gtk = global::Gtk;
	using MonoDevelop.Components.Commands;
	using MonoDevelop.Components;

	static class CommandEntryGtkExtensions
	{
		extension(CommandEntry entry)
		{
			internal Gtk.MenuItem CreateMenuItem (CommandManager manager)
			{
				if (entry is CommandEntrySet entrySet)
					return CreateEntrySetMenuItem (entrySet, manager);
				if (entry is LinkCommandEntry linkEntry)
					return CreateLinkMenuItem (linkEntry, manager);
				return CreateCommandMenuItem (manager, entry.GetCommand (manager), entry.CommandId, true, entry.OverrideLabel, entry.DisabledVisible);
			}

			internal Gtk.ToolItem CreateToolItem (CommandManager manager)
			{
				if (entry is CommandEntrySet entrySet)
					return CreateEntrySetToolItem (entrySet, manager);
				if (entry is LinkCommandEntry linkEntry)
					return CreateLinkToolItem (linkEntry);

				object cmdId = entry.CommandId;
				if (cmdId == CommandManager.ToCommandId (Command.Separator))
					return new Gtk.SeparatorToolItem ();

				Command cmd = entry.GetCommand (manager);
				if (cmd == null)
					return new Gtk.ToolItem ();

				if (cmd is CustomCommand) {
					Gtk.Widget child = (Gtk.Widget)Activator.CreateInstance (((CustomCommand)cmd).WidgetType);
					Gtk.ToolItem ti;
					if (child is Gtk.ToolItem)
						ti = (Gtk.ToolItem)child;
					else {
						ti = new Gtk.ToolItem ();
						ti.Child = child;
					}
					if (cmd.Text != null && cmd.Text.Length > 0) {
						//strip "_" accelerators from tooltips
						string text = cmd.Text;
						while (true) {
							int underscoreIndex = text.IndexOf ('_');
							if (underscoreIndex > -1)
								text = text.Remove (underscoreIndex, 1);
							else
								break;
						}
						ti.TooltipText = text;
					}
					return ti;
				}

				ActionCommand acmd = cmd as ActionCommand;
				if (acmd == null)
					throw new InvalidOperationException ("Unknown cmd type.");

				if (acmd.CommandArray) {
					CommandMenu menu = new CommandMenu (manager);
					menu.Append (entry.CreateMenuItem (manager));
					return new MenuToolButton (menu, acmd.Icon);
				} else if (acmd.ActionType == ActionType.Normal)
					return new CommandToolButton (cmdId, manager);
				else
					return new CommandToggleToolButton (cmdId, manager);
			}
		}

		extension(CommandEntry)
		{
			internal static Gtk.MenuItem CreateMenuItem (CommandManager manager, object cmdId, bool isArrayMaster)
			{
				return CreateCommandMenuItem (manager, null, cmdId, isArrayMaster, null, true);
			}
		}

		static Gtk.MenuItem CreateCommandMenuItem (CommandManager manager, Command cmd, object cmdId, bool isArrayMaster, string overrideLabel, bool disabledVisible)
		{
			cmdId = CommandManager.ToCommandId (cmdId);
			if (cmdId == CommandManager.ToCommandId (Command.Separator))
				return new Gtk.SeparatorMenuItem ();

			if (cmd == null)
				cmd = manager.GetCommand (cmdId);

			if (cmd == null) {
				MonoDevelop.Core.LoggingService.LogWarning ("Unknown command '{0}'", cmdId);
				return new Gtk.MenuItem ("<Unknown Command>");
			}

			if (cmd is CustomCommand) {
				Gtk.Widget child = (Gtk.Widget)Activator.CreateInstance (((CustomCommand)cmd).WidgetType);
				CustomMenuItem ti = new CustomMenuItem ();
				ti.Child = child;
				return ti;
			}

			ActionCommand acmd = cmd as ActionCommand;
			if (acmd.ActionType == ActionType.Normal || (isArrayMaster && acmd.CommandArray))
				return new CommandMenuItem (cmdId, manager, overrideLabel, disabledVisible);
			else
				return new CommandCheckMenuItem (cmdId, manager, overrideLabel, disabledVisible);
		}

		static Gtk.MenuItem CreateEntrySetMenuItem (CommandEntrySet entrySet, CommandManager manager)
		{
			string name = entrySet.Name;
			Gtk.MenuItem mi;
			if (entrySet.AutoHide)
				mi = new AutoHideMenuItem (name != null ? name : "");
			else
				mi = new Gtk.MenuItem (name != null ? name : "");
			mi.Submenu = new CommandMenu (manager, entrySet);
			return mi;
		}

		static MenuToolButton CreateEntrySetToolItem (CommandEntrySet entrySet, CommandManager manager)
		{
			Gtk.Menu menu = manager.CreateMenu (entrySet);
			return new MenuToolButton (menu, entrySet.Icon);
		}

		static void HandleLinkActivation (LinkCommandEntry linkEntry, object sender, EventArgs e)
		{
			try {
				System.Diagnostics.Process.Start (linkEntry.Url);
			} catch (Exception) {
				string msg = AddinManager.CurrentLocalizer.GetString ("Could not open the url {0}", linkEntry.Url);
				MonoDevelop.Ide.MessageService.ShowError ((((Gtk.Widget)sender).Toplevel as Gtk.Window).ToWindow (), msg);
			}
		}

		static Gtk.ImageMenuItem CreateLinkMenuItem (LinkCommandEntry linkEntry, CommandManager manager)
		{
			string text = linkEntry.Text;
			string url = linkEntry.Url;
			IconId icon = linkEntry.Icon;
			Gtk.ImageMenuItem item = new Gtk.ImageMenuItem (text != null ? text : url);
			item.Image = new ImageView (icon, Gtk.IconSize.Menu);
			item.Activated += new EventHandler ((sender, e) => HandleLinkActivation (linkEntry, sender, e));
			item.Selected += delegate {
				CommandInfo ci = new CommandInfo (linkEntry.Text);
				ci.Icon = icon;
				ci.Description = AddinManager.CurrentLocalizer.GetString ("Open {0}", linkEntry.Url);
				manager.NotifySelected (ci);
			};
			item.Deselected += delegate {
				manager.NotifyDeselected ();
			};
			return item;
		}

		static Gtk.ToolButton CreateLinkToolItem (LinkCommandEntry linkEntry)
		{
			Gtk.ToolButton item = new Gtk.ToolButton (linkEntry.Text);
			item.StockId = linkEntry.Icon;
			item.Clicked += new EventHandler ((sender, e) => HandleLinkActivation (linkEntry, sender, e));
			return item;
		}
	}

	class AutoHideMenuItem : Gtk.ImageMenuItem
	{
		public AutoHideMenuItem (string name) : base (name)
		{
			ShowAll ();
		}

		public bool HasVisibleChildren {
			get {
				if (!Submenu.IsRealized)
					Submenu.Realize ();
				foreach (Gtk.Widget item in ((Gtk.Menu)Submenu).Children) {
					if (item.Visible)
						return true;
				}
				return false;
			}
		}
	}
}
