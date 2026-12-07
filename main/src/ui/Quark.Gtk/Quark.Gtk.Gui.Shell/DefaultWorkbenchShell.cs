//
// DefaultWorkbenchShell.cs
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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.VisualStudio.Text.Editor;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.Docking;
using Quark.Gtk.Components.Docking;
using Quark.Gtk.Components.DockNotebook;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Ide.Gui.Shell;
using Quark.Gtk.Gui.Shell;

namespace Quark.Gtk.Gui
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide.Gui;
	using MonoDevelop.Ide;

	internal partial class DefaultWorkbench : IWorkbenchShell
	{
		bool IWorkbenchShell.HasAnyToplevelFocus {
			get {
				var windows = Gtk.Window.ListToplevels ();
				var toplevel = windows.FirstOrDefault (x => x.HasToplevelFocus);
				if (toplevel == null)
					return false;
				if (toplevel == this)
					return true;
#if WIN32
				var app = System.Windows.Application.Current;
				if (app != null) {
					var wpfWindow = app.Windows.OfType<System.Windows.Window>().SingleOrDefault (x => x.IsActive);
					if (wpfWindow != null)
						return true;
				}
#endif
				var dock = toplevel as DockFloatingWindow;
				return dock != null && dock.DockParent == this;
			}
		}

		Window IWorkbenchShell.ToplevelWindow => this.ToWindow ();

		void IWorkbenchShell.GrabDesktopFocus ()
		{
			IdeServices.DesktopService.GrabDesktopFocus (this);
		}

		bool IWorkbenchShell.ConfirmCloseDirtyFiles ()
		{
			using (var dlg = new DirtyFilesDialog ()) {
				dlg.Modal = true;
				if (MessageService.ShowCustomDialog (dlg.ToDialog (), this.ToWindow ()) != (int)Gtk.ResponseType.Ok)
					return false;
			}
			return true;
		}

		void IWorkbenchShell.ShowCommandBar (string barId)
		{
			Toolbar.ShowCommandBar (barId);
		}

		void IWorkbenchShell.HideCommandBar (string barId)
		{
			Toolbar.HideCommandBar (barId);
		}

		void IWorkbenchShell.ReorderTab (int oldPlacement, int newPlacement)
		{
			ReorderTab (oldPlacement, newPlacement);
		}

		void IWorkbenchShell.StoreUserPreferences (Workbench workbench, UserPreferencesEventArgs args)
		{
			WorkbenchUserPrefs prefs = new WorkbenchUserPrefs ();
			var nbId = 0;
			var fwId = 1;

			foreach (var window in DockWindow.GetAllWindows ()) {
				int x, y;
				window.GetPosition (out x, out y);
				var fwp = new FloatingWindowUserPrefs {
					WindowId = fwId,
					X = x,
					Y = y,
					Width = window.Allocation.Width,
					Height = window.Allocation.Height
				};

				foreach (var nb in window.Container.GetNotebooks ())
					AddNotebookDocuments (args, fwp.Files, nb, nbId++);

				if (fwp.Files.Count > 0) {
					prefs.FloatingWindows.Add (fwp);
					fwId++;
				}
			}

			var mainContainer = TabControl.Container;

			foreach (var nb in mainContainer.GetNotebooks ())
				AddNotebookDocuments (args, prefs.Files, nb, nbId++);

			foreach (Pad pad in workbench.Pads) {
				IMementoCapable mc = pad.GetMementoCapable ();
				if (mc != null) {
					ICustomXmlSerializer mem = mc.Memento;
					if (mem != null) {
						PadUserPrefs data = new PadUserPrefs ();
						data.Id = pad.Id;
						StringWriter w = new StringWriter ();
						XmlTextWriter tw = new XmlTextWriter (w);
						mem.WriteTo (tw);
						XmlDocument doc = new XmlDocument ();
						doc.LoadXml (w.ToString ());
						data.State = doc.DocumentElement;
						prefs.Pads.Add (data);
					}
				}
			}

			if (workbench.ActiveDocument != null)
				prefs.ActiveDocument = FileService.AbsoluteToRelativePath (args.Item.BaseDirectory, workbench.ActiveDocument.FileName);

			args.Properties.SetValue ("MonoDevelop.Ide.Workbench", prefs);
		}

		static void AddNotebookDocuments (UserPreferencesEventArgs args, List<DocumentUserPrefs> files, DockNotebook notebook, int notebookId)
		{
			foreach (var tab in notebook.Tabs) {
				var sdiwindow = (SdiWorkspaceWindow)tab.Content;
				var document = sdiwindow.Document;
				if (!String.IsNullOrEmpty (document.FileName)) {
					var dp = CreateDocumentPrefs (args, document);
					dp.NotebookId = notebookId;
					dp.IsPinned = tab.IsPinned;
					files.Add (dp);
				}
			}
		}

		static DocumentUserPrefs CreateDocumentPrefs (UserPreferencesEventArgs args, Document document)
		{
			string path = (string)document.OriginalFileName ?? document.FileName;

			var dp = new DocumentUserPrefs ();
			dp.FileName = FileService.AbsoluteToRelativePath (args.Item.BaseDirectory, path);
			if (document.GetContent<ITextView> () is ITextView view) {
				var pos = view.Caret.Position.BufferPosition;
				var line = pos.Snapshot.GetLineFromPosition (pos.Position);
				dp.Line = line.LineNumber + 1;
				dp.Column = pos.Position - line.Start + 1;
			}

			try {
				var tab = ((SdiWorkspaceWindow)document.Window).DockNotebookTab;
				if (tab != null) {
					dp.IsPinned = tab.IsPinned;
				}
			} catch (Exception ex) {
				LoggingService.LogInternalError (ex);
			}

			return dp;
		}

		async Task IWorkbenchShell.LoadUserPreferences (Workbench workbench, UserPreferencesEventArgs args)
		{
			WorkbenchUserPrefs prefs = args.Properties.GetValue<WorkbenchUserPrefs> ("MonoDevelop.Ide.Workbench");
			if (prefs == null)
				return;

			try {
				IdeApp.Workbench.LockActiveWindowChangeEvent ();
				IdeServices.NavigationHistoryService.LogActiveDocument ();

				var docViews = new List<Tuple<Document, string>> ();
				FilePath baseDir = args.Item.BaseDirectory;
				var floatingWindows = new List<DockWindow> ();

				using (ProgressMonitor pm = workbench.ProgressMonitors.GetStatusProgressMonitor (GettextCatalog.GetString ("Loading workspace documents"), Stock.StatusSolutionOperation, true)) {

					var docList = prefs.Files.Distinct (new DocumentUserPrefsFilenameComparer ()).OrderBy (d => d.NotebookId).ToList ();
					await OpenDocumentsInContainer (workbench, pm, baseDir, docViews, docList, TabControl.Container);

					foreach (var fw in prefs.FloatingWindows) {
						var dockWindow = new DockWindow ();
						dockWindow.Move (fw.X, fw.Y);
						dockWindow.Resize (fw.Width, fw.Height);
						docList = fw.Files.Distinct (new DocumentUserPrefsFilenameComparer ()).OrderBy (d => d.NotebookId).ToList ();
						await OpenDocumentsInContainer (workbench, pm, baseDir, docViews, docList, dockWindow.Container);
						floatingWindows.Add (dockWindow);
					}

					// Note: At this point, the progress monitor will be disposed which causes the gtk main-loop to be pumped.
					// This is EXTREMELY important, because without this main-loop pumping action, the next foreach() loop will
					// not cause the Solution tree-view to properly expand, nor will the ActiveDocument be set properly.
				}

				string currentFileName = prefs.ActiveDocument != null ? baseDir.Combine (prefs.ActiveDocument).FullPath : null;

				Document activeDoc = null;
				foreach (var t in docViews) {
					if (t.Item2 == currentFileName)
						activeDoc = t.Item1;
				}

				if (activeDoc == null && docViews.Count > 0)
					activeDoc = docViews[0].Item1;

				foreach (PadUserPrefs pi in prefs.Pads) {
					foreach (Pad pad in IdeApp.Workbench.Pads) {

						if (pi.Id == pad.Id) {
							pad.InternalContent.SetPreferences (pi);
							break;
						}
					}
				}

				foreach (var w in floatingWindows)
					w.ShowAll ();

				if (activeDoc != null) {
					activeDoc.RunWhenLoaded (activeDoc.Select);
				}

			} finally {
				IdeApp.Workbench.UnlockActiveWindowChangeEvent ();
			}
		}

		static async Task<bool> OpenDocumentsInContainer (Workbench workbench, ProgressMonitor pm, FilePath baseDir, List<Tuple<Document, string>> docViews, List<DocumentUserPrefs> list, DockNotebookContainer container)
		{
			int currentNotebook = -1;
			DockNotebook nb = container.GetFirstNotebook ();

			foreach (var doc in list) {
				string fileName = baseDir.Combine (doc.FileName).FullPath;
				if (workbench.GetDocument (fileName) == null && File.Exists (fileName)) {
					if (doc.NotebookId != currentNotebook) {
						if (currentNotebook != -1 || nb == null)
							nb = container.InsertRight (null);
						currentNotebook = doc.NotebookId;
					}
					// TODO: Get the correct project.
					var document = await workbench.DocumentManager.BatchOpenDocument (pm, fileName, null, doc.Line, doc.Column, nb);

					if (document != null) {

						try {
							var tab = ((SdiWorkspaceWindow)document.Window).DockNotebookTab;
							if (tab != null) {
								tab.IsPinned = doc.IsPinned;
							}
						} catch (Exception ex) {
							LoggingService.LogInternalError (ex);
						}

						var t = new Tuple<Document, string> (document, fileName);
						docViews.Add (t);
					}
				}
			}
			return true;
		}
	}
}
