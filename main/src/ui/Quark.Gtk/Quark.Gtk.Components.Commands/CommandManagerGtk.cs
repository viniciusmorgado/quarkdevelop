//
// CommandManagerGtk.cs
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
using System.Runtime.CompilerServices;
using Mono.Addins;

namespace Quark.Gtk.Components.Commands
{
	using Gtk = global::Gtk;
	using MonoDevelop.Components.Commands;
	using MonoDevelop.Components;

	public static class CommandManagerGtkExtensions
	{
		static readonly ConditionalWeakTable<CommandManager, Gtk.AccelGroup> accelGroups = new ConditionalWeakTable<CommandManager, Gtk.AccelGroup> ();

		extension(CommandManager manager)
		{
			/// <summary>
			/// Creates a menu bar from the menu definition at the provided extension path
			/// </summary>
			internal Gtk.MenuBar CreateMenuBar (string addinPath)
			{
				CommandEntrySet cset = manager.CreateCommandEntrySet (addinPath);
				return manager.CreateMenuBar (addinPath, cset);
			}

			/// <summary>
			/// Creates a menu from the provided extension path
			/// </summary>
			public Gtk.Menu CreateMenu (string addinPath)
			{
				CommandEntrySet cset = manager.CreateCommandEntrySet (addinPath);
				return manager.CreateMenu (cset);
			}

			/// <summary>
			/// Shows a context menu.
			/// </summary>
			/// <param name='parent'>
			/// Widget for which the context menu is being shown
			/// </param>
			/// <param name='evt'>
			/// Current event object
			/// </param>
			/// <param name='addinPath'>
			/// Extension path to the definition of the menu
			/// </param>
			public void ShowContextMenu (Control parent, Gdk.EventButton evt, string addinPath)
			{
				manager.ShowContextMenu (parent, evt, manager.CreateCommandEntrySet (addinPath));
			}

			/// <summary>
			/// Shows a context menu.
			/// </summary>
			/// <param name='parent'>
			/// Widget for which the context menu is being shown
			/// </param>
			/// <param name='evt'>
			/// Current event object
			/// </param>
			/// <param name='ctx'>
			/// Extension context to use to query the extension path
			/// </param>
			/// <param name='addinPath'>
			/// Extension path to the definition of the menu
			/// </param>
			public void ShowContextMenu (Control parent, Gdk.EventButton evt,
				ExtensionContext ctx, string addinPath)
			{
				manager.ShowContextMenu (parent, evt, manager.CreateCommandEntrySet (ctx, addinPath));
			}

			/// <summary>
			/// Creates a menu bar.
			/// </summary>
			/// <returns>
			/// The menu bar.
			/// </returns>
			/// <param name='name'>
			/// Unused
			/// </param>
			/// <param name='entrySet'>
			/// Entry set with the definition of the commands to be included in the menu bar
			/// </param>
			internal Gtk.MenuBar CreateMenuBar (string name, CommandEntrySet entrySet)
			{
				Gtk.MenuBar topMenu = new CommandMenuBar (manager);
				foreach (CommandEntry entry in entrySet) {
					Gtk.MenuItem mi = entry.CreateMenuItem (manager);
					CustomItem ci = mi.Child as CustomItem;
					if (ci != null)
						ci.SetMenuStyle (topMenu);
					topMenu.Append (mi);
				}
				return topMenu;
			}

			/*		public Gtk.Toolbar CreateToolbar (CommandEntrySet entrySet)
					{
						return CreateToolbar ("", entrySet);
					}

			*/
			/// <summary>
			/// Appends commands to a menu
			/// </summary>
			/// <returns>
			/// The menu.
			/// </returns>
			/// <param name='entrySet'>
			/// Entry set with the command definitions
			/// </param>
			/// <param name='menu'>
			/// The menu where to add the commands
			/// </param>
			internal Gtk.Menu CreateMenu (CommandEntrySet entrySet, CommandMenu menu)
			{
				foreach (CommandEntry entry in entrySet) {
					Gtk.MenuItem mi = entry.CreateMenuItem (manager);
					CustomItem ci = mi.Child as CustomItem;
					if (ci != null)
						ci.SetMenuStyle (menu);
					menu.Append (mi);
				}
				return menu;
			}

			/// <summary>
			/// Creates a menu.
			/// </summary>
			/// <returns>
			/// The menu.
			/// </returns>
			/// <param name='entrySet'>
			/// Entry with the command definitions
			/// </param>
			public Gtk.Menu CreateMenu (CommandEntrySet entrySet)
			{
				return manager.CreateMenu (entrySet, new CommandMenu (manager));
			}

			/// <summary>
			/// Creates a menu.
			/// </summary>
			/// <returns>
			/// The menu.
			/// </returns>
			/// <param name='entrySet'>
			/// Entry with the command definitions
			/// </param>
			/// <param name='closeHandler'>
			/// EventHandler to be run when the menu closes
			/// </param> 
			public Gtk.Menu CreateMenu (CommandEntrySet entrySet, EventHandler closeHandler)
			{
				return manager.CreateMenu (entrySet, new CommandMenu (manager), closeHandler);
			}

