//
// Workbench.cs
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
using System.Linq;
using System.IO;
using System.Xml;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;

using MonoDevelop.Core.Execution;
using MonoDevelop.Projects;
using MonoDevelop.Projects.Text;
using MonoDevelop.Core;
using MonoDevelop.Ide.Codons;
using MonoDevelop.Ide.Gui.Content;
using MonoDevelop.Ide.Gui.Pads;
using MonoDevelop.Ide.Gui.Dialogs;
using MonoDevelop.Ide.Desktop;
using Mono.Addins;
using MonoDevelop.Ide.Projects;
using MonoDevelop.Core.StringParsing;
using MonoDevelop.Ide.Navigation;
using MonoDevelop.Components.Docking;
using System.Text;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Components;
using System.Threading.Tasks;
using System.Collections.Immutable;
using MonoDevelop.Core.Instrumentation;
using MonoDevelop.Ide.Gui.Components;
using MonoDevelop.Ide.Gui.Documents;
using MonoDevelop.Ide.Gui.Shell;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Operations;
using MonoDevelop.Ide.Composition;

namespace MonoDevelop.Ide.Gui
{
	/// <summary>
	/// This is the basic interface to the workspace.
	/// </summary>
	public sealed class Workbench
	{
		IdeProgressMonitorManager monitors;
		DocumentManager documentManager;
		WorkbenchStatusBar statusBar = new WorkbenchStatusBar ();

		ImmutableList<Document> documents = ImmutableList<Document>.Empty;
		IWorkbenchShell workbench;
		PadCollection pads;
		bool fileEventsFrozen;
		bool hasEverBeenShown;

		public event EventHandler<DocumentEventArgs> ActiveDocumentChanged {
			add { documentManager.ActiveDocumentChanged += value; }
			remove { documentManager.ActiveDocumentChanged -= value; }
		}

		public event EventHandler LayoutChanged;
		public event EventHandler GuiLocked;
		public event EventHandler GuiUnlocked;

		internal async Task Initialize (ProgressMonitor monitor)
		{
			monitor.BeginTask (GettextCatalog.GetString ("Initializing Main Window"), 4);
			try {
				monitors = (IdeProgressMonitorManager) await Runtime.GetService<ProgressMonitorManager> ();
				documentManager = await Runtime.GetService<DocumentManager> ();

				await Runtime.GetService<DocumentModelRegistry> ();
				await Runtime.GetService<DocumentControllerService> ();

				Counters.InitializationTracker.Trace ("Creating DefaultWorkbench");
				workbench = (IWorkbenchShell) await Runtime.GetService<IShell> ();
				monitor.Step (1);
				
				workbench.Visible = false;
				workbench.WorkbenchTabsChanged += WorkbenchTabsChanged;
				IdeApp.Workspace.StoringUserPreferences += OnStoringWorkspaceUserPreferences;
				IdeApp.Workspace.LoadingUserPreferences += OnLoadingWorkspaceUserPreferences;
				
				IdeApp.FocusOut += delegate(object o, EventArgs args) {
					if (!fileEventsFrozen) {
						fileEventsFrozen = true;
						FileService.FreezeEvents ();
					}
				};
				IdeApp.FocusIn += delegate(object o, EventArgs args) {
					if (fileEventsFrozen) {
						fileEventsFrozen = false;
						FileService.ThawEvents ();
					}
				};

				pads = null;	// Make sure we get an up to date pad list.
				monitor.Step (1);
			} finally {
				monitor.EndTask ();
			}
		}

		void Realize ()
		{
			Counters.InitializationTracker.Trace ("Realizing Root Window");
			workbench.Realize ();

			Counters.InitializationTracker.Trace ("Initializing monitors");
		}

		[Obsolete ("Use Present () instead")]
		internal void Show ()
		{
			Present ();
		}

