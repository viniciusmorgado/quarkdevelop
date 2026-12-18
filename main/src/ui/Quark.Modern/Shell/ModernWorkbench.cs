//
// ModernWorkbench.cs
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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Mono.Addins;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Codons;
using MonoDevelop.Ide.Extensions;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Documents;
using MonoDevelop.Ide.Gui.Shell;
using MonoDevelop.Projects;
using Quark.Modern.Hosting;

namespace Quark.Modern.Shell
{
	sealed class ModernWorkbench : IWorkbenchShell, IService, IDisposable
	{
		const string PadsPath = "/MonoDevelop/Ide/Pads";
		const string LayoutsPath = "/MonoDevelop/Ide/WorkbenchLayouts";
		const string Gutter = "6";

		readonly List<PadCodon> padContentCollection = new List<PadCodon> ();
		readonly Dictionary<PadCodon, PadWindow> padWindows = new Dictionary<PadCodon, PadWindow> ();
		readonly List<string> layouts = new List<string> ();
		readonly Dictionary<DockSide, DockFrame> docks = new Dictionary<DockSide, DockFrame> ();
		readonly Dictionary<DockSide, bool> dockVisible = new Dictionary<DockSide, bool> {
			[DockSide.Left] = true,
			[DockSide.Right] = true,
			[DockSide.Bottom] = true,
		};
		readonly Dictionary<DockSide, double> dockSizes = new Dictionary<DockSide, double> {
			[DockSide.Left] = 300,
			[DockSide.Right] = 300,
			[DockSide.Bottom] = 240,
		};
		Grid outer;
		Grid center;
		Grid top;
		GridSplitter leftSplitter;
		GridSplitter rightSplitter;
		GridSplitter bottomSplitter;
		Panel documentPanel;
		Border startPageHost;
		DocumentArea documentArea;
		MainWindow window;
		MainToolbar toolbar;
		ModernStatusBar statusBar;
		IWorkbenchWindow lastActive;
		int activeWindowChangeLock;
		bool initialized;
		bool closing;
		string currentLayout = "";
		readonly Dictionary<PadWindow, DockSide> layoutPads = new Dictionary<PadWindow, DockSide> ();
		Dictionary<DockSide, (bool Visible, PadWindow Current)> docksBeforeLayout;

		public static ModernWorkbench Instance { get; private set; }

		public MainWindow Window => window;

		public DocumentArea Documents => documentArea;

		public MainToolbar Toolbar => toolbar;

		public ModernStatusBar StatusBarView => statusBar;

		public event EventHandler<DockSide> DockVisibilityChanged;

		public event EventHandler ActiveWorkbenchWindowChanged;

		public event EventHandler<WindowReorderedEventArgs> WindowReordered;

		public event EventHandler<NotebookEventArgs> NotebookClosed {
			add { }
			remove { }
		}

		public event EventHandler WorkbenchTabsChanged;

		Task IService.Initialize (ServiceProvider serviceProvider)
		{
			Instance = this;
			LoggingService.LogInfo ("Creating ModernWorkbench");
			window = new MainWindow ();
			statusBar = new ModernStatusBar ();
			documentArea = new DocumentArea ();
			documentArea.CurrentChanged += (sender, args) => OnActiveWindowChanged ();
			documentArea.TabsChanged += (sender, args) => {
				UpdateStartPageVisibility ();
				WorkbenchTabsChanged?.Invoke (this, EventArgs.Empty);
			};
			window.Closing += OnClosing;
			BrandingService.ApplicationNameChanged += (sender, args) => UpdateTitle ();
			return Task.CompletedTask;
		}

		Task IService.Dispose ()
		{
			Dispose ();
			return Task.CompletedTask;
		}

		public void Dispose () => statusBar?.Dispose ();

		public IWorkbenchWindow ActiveWorkbenchWindow => documentArea?.Current;

		public bool Visible {
			get => window != null && window.IsVisible;
			set {
				if (window == null)
					return;
				if (value)
					window.Show ();
				else
					window.Hide ();
			}
		}

		public bool HasToplevelFocus => window != null && window.IsActive;