			/// <summary>
			/// Creates the menu.
			/// </summary>
			/// <returns>
			/// The menu.
			/// </returns>
			/// <param name='entrySet'>
			/// Entry with the command definitions
			/// </param>
			/// <param name='initialTarget'>
			/// Initial command route target. The command handler will start looking for command handlers in this object.
			/// </param>
			public Gtk.Menu CreateMenu (CommandEntrySet entrySet, object initialTarget)
			{
				return manager.CreateMenu (entrySet, initialTarget, null);
			}

			/// <summary>
			/// Creates the menu.
			/// </summary>
			/// <returns>
			/// The menu.
			/// </returns>
			/// <param name='entrySet'>
			/// Entry with the command definitions
			/// </param>
			/// <param name='initialTarget'>
			/// Initial command route target. The command handler will start looking for command handlers in this object.
			/// </param>
			/// <param name='closeHandler'>
			/// EventHandler to be run when the menu closes
			/// </param> 
			public Gtk.Menu CreateMenu (CommandEntrySet entrySet, object initialTarget, EventHandler closeHandler)
			{
				var menu = (CommandMenu)manager.CreateMenu (entrySet, new CommandMenu (manager));
				menu.InitialCommandTarget = initialTarget;
				if (closeHandler != null) {
					menu.Hidden += closeHandler;
				}
				return menu;
			}

			/// <summary>
			/// Shows a context menu.
			/// </summary>
			/// <param name='parent'>
			/// Widget for which the context menu is being shown
			/// </param>
			/// <param name='evt'>
			/// Current event
			/// </param>
			/// <param name='entrySet'>
			/// Entry with the command definitions
			/// </param>
			/// <param name='initialCommandTarget'>
			/// Initial command route target. The command handler will start looking for command handlers in this object.
			/// </param>
			public bool ShowContextMenu (Control parent, Gdk.EventButton evt, CommandEntrySet entrySet,
				object initialCommandTarget = null)
			{
				return manager.ShowContextMenu (parent, evt, entrySet, initialCommandTarget, null);
			}

			/// <summary>
			/// Shows a context menu.
			/// </summary>
			/// <param name='parent'>
			/// Widget for which the context menu is being shown
			/// </param>
			/// <param name='evt'>
			/// Current event
			/// </param>
			/// <param name='entrySet'>
			/// Entry with the command definitions
			/// </param>
			/// <param name='initialCommandTarget'>
			/// Initial command route target. The command handler will start looking for command handlers in this object.
			/// </param>
			/// <param name='closeHandler'>
			/// An event handler which will be called when the menu closes
			/// </param>
			public bool ShowContextMenu (Control parent, Gdk.EventButton evt, CommandEntrySet entrySet,
				object initialCommandTarget, EventHandler closeHandler)
			{
#if MAC
				var menu = manager.CreateNSMenu (entrySet, initialCommandTarget ?? parent, closeHandler);
				if (parent.nativeWidget is AppKit.NSView)
					ContextMenuExtensionsMac.ShowContextMenu ((AppKit.NSView)parent.nativeWidget, evt, menu);
				else
					ContextMenuExtensionsMac.ShowContextMenu ((Gtk.Widget)parent, evt, menu);
#else
				var menu = manager.CreateMenu (entrySet, closeHandler);
				if (menu != null)
					manager.ShowContextMenu (parent, evt, menu, initialCommandTarget);
#endif
				return true;
			}

			/// <summary>
			/// Shows a context menu.
			/// </summary>
			/// <param name='parent'>
			/// Widget for which the context menu is being shown
			/// </param>
			/// <param name='evt'>
			/// Current event
			/// </param>
			/// <param name='menu'>
			/// Menu to be shown
			/// </param>
			/// <param name='initialCommandTarget'>
			/// Initial command route target. The command handler will start looking for command handlers in this object.
			/// </param>
			public void ShowContextMenu (Control parent, Gdk.EventButton evt, Gtk.Menu menu,
				object initialCommandTarget = null)
			{
				if (menu is CommandMenu) {
					((CommandMenu)menu).InitialCommandTarget = initialCommandTarget ?? parent;
				}

				Quark.Gtk.Components.GtkWorkarounds.ShowContextMenu (menu, parent.ToGtkWidget (), evt);
			}

			public void ShowContextMenu (Control parent, int x, int y, Gtk.Menu menu,
				object initialCommandTarget = null)
			{
				if (menu is CommandMenu) {
					((CommandMenu)menu).InitialCommandTarget = initialCommandTarget ?? parent;
				}

				Quark.Gtk.Components.GtkWorkarounds.ShowContextMenu (menu, parent.ToGtkWidget (), x, y);
			}

			internal Gtk.AccelGroup AccelGroup => accelGroups.GetValue (manager, _ => new Gtk.AccelGroup ());
		}
	}
}
