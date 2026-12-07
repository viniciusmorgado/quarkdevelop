// NewFileCommandsGtk.cs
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
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Core;
using MonoDevelop.Components.Commands;
using Quark.Gtk.Components.Commands;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Projects;
using MonoDevelop.Ide.Gui.Content;
using Quark.Gtk.Gui.Content;
using System.IO;
using Gtk;
using MonoDevelop.Ide.Projects;
using Quark.Gtk.Projects;
using MonoDevelop.Ide.Desktop;
using Quark.Gtk.Desktop;
using System.Linq;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.Extensions;
using Quark.Gtk.Components.Extensions;

namespace Quark.Gtk.Commands
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide.Commands;
	using MonoDevelop.Ide;

	public class PrintPageSetupHandler : CommandHandler
	{
		protected override void Run ()
		{
			var settings = PrintingSettings.Instance;
			settings.PageSetup = Gtk.Print.RunPageSetupDialog (IdeApp.Workbench.RootWindow, settings.PageSetup,
															   settings.PrintSettings);
		}

		protected override void Update (CommandInfo info)
		{
			info.Enabled = PrintHandler.CanPrint ();
		}
	}

	public class RecentFileListHandler : CommandHandler
	{
		protected override void Update (CommandArrayInfo info)
		{
			var files = IdeServices.DesktopService.RecentFiles.GetFiles ();
			if (files.Count == 0)
				return;

			int i = 0;
			var descFormat = GettextCatalog.GetString ("Open {0}");
			foreach (var ri in files) {
				string commandText = ri.DisplayName.Replace ("_", "__");
				if (!Platform.IsMac) {
					string acceleratorKeyPrefix = i < 10 ? "_" + ((i + 1) % 10).ToString () + " " : "";
					commandText = acceleratorKeyPrefix + commandText;
				}
				var cmd = new CommandInfo (commandText) {
					Description = string.Format (descFormat, ri.FileName)
				};
				/*				Gdk.Pixbuf icon = IdeServices.DesktopService.GetIconForFile (ri.FileName, IconSize.Menu);
								#pragma warning disable 618
								if (icon != null)
									cmd.Icon = ImageService.GetStockId (icon, IconSize.Menu);
								#pragma warning restore 618*/
				info.Add (cmd, ri.FileName);
				i++;
			}
		}

		protected override void Run (object dataItem)
		{
			IdeApp.Workbench.OpenDocument ((string)dataItem, project: null);
		}
	}

	public class RecentProjectListHandler : CommandHandler
	{
		protected override void Update (CommandArrayInfo info)
		{
			var projects = IdeServices.DesktopService.RecentFiles.GetProjects ();
			if (projects.Count == 0)
				return;

			int i = 0;
			var solutionFormat = GettextCatalog.GetString ("Load solution {0}");
			var ctrlModText = GettextCatalog.GetString ("Hold Control to open in current workspace.");
			foreach (var ri in projects) {
				//getting the icon requires probing the file, so handle IO errors
				IconId icon;
				try {
					if (!File.Exists (ri.FileName))
						continue;

					icon = IdeServices.ProjectService.FileIsObjectOfType (ri.FileName, typeof (Solution)) ? "md-solution" : "md-workspace";
				} catch (UnauthorizedAccessException exAccess) {
					LoggingService.LogWarning ("Error building recent solutions list (Permissions)", exAccess);
					continue;
				} catch (IOException ex) {
					LoggingService.LogWarning ("Error building recent solutions list", ex);
					continue;
				}

				string commandText = ri.DisplayName.Replace ("_", "__");
				if (!Platform.IsMac) {
					string acceleratorKeyPrefix = i < 10 ? "_" + ((i + 1) % 10).ToString () + " " : "";
					commandText = acceleratorKeyPrefix + commandText;
				}

				string str = string.Format (solutionFormat, ri.ToString ());
				if (IdeApp.Workspace.IsOpen)
					str += " - " + ctrlModText;

				var cmd = new CommandInfo (commandText) {
					Icon = icon,
					Description = str,
				};

				info.Add (cmd, ri.FileName);
				i++;
			}
		}
		protected override void Run (object dataItem)
		{
			string filename = (string)dataItem;
			Gdk.ModifierType mtype = GtkWorkarounds.GetCurrentKeyModifiers ();
			bool inWorkspace = (mtype & Gdk.ModifierType.ControlMask) != 0;
			OpenFileHandler.WarnIfWorkspaceItemIsAlreadyOpen (filename);
			IdeApp.Workspace.OpenWorkspaceItem (filename, !inWorkspace);
		}
	}

	// MonoDevelop.Ide.Commands.FileCommands.NewFile
	public class NewFileHandler : CommandHandler
	{
		protected override void Run ()
		{
			using (var dlg = new NewFileDialog (null, null)) // new file seems to fail if I pass the project IdeApp.ProjectOperations.CurrentSelectedProject
				MessageService.ShowCustomDialog (dlg.ToDialog (), IdeServices.DesktopService.GetFocusedTopLevelWindow ());
		}
	}

	// MonoDevelop.Ide.Commands.FileCommands.PrintDocument
	public class PrintHandler : CommandHandler
	{
		protected override void Run ()
		{
			IdeApp.Workbench.ActiveDocument.GetContent<IPrintable> (true).PrintDocument (PrintingSettings.Instance);
		}

		protected override void Update (CommandInfo info)
		{
			info.Enabled = CanPrint ();
		}
		
		internal static bool CanPrint ()
		{
			IPrintable print;
			return IdeApp.Workbench.ActiveDocument != null
				&& (print = IdeApp.Workbench.ActiveDocument.GetContent<IPrintable> ()) != null
				&& print.CanPrint;
		}
	}
	// MonoDevelop.Ide.Commands.FileCommands.PrintPreviewDocument
	public class PrintPreviewHandler : CommandHandler
	{
		protected override void Run ()
		{
			try {
				IdeApp.Workbench.ActiveDocument.GetContent<IPrintable> ().PrintPreviewDocument (PrintingSettings.Instance);
			} catch (Exception e) {
				LoggingService.LogError ("Error while generating the print preview", e);
				MessageService.ShowError (GettextCatalog.GetString ("Error while generating the print preview"), e.Message);
			}
		}

		protected override void Update (CommandInfo info)
		{
			info.Enabled = PrintHandler.CanPrint ();

			//HACK: disable print preview on Win32 because it doesn't work
			if (Platform.IsWindows) {
				info.Enabled = false;
				info.Visible = false;
			}
		}
	}
}