		public bool HasAnyToplevelFocus => ModernWindows.All.Any (w => w.IsActive);

		public bool FullScreen {
			get => window != null && window.WindowState == WindowState.FullScreen;
			set {
				if (window != null)
					window.WindowState = value ? WindowState.FullScreen : WindowState.Normal;
			}
		}

		public IList<string> Layouts => layouts;

		public string CurrentLayout {
			get => currentLayout;
			set {
				var layout = value ?? "";
				if (layout == currentLayout)
					return;
				currentLayout = layout;
				ApplyLayout ();
			}
		}

		static bool IsLayoutSpecific (PadCodon codon) =>
			codon.DefaultLayouts != null && codon.DefaultLayouts.Count > 0 && !codon.DefaultLayouts.Contains ("*");

		static bool IsInLayout (PadCodon codon, string layout) => !IsLayoutSpecific (codon) || codon.DefaultLayouts.Contains (layout);

		void ApplyLayout ()
		{
			if (outer == null)
				return;
			var entering = layoutPads.Where (p => IsInLayout (p.Key.Codon, currentLayout)).ToList ();
			if (entering.Count > 0)
				docksBeforeLayout ??= docks.Keys.ToDictionary (side => side, side => (dockVisible[side], docks[side].Current));
			foreach (var (pad, side) in layoutPads) {
				var shown = IsInLayout (pad.Codon, currentLayout);
				if (shown && pad.Frame == null)
					DockPad (pad, side);
				else if (!shown && pad.Frame != null)
					UndockPad (pad);
			}
			if (entering.Count > 0) {
				foreach (var group in entering.GroupBy (p => p.Value)) {
					SetDockVisible (group.Key, true);
					docks[group.Key].Select (group.First ().Key);
				}
				return;
			}
			if (docksBeforeLayout == null)
				return;
			foreach (var (side, (visible, current)) in docksBeforeLayout) {
				if (current != null && current.Frame == docks[side])
					docks[side].Select (current);
				SetDockVisible (side, visible);
			}
			docksBeforeLayout = null;
		}

		void DockPad (PadWindow pad, DockSide side)
		{
			docks[side].Add (pad);
			pad.Visible = dockVisible[side];
			UpdateDockLayout (side);
		}

		void UndockPad (PadWindow pad)
		{
			var frame = pad.Frame;
			frame.Remove (pad);
			pad.Frame = null;
			pad.Visible = false;
			UpdateDockLayout (frame.Side);
		}

		public StatusBar StatusBar => statusBar.MainContext;

		public List<PadCodon> PadContentCollection => padContentCollection;

		public MonoDevelop.Components.Window ToplevelWindow => window.ToWindow ();

		public ICustomXmlSerializer Memento {
			get {
				var properties = new Properties ();
				var maximized = window.WindowState == WindowState.Maximized;
				properties.Set ("Maximized", maximized);
				if (!maximized && window.WindowState == WindowState.Normal) {
					properties.Set ("X", window.Position.X);
					properties.Set ("Y", window.Position.Y);
					properties.Set ("Width", (int)window.Width);
					properties.Set ("Height", (int)window.Height);
				}
				foreach (var side in dockSizes.Keys.ToList ()) {
					properties.Set ("Dock." + side + ".Size", (int)CurrentDockSize (side));
					properties.Set ("Dock." + side + ".Visible", dockVisible[side]);
				}
				return properties;
			}
			set {
				if (value is not Properties properties)
					return;
				var width = properties.Get ("Width", 0);
				var height = properties.Get ("Height", 0);
				if (width >= window.MinWidth && height >= window.MinHeight) {
					window.Width = width;
					window.Height = height;
					window.Position = new PixelPoint (properties.Get ("X", 0), properties.Get ("Y", 0));
					window.WindowStartupLocation = WindowStartupLocation.Manual;
				}
				if (properties.Get ("Maximized", false))
					window.WindowState = WindowState.Maximized;
				foreach (var side in dockSizes.Keys.ToList ()) {
					var size = properties.Get ("Dock." + side + ".Size", 0);
					if (size > 80)
						dockSizes[side] = size;
					SetDockVisible (side, properties.Get ("Dock." + side + ".Visible", true));
				}
				ApplyDockSizes ();
			}
		}