		internal void EnsureLayout ()
		{
			if (!hasEverBeenShown) {
				Realize ();
				workbench.InitializeWorkspace ();
				workbench.InitializeLayout ();

				statusBar.Attach (workbench.StatusBar);

				workbench.CurrentLayout = "Solution";

				// now we have an layout set notify it
				if (LayoutChanged != null)
					LayoutChanged (this, EventArgs.Empty);

				Counters.InitializationTracker.Trace ("Loading memento");
				var memento = IdeApp.Preferences.WorkbenchMemento.Value;
				Counters.InitializationTracker.Trace ("Setting memento");
				workbench.Memento = memento;

				hasEverBeenShown = true;
			} else if (!workbench.Visible) {
				// restore memento if the root window has been hidden before
				var memento = IdeApp.Preferences.WorkbenchMemento.Value;
				workbench.Memento = memento;
			}
		}

		internal void EnsureShown ()
		{
			if (!workbench.Visible)
				Present ();
		}

		internal void Hide ()
		{
			if (workbench.Visible) {
				IdeApp.Preferences.WorkbenchMemento.Value = (Properties)workbench.Memento;
				// FIXME: On mac the window can not be hidden while in fullscreen, we should unllscreen first and then hide
				if (Platform.IsMac && IdeServices.DesktopService.GetIsFullscreen (workbench.ToplevelWindow)) {
					return;
				}
				workbench.Hide ();
			}
		}
		
		internal async Task<bool> Close ()
		{
			if (!IdeApp.OnExit ())
				return false;

			await IdeApp.Workspace.SavePreferencesAsync ();

			bool showDirtyDialog = false;

			foreach (var doc in Documents) {
				if (doc.IsDirty) {
					showDirtyDialog = true;
					break;
				}
			}

			if (showDirtyDialog && !workbench.ConfirmCloseDirtyFiles ())
				return false;

			if (!await IdeApp.Workspace.Close (false, false))
				return false;

			var tasks = new List<Task> ();
			foreach (var doc in Documents.ToList ())
				tasks.Add (doc.Close (true));
			await Task.WhenAll (tasks);

			workbench.Close ();

			IdeApp.OnExited ();

			IdeApp.CommandService.Dispose ();

			return true;
		}

		internal DocumentManager DocumentManager => documentManager;

		public ImmutableList<Document> Documents {
			get { return documentManager.Documents; }
		}

		/// <summary>
		/// This is a wrapper for use with AutoTest
		/// </summary>
		internal bool DocumentsDirty {
			get { return Documents.Any (d => d.IsDirty); }
		}

		public Document ActiveDocument => documentManager.ActiveDocument;

		public Document GetDocument (FilePath filePath)
		{
			return documentManager.GetDocument (filePath);
		}

		internal TextReader[] GetDocumentReaders (List<string> filenames)
		{
			// TOTEST
			TextReader [] results = new TextReader [filenames.Count];

			int idx = 0;
			foreach (var f in filenames) {
				var doc = documentManager.Documents.Find (d => d.GetContent<ITextBuffer> () != null && FilePath.PathComparer.Equals (f, d.FileName));
				if (doc != null) {
					results [idx] = new Microsoft.VisualStudio.Platform.NewTextSnapshotToTextReader (doc.GetContent<ITextBuffer> ().CurrentSnapshot);
				} else {
					results [idx] = null;
				}

				idx++;
			}

			return results;
		}

		public PadCollection Pads {
			get {
				if (pads == null) {
					pads = new PadCollection ();
					foreach (PadCodon pc in workbench.PadContentCollection)
						WrapPad (pc);
				}
				return pads;
			}
		}

		internal IWorkbenchShell Shell => workbench;

		/// <summary>
		/// When set to <c>true</c>, opened documents will automatically be reloaded when a change in the underlying
		/// file is detected (unless the document has unsaved changes)
		/// </summary>
		public bool AutoReloadDocuments { get; set; }
		
