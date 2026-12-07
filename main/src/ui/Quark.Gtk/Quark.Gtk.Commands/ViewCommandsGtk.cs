// ViewCommandsGtk.cs
//
// Author:
//   Carlo Kok (ck@remobjects.com)
//
// Copyright (c) 2009 RemObjects Software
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
//
//


using System;
using System.Linq;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Components.Commands;
using Quark.Gtk.Components.Commands;
using MonoDevelop.Ide.Gui.Content;
using Quark.Gtk.Gui.Content;
using Quark.Gtk.Components.DockNotebook;
using System.Collections.Generic;
using MonoDevelop.Ide.Gui.Shell;
using Quark.Gtk.Gui.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text;
using MonoDevelop.Components;
using Quark.Gtk.Components;

namespace Quark.Gtk.Commands
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide.Commands;
	using MonoDevelop.Ide;

	public class NewLayoutHandler : CommandHandler
	{
		protected override void Update (CommandInfo info)
		{
			info.Visible = IdeApp.Workbench.Visible;
		}

		protected override void Run ()
		{
			string newLayoutName = null;
			var dlg = new NewLayoutDialog ();
			try {
				if (MessageService.RunCustomDialog (dlg.ToDialog ()) == (int)Gtk.ResponseType.Ok)
					newLayoutName = dlg.LayoutName;
			} finally {
				dlg.Destroy ();
				dlg.Dispose ();
			}
			if (newLayoutName != null) {
				IdeApp.Workbench.CurrentLayout = newLayoutName;
			}
		}
	}

	public class SideBySideModeHandler : CommandHandler
	{
		protected override void Update (CommandInfo info)
		{
			info.Checked = DockNotebook.ActiveNotebook?.Container?.SplitCount > 0;
			info.Enabled = (DockNotebook.ActiveNotebook?.TabCount > 1 &&
							DockNotebook.ActiveNotebook?.Container?.AllowRightInsert == true) || DockNotebook.ActiveNotebook?.Container?.SplitCount > 0;
		}

		protected override void Run ()
		{
			// Already in 2-column mode?
			if (DockNotebook.ActiveNotebook?.Container?.SplitCount > 0)
				return;

			IdeApp.Workbench.LockActiveWindowChangeEvent ();
			var container = DockNotebook.ActiveNotebook.Container;
			var tab = DockNotebook.ActiveNotebook.CurrentTab;
			var window = (SdiWorkspaceWindow)tab.Content;
			DockNotebook.ActiveNotebook.RemoveTab (tab.Index, false);
			container.InsertRight (window);
			window.SelectWindow ();
			IdeApp.Workbench.UnlockActiveWindowChangeEvent ();
		}
	}

	public class SingleModeHandler : CommandHandler
	{
		protected override void Update (CommandInfo info)
		{
			info.Checked = DockNotebook.ActiveNotebook?.Container?.SplitCount < 1;
			info.Enabled = (DockNotebook.ActiveNotebook?.TabCount > 1 &&
							DockNotebook.ActiveNotebook?.Container?.AllowRightInsert == true) || DockNotebook.ActiveNotebook?.Container?.SplitCount > 0;
		}

		protected override void Run ()
		{
			IdeApp.Workbench.LockActiveWindowChangeEvent ();

			SdiWorkspaceWindow window = null;
			if (DockNotebook.ActiveNotebook != null) {
				var tab = DockNotebook.ActiveNotebook.CurrentTab;
				if (tab != null)
					window = (SdiWorkspaceWindow)tab.Content;
			}
			DockNotebook.ActiveNotebook.Container.SetSingleMode ();

			if (window != null)
				window.SelectWindow ();

			IdeApp.Workbench.UnlockActiveWindowChangeEvent ();
		}
	}

	public class NextNotebookHandler : CommandHandler
	{
		protected override void Update (CommandInfo info)
		{
			if (IdeApp.Workbench.ActiveDocument == null) {
				info.Enabled = false;
			} else {
				var window = (SdiWorkspaceWindow)IdeApp.Workbench.ActiveDocument.Window;
				info.Enabled = window.CanMoveToNextNotebook ();
			}
		}

		protected override void Run ()
		{
			var window = (SdiWorkspaceWindow)IdeApp.Workbench.ActiveDocument.Window;
			window.MoveToNextNotebook ();
		}
	}

	public class PreviousNotebookHandler : CommandHandler
	{
		protected override void Update (CommandInfo info)
		{
			if (IdeApp.Workbench.ActiveDocument == null) {
				info.Enabled = false;
			} else {
				var window = (SdiWorkspaceWindow)IdeApp.Workbench.ActiveDocument.Window;
				info.Enabled = window.CanMoveToPreviousNotebook ();
			}
		}

		protected override void Run ()
		{
			var window = (SdiWorkspaceWindow)IdeApp.Workbench.ActiveDocument.Window;
			window.MoveToPreviousNotebook ();
		}
	}
}