		public void Realize ()
		{
		}

		public void InitializeWorkspace ()
		{
			IdeApp.ProjectOperations.CurrentProjectChanged += (sender, args) => UpdateTitle ();
			IdeApp.Workspace.SolutionLoaded += (sender, args) => UpdateStartPageVisibility ();
			IdeApp.Workspace.SolutionUnloaded += (sender, args) => UpdateStartPageVisibility ();
			var commands = IdeApp.CommandService;
			ModernWindows.SetMain (window, commands);
			commands.SetRootWindow (window.ToWindow ());
			CommandMenus.TrackFocus (window);
			window.SetMenu (CommandMenus.CreateMenuBar (commands));
			AddinManager.ExtensionChanged += OnExtensionChanged;
			PropertyService.Set ("MonoDevelop.Core.Gui.CurrentWorkbenchLayout", null);
		}

		void OnExtensionChanged (object sender, ExtensionEventArgs args)
		{
			if (args.PathChanged (CommandMenus.MainMenuPath))
				window.SetMenu (CommandMenus.CreateMenuBar (IdeApp.CommandService));
		}

		public void InitializeLayout ()
		{
			AddinManager.AddExtensionNodeHandler (LayoutsPath, OnLayoutsExtensionChanged);
			CreateComponents ();
			AddinManager.AddExtensionNodeHandler (PadsPath, OnPadsExtensionChanged);
			initialized = true;
			UpdateStartPageVisibility ();
			UpdateTitle ();
		}

		void OnLayoutsExtensionChanged (object sender, ExtensionNodeEventArgs args)
		{
			var name = ((LayoutExtensionNode)args.ExtensionNode).Name;
			if (args.Change == ExtensionChange.Add)
				layouts.Add (name);
			else
				layouts.Remove (name);
		}

		void OnPadsExtensionChanged (object sender, ExtensionNodeEventArgs args)
		{
			if (args.Change == ExtensionChange.Add)
				AddPadNode (args.ExtensionNode);
			else
				RemovePadNode (args.ExtensionNode);
		}

		void AddPadNode (ExtensionNode node)
		{
			if (node is PadCodon pad)
				AddPad (pad, false);
			else if (node is CategoryNode) {
				foreach (ExtensionNode child in node.GetChildNodes ())
					AddPadNode (child);
			}
		}

		void RemovePadNode (ExtensionNode node)
		{
			if (node is PadCodon pad)
				RemovePad (pad);
			else if (node is CategoryNode) {
				foreach (ExtensionNode child in node.GetChildNodes ())
					RemovePadNode (child);
			}
		}

		void CreateComponents ()
		{
			toolbar = new MainToolbar (this);
			IdeApp.CommandService.RegisterCommandBar (toolbar);
			docks[DockSide.Left] = CreateDock (DockSide.Left);
			docks[DockSide.Right] = CreateDock (DockSide.Right);
			docks[DockSide.Bottom] = CreateDock (DockSide.Bottom);

			startPageHost = new Border { IsVisible = false };
			documentPanel = new Panel { Children = { documentArea, startPageHost } };
			var documentFrame = new Border {
				CornerRadius = new CornerRadius (6),
				BorderThickness = new Thickness (1),
				ClipToBounds = true,
				Child = documentPanel,
			};
			documentFrame.Bind (Border.BorderBrushProperty, documentFrame.GetResourceObservable ("Brush.Border.Subtle"));
			documentFrame.Bind (Border.BackgroundProperty, documentFrame.GetResourceObservable ("Brush.Surface.Editor"));

			top = new Grid { ColumnDefinitions = new ColumnDefinitions ($"*,{Gutter},{dockSizes[DockSide.Right]}") };
			top.Children.Add (documentFrame);
			rightSplitter = Splitter (GridResizeDirection.Columns);
			Grid.SetColumn (rightSplitter, 1);
			top.Children.Add (rightSplitter);
			Grid.SetColumn (docks[DockSide.Right], 2);
			top.Children.Add (docks[DockSide.Right]);

			center = new Grid { RowDefinitions = new RowDefinitions ($"*,{Gutter},{dockSizes[DockSide.Bottom]}") };
			center.Children.Add (top);
			bottomSplitter = Splitter (GridResizeDirection.Rows);
			Grid.SetRow (bottomSplitter, 1);
			center.Children.Add (bottomSplitter);
			Grid.SetRow (docks[DockSide.Bottom], 2);
			center.Children.Add (docks[DockSide.Bottom]);

			outer = new Grid {
				ColumnDefinitions = new ColumnDefinitions ($"{dockSizes[DockSide.Left]},{Gutter},*"),
				Margin = new Thickness (6, 6, 6, 0),
			};
			outer.Children.Add (docks[DockSide.Left]);
			leftSplitter = Splitter (GridResizeDirection.Columns);
			Grid.SetColumn (leftSplitter, 1);
			outer.Children.Add (leftSplitter);
			Grid.SetColumn (center, 2);
			outer.Children.Add (center);

			window.SetToolbar (toolbar.Root);
			window.SetBody (outer);
			window.SetStatusBar (statusBar.Root);
			foreach (var side in docks.Keys)
				UpdateDockLayout (side);
		}