		/// <summary>
		/// Whether the root window or any undocked part of it has toplevel focus. 
		/// </summary>
		public bool HasToplevelFocus {
			get {
				if (IdeServices.DesktopService.IsModalDialogRunning ())
					return false;
				return workbench.HasAnyToplevelFocus;
			}
		}

		public bool Visible {
			get { return workbench.Visible; }
		}
		
		public void Present ()
		{
			EnsureLayout ();
			// Very important: see https://github.com/mono/monodevelop/pull/6064
			// Otherwise the editor may not be focused on IDE startup and can't be
			// focused even by clicking with the mouse.
			workbench.Visible = true;

			//HACK: window resets its size on Win32 on Present if it was maximized by snapping to top edge of screen
			//partially work around this by avoiding the present call if it's already toplevel
			if (Platform.IsWindows && workbench.HasToplevelFocus)
				return;

			workbench.Deiconify ();
			workbench.Visible = true;

			//FIXME: this should do a "request for attention" dock bounce on MacOS but only in some cases.
			//Doing it for all Present calls is excessive and annoying. Maybe we have too many Present calls...
			//Mono.TextEditor.GtkWorkarounds.PresentWindowWithNotification (RootWindow);
			workbench.Present ();
		}

		public void GrabDesktopFocus ()
		{
			if (!Visible)
				Present ();
			else
				workbench.GrabDesktopFocus ();
		}
				
		public bool FullScreen {
			get { return workbench.FullScreen; }
			set { workbench.FullScreen = value; }
		}
		
		public string CurrentLayout {
			get { return workbench.CurrentLayout; }
			set {
				EnsureLayout ();
				if (value != workbench.CurrentLayout) {
					workbench.CurrentLayout = value;
					if (LayoutChanged != null)
						LayoutChanged (this, EventArgs.Empty);
				}
			}
		}

		public IList<string> Layouts {
			get { return workbench.Layouts; }
		}
		
		public IdeProgressMonitorManager ProgressMonitors {
			get { return monitors; }
		}
		
		public StatusBar StatusBar {
			get {
				return statusBar.MainContext;
			}
		}

		public void ShowCommandBar (string barId)
		{
			workbench.ShowCommandBar (barId);
		}
		
		public void HideCommandBar (string barId)
		{
			workbench.HideCommandBar (barId);
		}

		public void ShowInfoBar (bool inActiveView, InfoBarOptions options)
		{
			IInfoBarHost infoBarHost = null;
			if (inActiveView) {
				// Maybe for pads also? Not sure if we should.
				infoBarHost = IdeApp.Workbench.ActiveDocument?.GetContent<IInfoBarHost> (true);
			}

			if (infoBarHost == null)
				infoBarHost = IdeApp.Workbench.Shell as IInfoBarHost;

			infoBarHost?.AddInfoBar (options);
		}

		public Pad GetPad<T> ()
		{
			foreach (Pad pad in Pads) {
				if (typeof(T).FullName == pad.InternalContent.ClassName)
					return pad;
			}
			return null;
		}		
		
		public void DeleteLayout (string name)
		{
			workbench.DeleteLayout (name);
			if (LayoutChanged != null)
				LayoutChanged (this, EventArgs.Empty);
		}
		
		public void LockGui ()
		{
			if (IdeApp.CommandService.LockAll ()) {
				if (GuiLocked != null)
					GuiLocked (this, EventArgs.Empty);
			}
		}
		
		public void UnlockGui ()
		{
			if (IdeApp.CommandService.UnlockAll ()) {
				if (GuiUnlocked != null)
					GuiUnlocked (this, EventArgs.Empty);
			}
		}
		
		public void SaveAll ()
		{
			ITimeTracker tt = Counters.SaveAllTimer.BeginTiming ();
			try {
				// Make a copy of the list, since it may change during save
				Document[] docs = new Document [Documents.Count];
				Documents.CopyTo (docs, 0);

				foreach (Document doc in docs)
					doc.Save ();
			} finally {
				tt.End ();
			}
		}

