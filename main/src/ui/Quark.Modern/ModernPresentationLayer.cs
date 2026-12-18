//
// ModernPresentationLayer.cs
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
using Avalonia.Threading;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Components;
using MonoDevelop.Ide.Desktop;
using MonoDevelop.Ide.Extensions;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Shell;
using MonoDevelop.Ide.Presentation;
using Quark.Modern.Drawing;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;
using Quark.Modern.Styling;

namespace Quark.Modern
{
	public sealed class ModernPresentationLayer : IPresentationLayer, IDisposable
	{
		readonly ModernMainLoop mainLoop = new ModernMainLoop ();

		public string Id => "Modern";

		public string AddinRegistryName => "Modern";

		public void HandleUnhandledExceptions (Action<Exception, bool> handler)
		{
			Dispatcher.UIThread.UnhandledException += (sender, args) => {
				handler (args.Exception, false);
				args.Handled = true;
			};
		}

		public void InitializeTypeSystem ()
		{
		}

		public void InitializeToolkit (string programName, ref string[] args)
		{
			IsolatedNativeLibraries.Load ();
			CursorEnvironment.Apply ();
			AppBuilder.Configure<App> ()
				.UsePlatformDetect ()
				.WithInterFont ()
				.With (new X11PlatformOptions { WmClass = Environment.GetEnvironmentVariable ("FLATPAK_ID") ?? "quark-modern" })
				.SetupWithoutStarting ();
		}

		public void EnableToolkitLogging ()
		{
		}

		public string ToolkitVersion => "Avalonia " + typeof (AppBuilder).Assembly.GetName ().Version;

		public void InitializeXwt ()
		{
			Xwt.Application.InitializeAsGuest (typeof (AvaloniaEngine).AssemblyQualifiedName);
		}

		public IMainLoop CreateMainLoop () => mainLoop;

		public Func<System.Threading.Tasks.Task> StartSmokeTest (ref string[] args)
		{
			return ModernSmokeTest.Start (ref args).RunAsync;
		}

		public INativeWidgetHost NativeWidgetHost => ModernNativeWidgetHost.Instance;

		public IDialogHost DialogHost => ModernDialogHost.Instance;

		public IKeyboardHost KeyboardHost => ModernKeyboardHost.Instance;

		public ICommandHost CommandHost => ModernCommandHost.Instance;

		public IDesktopHost DesktopHost => ModernDesktopHost.Instance;

		ICompletionHost IPresentationLayer.CompletionHost => ModernCompletionHost.Instance;

		IEditorHost IPresentationLayer.EditorHost => ModernEditorHost.Instance;

		IWelcomePageHost IPresentationLayer.WelcomePageHost => ModernWelcomePageHost.Instance;

		IImageHost IPresentationLayer.ImageHost => ModernImageHost.Instance;

		IThemeHost IPresentationLayer.ThemeHost => ModernThemeHost.Instance;

		ISolutionPadHost IPresentationLayer.SolutionPadHost { get; } = new ModernSolutionPadHost ();

		public void RegisterServices ()
		{
			Runtime.RegisterServiceType<ProgressMonitorManager, ModernProgressMonitorManager> ();
			Runtime.RegisterServiceType<CommandManager, IdeCommandManager> ();
			Runtime.RegisterServiceType<IShell, ModernWorkbench> ();
		}

		public void SetupTheme ()
		{
			ModernTheme.ApplyPreference ();
			IdeTheme.UpdateStyles ();
		}

		public void SetupGlobalMenu ()
		{
		}

		public void Run (Action started)
		{
			Dispatcher.UIThread.Post (started);
			Dispatcher.UIThread.MainLoop (mainLoop.QuitToken);
		}

		public bool ShowAddinLoadErrors (IReadOnlyList<AddinError> errors, bool warning)
		{
			foreach (var error in errors)
				LoggingService.LogError ("Add-in error ({0}): {1}", error.AddinFile, error.Message);
			return true;
		}

		public void AttachDialogsToWorkbench ()
		{
			var window = ModernWorkbench.Instance?.Window;
			if (window != null)
				MessageService.RootWindow = window.ToWindow ();
		}

		public void Shutdown () => Dispose ();

		public void Dispose () => mainLoop.Dispose ();
	}

	public static class ModernIdeStartup
	{
		public static int Main (string[] args, IdeCustomizer customizer = null)
		{
			return IdeStartup.Main (args, new ModernPresentationLayer (), customizer);
		}
	}
}