		DockFrame CreateDock (DockSide side)
		{
			var frame = new DockFrame (side);
			frame.CollapseRequested += (sender, args) => SetDockVisible (side, false);
			frame.VisibilityChanged += (sender, args) => UpdateDockLayout (side);
			return frame;
		}

		static GridSplitter Splitter (GridResizeDirection direction) => new GridSplitter {
			ResizeDirection = direction,
			Background = Avalonia.Media.Brushes.Transparent,
		};

		public bool IsDockVisible (DockSide side) => dockVisible[side];

		public void SetDockVisible (DockSide side, bool visible)
		{
			if (dockVisible[side] == visible)
				return;
			if (!visible)
				dockSizes[side] = CurrentDockSize (side);
			dockVisible[side] = visible;
			UpdateDockLayout (side);
			DockVisibilityChanged?.Invoke (this, side);
		}

		internal double GetDockSize (DockSide side) => CurrentDockSize (side);

		internal void SetDockSize (DockSide side, double size)
		{
			dockSizes[side] = size;
			UpdateDockLayout (side);
		}

		double CurrentDockSize (DockSide side)
		{
			if (outer == null || !dockVisible[side] || !docks[side].IsVisible)
				return dockSizes[side];
			var actual = side switch {
				DockSide.Left => outer.ColumnDefinitions[0].ActualWidth,
				DockSide.Right => top.ColumnDefinitions[2].ActualWidth,
				_ => center.RowDefinitions[2].ActualHeight,
			};
			return actual > 80 ? actual : dockSizes[side];
		}

		void ApplyDockSizes ()
		{
			foreach (var side in docks.Keys)
				UpdateDockLayout (side);
		}

		void UpdateDockLayout (DockSide side)
		{
			if (outer == null)
				return;
			var frame = docks[side];
			var shown = dockVisible[side] && frame.Pads.Count > 0;
			frame.IsVisible = shown;
			var size = shown ? new GridLength (dockSizes[side]) : new GridLength (0);
			var gutter = shown ? new GridLength (6) : new GridLength (0);
			switch (side) {
			case DockSide.Left:
				outer.ColumnDefinitions[0].Width = size;
				outer.ColumnDefinitions[1].Width = gutter;
				leftSplitter.IsVisible = shown;
				break;
			case DockSide.Right:
				top.ColumnDefinitions[2].Width = size;
				top.ColumnDefinitions[1].Width = gutter;
				rightSplitter.IsVisible = shown;
				break;
			default:
				center.RowDefinitions[2].Height = size;
				center.RowDefinitions[1].Height = gutter;
				bottomSplitter.IsVisible = shown;
				break;
			}
			foreach (var pad in frame.Pads)
				pad.Visible = shown;
		}