		internal async Task<bool> SaveAllDirtyFiles ()
		{
			Document[] docs = Documents.Where (doc => doc.IsDirty).ToArray ();
			if (docs.Length == 0)
				return true;

			foreach (Document doc in docs) {
				AlertButton result = PromptToSaveChanges (doc);
				if (result == AlertButton.Cancel)
					return false;

				if (result == AlertButton.CloseWithoutSave) {
					await doc.Close (true);
					continue;
				}

				await doc.Save ();
				if (doc.IsDirty) {
					doc.Select ();
					return false;
				}
			}
			return true;
		}

		static AlertButton PromptToSaveChanges (Document doc)
		{
			return MessageService.GenericAlert (MonoDevelop.Ide.Gui.Stock.Warning,
				GettextCatalog.GetString ("Save the changes to document '{0}' before creating a new solution?", doc.Name),
				GettextCatalog.GetString ("If you don't save, all changes will be permanently lost."),
				AlertButton.CloseWithoutSave, AlertButton.Cancel, doc.IsNewDocument ? AlertButton.SaveAs : AlertButton.Save);
		}

		public Task CloseAllDocuments (bool leaveActiveDocumentOpen)
		{
			return documentManager.CloseAllDocuments (leaveActiveDocumentOpen);
		}

		internal Pad ShowPad (PadCodon content)
		{
			EnsureLayout ();
			workbench.ShowPad (content);
			return WrapPad (content);
		}

		internal Pad AddPad (PadCodon content)
		{
			EnsureLayout ();
			workbench.AddPad (content);
			return WrapPad (content);
		}

		public Pad AddPad (PadContent padContent, string id, string label, string defaultPlacement, IconId icon)
		{
			return AddPad (new PadCodon (padContent, id, label, defaultPlacement, icon));
		}
		
		public Pad AddPad (PadContent padContent, string id, string label, string defaultPlacement, DockItemStatus defaultStatus, IconId icon)
		{
			return AddPad (new PadCodon (padContent, id, label, defaultPlacement, defaultStatus, icon));
		}
		
		public Pad ShowPad (PadContent padContent, string id, string label, string defaultPlacement, IconId icon)
		{
			return ShowPad (new PadCodon (padContent, id, label, defaultPlacement, icon));
		}
		
		public Pad ShowPad (PadContent padContent, string id, string label, string defaultPlacement, DockItemStatus defaultStatus, IconId icon)
		{
			return ShowPad (new PadCodon (padContent, id, label, defaultPlacement, defaultStatus, icon));
		}

		[Obsolete("Use OpenDocument (FilePath fileName, Project project, bool bringToFront)")]
		public Task<Document> OpenDocument (FilePath fileName, bool bringToFront)
		{
			return OpenDocument (fileName, bringToFront ? OpenDocumentOptions.Default : OpenDocumentOptions.Default & ~OpenDocumentOptions.BringToFront);
		}

		[Obsolete("Use OpenDocument (FilePath fileName, Project project, OpenDocumentOptions options = OpenDocumentOptions.Default)")]
		public Task<Document> OpenDocument (FilePath fileName, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, -1, -1, options, null, null);
		}

