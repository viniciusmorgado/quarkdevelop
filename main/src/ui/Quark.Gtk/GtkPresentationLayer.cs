//
// GtkPresentationLayer.cs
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
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.Commands;
using MonoDevelop.Components.Extensions;
using Quark.Gtk.Components.Extensions;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Ide.Gui.Shell;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	public sealed class GtkPresentationLayer : IPresentationLayer
	{
		public string Id => "Gtk";

		public string AddinRegistryName => null;

		public void HandleUnhandledExceptions (Action<Exception, bool> handler)
		{
			GLib.ExceptionManager.UnhandledException += delegate (GLib.UnhandledExceptionArgs args) {
				handler ((Exception)args.ExceptionObject, args.IsTerminating);
			};
		}

		public void InitializeTypeSystem ()
		{
			GLib.GType.Init ();
		}

		public void InitializeToolkit (string programName, ref string[] args)
		{
			IdeTheme.InitializeGtk (programName, ref args);
		}

		public void EnableToolkitLogging ()
		{
			GLibLogging.Enabled = true;
		}

		public string ToolkitVersion => "GTK+ " + GtkDesktopHost.Instance.ToolkitVersion;

		public void InitializeXwt ()
		{
			FilePath p = typeof (GtkPresentationLayer).Assembly.Location;
			Runtime.LoadAssemblyFrom (p.ParentDirectory.Combine ("Xwt.Gtk3.dll"));
			Xwt.Application.InitializeAsGuest (Xwt.ToolkitType.Gtk3);
			Xwt.Toolkit.CurrentEngine.RegisterBackend<IExtendedTitleBarWindowBackend, GtkExtendedTitleBarWindowBackend> ();
			Xwt.Toolkit.CurrentEngine.RegisterBackend<IExtendedTitleBarDialogBackend, GtkExtendedTitleBarDialogBackend> ();
			IdeTheme.SetupXwtTheme ();

			if (Platform.IsWindows && GtkWorkarounds.GtkMinorVersion >= 16) {
				var settings = Gtk.Settings.Default;
				var val = GtkWorkarounds.GetProperty (settings, "gtk-im-module");
				if (string.IsNullOrEmpty (val.Val as string))
					GtkWorkarounds.SetProperty (settings, "gtk-im-module", new GLib.Value ("ime"));
			}
		}

		public IMainLoop CreateMainLoop ()
		{
			return new GtkMainLoop ();
		}

		public Func<System.Threading.Tasks.Task> StartSmokeTest (ref string[] args)
		{
			return SmokeTest.Start (ref args).RunAsync;
		}

		public static void RegisterHosts ()
		{
			NativeHosts.Initialize (new GtkPresentationLayer ());
		}

		public INativeWidgetHost NativeWidgetHost => GtkNativeWidgetHost.Instance;

		public IDialogHost DialogHost => GtkDialogHost.Instance;

		public IKeyboardHost KeyboardHost => GtkKeyboardHost.Instance;

		public ICommandHost CommandHost => Quark.Gtk.Components.Commands.GtkCommandHost.Instance;

		public IDesktopHost DesktopHost => GtkDesktopHost.Instance;

		ICompletionHost IPresentationLayer.CompletionHost => GtkCompletionHost.Instance;

		IEditorHost IPresentationLayer.EditorHost => GtkEditorHost.Instance;

		IWelcomePageHost IPresentationLayer.WelcomePageHost => GtkWelcomePageHost.Instance;

		IImageHost IPresentationLayer.ImageHost => GtkImageHost.Instance;

		IThemeHost IPresentationLayer.ThemeHost => GtkThemeHost.Instance;

		ISolutionPadHost IPresentationLayer.SolutionPadHost { get; } = new GtkSolutionPadHost ();

		public void RegisterServices ()
		{
			Runtime.RegisterServiceType<ProgressMonitorManager, GtkIdeProgressMonitorManager> ();
			Runtime.RegisterServiceType<CommandManager, IdeCommandManager> ();
			Runtime.RegisterServiceType<IShell, DefaultWorkbench> ();
		}

		public void SetupTheme ()
		{
			IdeTheme.SetupGtkTheme ();
		}

		public void SetupGlobalMenu ()
		{
			var commandService = Runtime.GetService<CommandManager> ().Result;
			var desktopService = Runtime.GetService<DesktopService> ().Result;
			desktopService.SetGlobalMenu (commandService, DefaultWorkbench.MainMenuPath, DefaultWorkbench.AppMenuPath);
		}

		public void Run (Action started)
		{
			Gtk.Application.Invoke ((s, e) => started ());
			Gtk.Application.Run ();
		}

		public bool ShowAddinLoadErrors (IReadOnlyList<AddinError> errors, bool warning)
		{
			using (var dlg = new AddinLoadErrorDialog (errors.ToArray (), warning))
				return dlg.Run ();
		}

		public void AttachDialogsToWorkbench ()
		{
			MessageService.RootWindow = IdeApp.Workbench.RootWindow.ToWindow ();
			Xwt.MessageDialog.RootWindow = Xwt.Toolkit.CurrentEngine.WrapWindow (IdeApp.Workbench.RootWindow);
		}

		public void Shutdown ()
		{
			GtkWorkarounds.Terminate ();
		}
	}
}