		static DockSide? SideFor (PadCodon codon)
		{
			var placement = codon.DefaultPlacement ?? "";
			if (placement.Contains ("Bottom", StringComparison.OrdinalIgnoreCase))
				return DockSide.Bottom;
			if (placement.StartsWith ("Right", StringComparison.OrdinalIgnoreCase) || placement.Contains ("/Right"))
				return DockSide.Right;
			if (placement.StartsWith ("Left", StringComparison.OrdinalIgnoreCase) || placement.Contains ("/Left"))
				return DockSide.Left;
			if (placement.Contains ("Center", StringComparison.OrdinalIgnoreCase))
				return DockSide.Bottom;
			return null;
		}

		public Task<IWorkbenchWindow> ShowView (DocumentController controller, IShellNotebook notebook, object viewCommandHandler)
		{
			var tab = documentArea.Add (controller, viewCommandHandler);
			controller.DocumentTitleChanged += (sender, args) => UpdateTitle ();
			controller.HasUnsavedChangesChanged += (sender, args) => UpdateTitle ();
			if (documentArea.Current == null)
				documentArea.Select (tab);
			OnActiveWindowChanged ();
			return Task.FromResult<IWorkbenchWindow> (tab);
		}

		public void CloseView (IWorkbenchWindow view, bool animate)
		{
			if (view is not DocumentTab tab)
				return;
			try {
				LockActiveWindowChangeEvent ();
				documentArea.Remove (tab);
			} finally {
				UnlockActiveWindowChangeEvent ();
			}
		}

		public void Present ()
		{
			if (window == null)
				return;
			if (!window.IsVisible)
				window.Show ();
			if (window.WindowState == WindowState.Minimized)
				window.WindowState = WindowState.Normal;
			window.Activate ();
		}

		public void Hide () => window?.Hide ();

		public void Deiconify ()
		{
			if (window != null && window.WindowState == WindowState.Minimized)
				window.WindowState = WindowState.Normal;
		}

		public void Close ()
		{
			if (initialized) {
				try {
					IdeApp.Preferences.WorkbenchMemento.Value = (Properties)Memento;
				} catch (Exception e) {
					LoggingService.LogInternalError ("Error while storing the workbench preferences.", e);
				}
				foreach (var pad in padContentCollection.Where (p => p.Initialized)) {
					try {
						pad.PadContent.Dispose ();
					} catch (Exception ex) {
						LoggingService.LogInternalError ("Failed to dispose pad " + pad.PadId, ex);
					}
				}
			}
			closing = true;
			window?.Close ();
		}

		void OnClosing (object sender, WindowClosingEventArgs e)
		{
			if (closing)
				return;
			e.Cancel = true;
			Dispatcher.UIThread.Post (() => IdeApp.Exit ().Ignore ());
		}

		public void GrabDesktopFocus () => window?.Activate ();

		public bool ConfirmCloseDirtyFiles ()
		{
			var dirty = IdeApp.Workbench.Documents.Where (d => d.IsDirty).ToList ();
			if (dirty.Count == 0)
				return true;
			var names = string.Join ("\n", dirty.Select (d => "• " + d.Name));
			var save = new AlertButton (GettextCatalog.GetString ("Save All"));
			var discard = new AlertButton (GettextCatalog.GetString ("Close Without Saving"));
			var result = MessageService.GenericAlert (
				window.ToWindow (),
				MonoDevelop.Ide.Gui.Stock.Warning,
				GettextCatalog.GetString ("Save changes before closing?"),
				GettextCatalog.GetString ("The following files have unsaved changes:\n{0}", names),
				AlertButton.Cancel, discard, save);
			if (result == save) {
				foreach (var document in dirty)
					document.Save ().Ignore ();
				return true;
			}
			return result == discard;
		}

		public void DeleteLayout (string name) => layouts.Remove (name);

		public void ToggleFullViewMode ()
		{
			var anyVisible = dockVisible.Values.Any (v => v);
			foreach (var side in docks.Keys.ToList ())
				SetDockVisible (side, !anyVisible);
		}

		public void ShowPad (PadCodon content) => AddPad (content, true);

		public void AddPad (PadCodon content) => AddPad (content, false);