		[Obsolete("Use OpenDocument (FilePath fileName, Project project, Encoding encoding, OpenDocumentOptions options = OpenDocumentOptions.Default)")]
		public Task<Document> OpenDocument (FilePath fileName, Encoding encoding, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, -1, -1, options, encoding, null);
		}

		[Obsolete("Use OpenDocument (FilePath fileName, Project project, int line, int column, OpenDocumentOptions options = OpenDocumentOptions.Default)")]
		public Task<Document> OpenDocument (FilePath fileName, int line, int column, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, line, column, options, null, null);
		}

		[Obsolete("Use OpenDocument (FilePath fileName, Project project, int line, int column, Encoding encoding, OpenDocumentOptions options = OpenDocumentOptions.Default)")]
		public Task<Document> OpenDocument (FilePath fileName, int line, int column, Encoding encoding, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, line, column, options, encoding, null);
		}

		[Obsolete("Use OpenDocument (FilePath fileName, Project project, int line, int column, OpenDocumentOptions options, Encoding encoding, IViewDisplayBinding binding)")]
		internal Task<Document> OpenDocument (FilePath fileName, int line, int column, OpenDocumentOptions options, Encoding encoding, DocumentControllerDescription binding)
		{
			var openFileInfo = new FileOpenInformation (fileName, null) {
				Options = options,
				Line = line,
				Column = column,
				DocumentControllerDescription = binding,
				Encoding = encoding
			};
			return documentManager.OpenDocument (openFileInfo);
		}


		public Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, bool bringToFront)
		{
			return OpenDocument (fileName, project, bringToFront ? OpenDocumentOptions.Default : OpenDocumentOptions.Default & ~OpenDocumentOptions.BringToFront);
		}

		public Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, project, -1, -1, options, null, null);
		}

		public Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, Encoding encoding, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, project, -1, -1, options, encoding, null);
		}

		public Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, int line, int column, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, project, line, column, options, null, null);
		}

		public Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, int line, int column, Encoding encoding, OpenDocumentOptions options = OpenDocumentOptions.Default)
		{
			return OpenDocument (fileName, project, line, column, options, encoding, null);
		}

		internal Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, int line, int column, OpenDocumentOptions options, Encoding encoding, DocumentControllerDescription binding)
		{
			var openFileInfo = new FileOpenInformation (fileName, project) {
				Options = options,
				Line = line,
				Column = column,
				DocumentControllerDescription = binding,
				Encoding = encoding
			};
			return documentManager.OpenDocument (openFileInfo);
		}

		internal Task<Document> OpenDocument (FilePath fileName, WorkspaceObject project, int line, int column, OpenDocumentOptions options, Encoding Encoding, DocumentControllerDescription binding, IShellNotebook dockNotebook)
		{
			var openFileInfo = new FileOpenInformation (fileName, project) {
				Options = options,
				Line = line,
				Column = column,
				DocumentControllerDescription = binding,
				Encoding = Encoding,
				DockNotebook = dockNotebook
			};

			return documentManager.OpenDocument (openFileInfo);
		}

		public Task<Document> OpenDocument (FileOpenInformation info)
		{
			return documentManager.OpenDocument (info);
		}

		public Task<Document> OpenDocument (DocumentController content, bool bringToFront = true)
		{
			return documentManager.OpenDocument (content, bringToFront);
		}

		public Task<Document> OpenDocument (ModelDescriptor modelDescriptor, DocumentControllerRole? role = null, bool bringToFront = true)
		{
			return documentManager.OpenDocument (modelDescriptor, role, bringToFront);
		}

		public void ToggleMaximize ()
		{
			workbench.ToggleFullViewMode ();
		}

		public Task<Document> NewDocument (string defaultName, string mimeType, string content)
		{
			return documentManager.NewDocument (defaultName, mimeType, content);
		}
		
		public Task<Document> NewDocument (string defaultName, string mimeType, Stream content)
		{
			return documentManager.NewDocument (defaultName, mimeType, content);
		}

		public StringTagModelDescription GetStringTagModelDescription ()
		{
			StringTagModelDescription model = new StringTagModelDescription ();
			model.Add (typeof (Project));
			model.Add (typeof (Solution));
			model.Add (typeof (DotNetProjectConfiguration));
			model.Add (typeof (Workbench));
			return model;
		}
		
		public StringTagModel GetStringTagModel ()
		{
			StringTagModel source = new StringTagModel ();
			source.Add (this);
			if (IdeApp.ProjectOperations.CurrentSelectedSolutionItem != null)
				source.Add (IdeApp.ProjectOperations.CurrentSelectedSolutionItem.GetStringTagModel (IdeApp.Workspace.ActiveConfiguration));
			else if (IdeApp.ProjectOperations.CurrentSelectedWorkspaceItem != null)
				source.Add (IdeApp.ProjectOperations.CurrentSelectedWorkspaceItem.GetStringTagModel ());
			return source;
		}
		
		internal void ShowNext ()
		{
			// Shows the next item in a pad that implements ILocationListPad.
			
			if (activeLocationList != null) {
				NavigationPoint next = activeLocationList.GetNextLocation ();
				if (next != null)
					next.ShowDocument ();
			}
		}
		
		internal void ShowPrevious ()
		{
			// Shows the previous item in a pad that implements ILocationListPad.
			
			if (activeLocationList != null) {
				NavigationPoint next = activeLocationList.GetPreviousLocation ();
				if (next != null)
					next.ShowDocument ();
			}
		}
		
		ILocationList activeLocationList;
		
		public ILocationList ActiveLocationList {
			get {
				return activeLocationList;
			}
			set {
				activeLocationList = value;
			}
		}
		
		Pad WrapPad (PadCodon padContent)
		{
			if (pads == null) {
				foreach (Pad p in Pads) {
					if (p.InternalContent == padContent)
						return p;
				}
			}
			Pad pad = new Pad (workbench, padContent);
			Pads.Add (pad);
			pad.Window.PadDestroyed += delegate {
				Pads.Remove (pad);
			};
			return pad;
		}
		
		void OnStoringWorkspaceUserPreferences (object s, UserPreferencesEventArgs args)
		{
			workbench.StoreUserPreferences (this, args);
		}

		async Task OnLoadingWorkspaceUserPreferences (object s, UserPreferencesEventArgs args)
		{
			await workbench.LoadUserPreferences (this, args);
		}

		internal Pad FindPad (PadContent padContent)
		{
			foreach (Pad pad in Pads)
				if (pad.Content == padContent)
					return pad;
			return null;
		}

		internal void ReorderTab (int oldPlacement, int newPlacement)
		{
			workbench.ReorderTab (oldPlacement, newPlacement);
		}

		internal void LockActiveWindowChangeEvent ()
		{
			workbench.LockActiveWindowChangeEvent ();
		}

		internal void UnlockActiveWindowChangeEvent ()
		{
			workbench.UnlockActiveWindowChangeEvent ();
		}

		public event EventHandler<DocumentEventArgs> DocumentOpened {
			add { documentManager.DocumentOpened += value; }
			remove { documentManager.DocumentOpened -= value; }
		}

		public event EventHandler<DocumentEventArgs> DocumentClosed {
			add { documentManager.DocumentClosed += value; }
			remove { documentManager.DocumentClosed -= value; }
		}

		public event DocumentCloseAsyncEventHandler DocumentClosing {
			add { documentManager.DocumentClosing += value; }
			remove { documentManager.DocumentClosing -= value; }
		}

		public void ReparseOpenDocuments ()
		{
			foreach (var doc in Documents) {
				var ctx = doc.DocumentContext;
				if (ctx?.ParsedDocument != null)
					ctx.ReparseDocument ();
			}
		}

		System.Timers.Timer tabsChangedTimer;

		void DisposeTimerAndSave (object o, EventArgs e)
		{
			Runtime.RunInMainThread (() => {
				tabsChangedTimer.Stop ();
				tabsChangedTimer.Elapsed -= DisposeTimerAndSave;
				tabsChangedTimer.Dispose ();
				tabsChangedTimer = null;

				IdeApp.Workspace.SavePreferences ();
			});
		}

		void WorkbenchTabsChanged (object sender, EventArgs ev)
		{
			if (tabsChangedTimer != null) {
				// Timer already started, and we want to allow it to complete
				// so it can't be interrupted by triggering WorkbenchTabsChanged
				// every few seconds.
				return;
			}

			tabsChangedTimer = new System.Timers.Timer (10000);
			tabsChangedTimer.AutoReset = false;
			tabsChangedTimer.Elapsed += DisposeTimerAndSave;
			tabsChangedTimer.Start ();
		}
	}
}