		void AddPad (PadCodon content, bool show)
		{
			if (padWindows.TryGetValue (content, out var existing)) {
				if (show)
					ActivatePad (existing, false);
				return;
			}
			RegisterPad (content);
			var side = SideFor (content);
			var padWindow = new PadWindow (content);
			padWindows[content] = padWindow;
			if (side == null)
				return;
			if (IsLayoutSpecific (content))
				layoutPads[padWindow] = side.Value;
			if (IsInLayout (content, currentLayout)) {
				docks[side.Value].Add (padWindow);
				padWindow.Visible = dockVisible[side.Value];
			}
			if (show)
				ActivatePad (padWindow, false);
		}

		void RegisterPad (PadCodon content)
		{
			if (content.HasId) {
				var label = content.Label.Length > 0 ? content.Label : "";
				var command = new ActionCommand ("Pad|" + content.PadId, label, null) {
					DefaultHandler = new PadActivationHandler (this, content),
					Category = GettextCatalog.GetString ("View (Pads)"),
				};
				command.Description = GettextCatalog.GetString ("Show {0}", command.Text);
				IdeApp.CommandService.RegisterCommand (command);
			}
			padContentCollection.Add (content);
		}

		public void RemovePad (PadCodon codon)
		{
			if (codon.HasId) {
				var command = IdeApp.CommandService.GetCommand (codon.Id);
				if (command != null)
					IdeApp.CommandService.UnregisterCommand (command);
			}
			padContentCollection.Remove (codon);
			if (padWindows.TryGetValue (codon, out var padWindow)) {
				layoutPads.Remove (padWindow);
				padWindow.Frame?.Remove (padWindow);
				padWindow.Destroy ();
				padWindows.Remove (codon);
			}
		}

		public IPadWindow GetPadWindow (PadCodon content) => padWindows.TryGetValue (content, out var window) ? window : null;

		public void BringToFront (PadCodon content) => BringToFront (content, false);

		public void BringToFront (PadCodon content, bool giveFocus)
		{
			if (!padWindows.ContainsKey (content))
				AddPad (content, false);
			if (padWindows.TryGetValue (content, out var padWindow))
				ActivatePad (padWindow, giveFocus);
		}

		void ActivatePad (PadWindow padWindow, bool giveFocus)
		{
			if (padWindow.Frame == null && layoutPads.TryGetValue (padWindow, out var layoutSide))
				DockPad (padWindow, layoutSide);
			var frame = padWindow.Frame;
			if (frame == null) {
				Unavailable.Notify (padWindow.Codon.Label);
				return;
			}
			SetDockVisible (frame.Side, true);
			padWindow.Activate (giveFocus);
		}

		public void ShowCommandBar (string barId) => toolbar?.ShowCommandBar (barId);

		public void HideCommandBar (string barId) => toolbar?.HideCommandBar (barId);

		public void ReorderTab (int oldPlacement, int newPlacement)
		{
			documentArea.Reorder (oldPlacement, newPlacement);
			WindowReordered?.Invoke (this, new WindowReorderedEventArgs { OldPosition = oldPlacement, NewPosition = newPlacement });
		}

		public void LockActiveWindowChangeEvent () => activeWindowChangeLock++;

		public void UnlockActiveWindowChangeEvent ()
		{
			activeWindowChangeLock--;
			OnActiveWindowChanged ();
		}

		void OnActiveWindowChanged ()
		{
			if (activeWindowChangeLock > 0 || lastActive == ActiveWorkbenchWindow)
				return;
			lastActive = ActiveWorkbenchWindow;
			if (lastActive != null)
				HideStartPage ();
			UpdateTitle ();
			ActiveWorkbenchWindowChanged?.Invoke (this, EventArgs.Empty);
		}

		public void ShowStartPage (StartPage page)
		{
			if (startPageHost == null)
				return;
			startPageHost.Child = page;
			UpdateStartPageVisibility ();
		}

		public void HideStartPage ()
		{
			if (startPageHost != null)
				startPageHost.Child = null;
			UpdateStartPageVisibility ();
		}

		void UpdateStartPageVisibility ()
		{
			if (startPageHost == null)
				return;
			var empty = documentArea.Tabs.Count == 0;
			if (empty && startPageHost.Child == null && !IdeApp.Workspace.IsOpen)
				startPageHost.Child = new StartPage ();
			startPageHost.IsVisible = empty && startPageHost.Child != null && !IdeApp.Workspace.IsOpen;
			documentArea.IsVisible = !startPageHost.IsVisible;
		}

		void UpdateTitle ()
		{
			if (window == null)
				return;
			var app = BrandingService.ApplicationLongName;
			var controller = documentArea?.Current?.Controller;
			var solution = IdeApp.ProjectOperations.CurrentSelectedSolution;
			var parts = new List<string> ();
			if (controller != null)
				parts.Add (controller.DocumentTitle + (controller.HasUnsavedChanges ? "*" : ""));
			if (solution != null)
				parts.Add (solution.Name);
			parts.Add (app);
			window.Title = string.Join (" – ", parts);
		}

		public void StoreUserPreferences (Workbench workbench, UserPreferencesEventArgs args)
		{
			var prefs = new WorkbenchUserPrefs ();
			foreach (var tab in documentArea.Tabs) {
				var document = tab.Document;
				if (document == null || string.IsNullOrEmpty (document.FileName))
					continue;
				var path = (string)document.OriginalFileName ?? document.FileName;
				prefs.Files.Add (new DocumentUserPrefs { FileName = FileService.AbsoluteToRelativePath (args.Item.BaseDirectory, path) });
			}
			foreach (Pad pad in workbench.Pads) {
				var memento = pad.GetMementoCapable ()?.Memento;
				if (memento == null)
					continue;
				var writer = new StringWriter ();
				memento.WriteTo (new XmlTextWriter (writer));
				var doc = new XmlDocument ();
				doc.LoadXml (writer.ToString ());
				prefs.Pads.Add (new PadUserPrefs { Id = pad.Id, State = doc.DocumentElement });
			}
			if (workbench.ActiveDocument != null)
				prefs.ActiveDocument = FileService.AbsoluteToRelativePath (args.Item.BaseDirectory, workbench.ActiveDocument.FileName);
			args.Properties.SetValue ("MonoDevelop.Ide.Workbench", prefs);
		}

		public async Task LoadUserPreferences (Workbench workbench, UserPreferencesEventArgs args)
		{
			var prefs = args.Properties.GetValue<WorkbenchUserPrefs> ("MonoDevelop.Ide.Workbench");
			if (prefs == null)
				return;
			try {
				workbench.LockActiveWindowChangeEvent ();
				FilePath baseDir = args.Item.BaseDirectory;
				var opened = new List<(Document Document, string FileName)> ();
				using (var monitor = workbench.ProgressMonitors.GetStatusProgressMonitor (GettextCatalog.GetString ("Loading workspace documents"), MonoDevelop.Ide.Gui.Stock.StatusSolutionOperation, true)) {
					foreach (var file in prefs.Files.Distinct (new DocumentUserPrefsFilenameComparer ())) {
						string fileName = baseDir.Combine (file.FileName).FullPath;
						if (workbench.GetDocument (fileName) != null || !File.Exists (fileName))
							continue;
						var document = await workbench.DocumentManager.BatchOpenDocument (monitor, fileName, null, file.Line, file.Column, documentArea);
						if (document != null)
							opened.Add ((document, fileName));
					}
				}
				foreach (var padPrefs in prefs.Pads) {
					var pad = workbench.Pads.FirstOrDefault (p => p.Id == padPrefs.Id);
					pad?.InternalContent.SetPreferences (padPrefs);
				}
				var current = prefs.ActiveDocument != null ? (string)baseDir.Combine (prefs.ActiveDocument).FullPath : null;
				var active = opened.FirstOrDefault (o => o.FileName == current).Document ?? opened.FirstOrDefault ().Document;
				active?.Select ();
			} finally {
				workbench.UnlockActiveWindowChangeEvent ();
			}
		}

		sealed class PadActivationHandler : CommandHandler
		{
			readonly ModernWorkbench workbench;
			readonly PadCodon pad;

			public PadActivationHandler (ModernWorkbench workbench, PadCodon pad)
			{
				this.workbench = workbench;
				this.pad = pad;
			}

			protected override void Run () => workbench.BringToFront (pad, true);
		}
	}
}
