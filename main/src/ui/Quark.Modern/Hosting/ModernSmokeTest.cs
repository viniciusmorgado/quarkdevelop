//
// ModernSmokeTest.cs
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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Core.Logging;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Tasks;
using MonoDevelop.Projects;
using Quark.Modern.Editor;
using Quark.Modern.Pads;
using Quark.Modern.Shell;
using Quark.Modern.Styling;

namespace Quark.Modern.Hosting
{
	sealed partial class ModernSmokeTest : IDisposable
	{
		const string DefaultSolution = MonoDevelopOptions.DefaultSmokeTestSolution;
		const int ExitSuccess = 0;
		const int ExitBuildErrors = 1;
		const int ExitFailure = 2;
		const int MainWindowTimeoutSeconds = 60;

		readonly FilePath solution;
		readonly FilePath outputDirectory;
		readonly Stopwatch clock = Stopwatch.StartNew ();
		FileLogger logger;
		Timer watchdog;
		int unhandledExceptions;
		int exited;

		ModernSmokeTest (FilePath solution, FilePath outputDirectory)
		{
			this.solution = solution;
			this.outputDirectory = outputDirectory;
		}

		public static ModernSmokeTest Start (ref string[] args)
		{
			var sln = args.FirstOrDefault (a => a.EndsWith (".sln", StringComparison.OrdinalIgnoreCase) || a.EndsWith (".slnx", StringComparison.OrdinalIgnoreCase) || a.EndsWith (".csproj", StringComparison.OrdinalIgnoreCase));
			args = args.Where (a => !ReferenceEquals (a, sln)).ToArray ();
			var output = Environment.GetEnvironmentVariable ("MD_SMOKE_OUT");
			var test = new ModernSmokeTest (
				Path.GetFullPath (sln ?? DefaultSolution),
				Path.GetFullPath (string.IsNullOrEmpty (output) ? Path.Combine ("out", "smoke") : output));
			Directory.CreateDirectory (test.outputDirectory);
			test.logger = new FileLogger (test.outputDirectory.Combine ("ide.log"), false) { Name = "SmokeTestLogger" };
			LoggingService.AddLogger (test.logger);
			AppDomain.CurrentDomain.AssemblyLoad += (sender, e) => {
				var name = e.LoadedAssembly.GetName ().Name;
				if (gtkAssemblyNames.Contains (name))
					LoggingService.LogError ("Smoke test: GTK assembly {0} loaded\n{1}", name, Environment.StackTrace);
			};
			var previousHandler = LoggingService.UnhandledErrorOccurred;
			LoggingService.UnhandledErrorOccurred = (reportCrashes, ex, willShutDown) => {
				Interlocked.Increment (ref test.unhandledExceptions);
				return previousHandler != null ? previousHandler (reportCrashes, ex, willShutDown) : reportCrashes;
			};
			if (!int.TryParse (Environment.GetEnvironmentVariable ("MD_SMOKE_TIMEOUT"), out var timeout) || timeout <= 0)
				timeout = 600;
			test.watchdog = new Timer (_ => test.Exit (ExitFailure, $"timeout after {timeout} s"), null, TimeSpan.FromSeconds (timeout), Timeout.InfiniteTimeSpan);
			LoggingService.LogInfo ("Smoke test: solution {0}, output {1}", test.solution, test.outputDirectory);
			return test;
		}

		public async Task RunAsync ()
		{
			try {
				var failure = await RunStepsAsync ();
				if (failure != null)
					Exit (failure.Value.Code, failure.Value.Reason);
				else
					Exit (unhandledExceptions > 0 ? ExitFailure : ExitSuccess, unhandledExceptions > 0 ? unhandledExceptions + " unhandled exceptions" : "passed");
			} catch (Exception ex) {
				LoggingService.LogError ("Smoke test failed", ex);
				Exit (ExitFailure, ex.Message);
			}
		}

		async Task<(int Code, string Reason)?> RunStepsAsync ()
		{
			while (ModernWorkbench.Instance?.Window?.IsVisible != true) {
				if (clock.Elapsed > TimeSpan.FromSeconds (MainWindowTimeoutSeconds))
					return (ExitFailure, "the main window did not appear");
				await Task.Delay (100);
			}
			LoggingService.LogInfo ("Smoke test: main window shown after {0:F1} s", clock.Elapsed.TotalSeconds);
			if (!await IdeApp.Workspace.OpenWorkspaceItem (solution))
				return (ExitFailure, "could not open " + solution);
			await Task.Delay (3000);
			var sln = IdeApp.Workspace.GetAllSolutions ().FirstOrDefault ();
			if (sln == null)
				return (ExitFailure, solution + " did not load as a solution");
			LoggingService.LogInfo ("Smoke test: loaded {0} ({1} projects)", sln.Name, sln.GetAllProjects ().Count ());

			var gtk = LoadedGtkAssemblies ();
			if (gtk.Count > 0)
				return (ExitFailure, "GTK assemblies are loaded: " + string.Join (", ", gtk));
			LoggingService.LogInfo ("Smoke test: no GTK assembly loaded ({0} assemblies)", AppDomain.CurrentDomain.GetAssemblies ().Length);
			var treeFailure = await OpenFromTreeAsync (sln);
			await SaveScreenshotAsync ("loaded.png");
			if (treeFailure != null)
				return (ExitFailure, "solution explorer: " + treeFailure);
			switch (Environment.GetEnvironmentVariable ("MD_SMOKE_PERSIST")) {
			case "save":
				return await SaveLayoutAndExitAsync ();
			case "check":
				var layoutFailure = CheckRestoredLayout ();
				if (layoutFailure != null)
					return (ExitFailure, "layout: " + layoutFailure);
				break;
			}
			if (Environment.GetEnvironmentVariable ("MD_SMOKE_EDIT") == "1") {
				var padsFailure = await CheckSidePadsAsync ();
				if (padsFailure != null)
					return (ExitFailure, "side pads: " + padsFailure);
				var paletteFailure = await CheckQuickSearchAsync ();
				if (paletteFailure != null)
					return (ExitFailure, "quick search: " + paletteFailure);
				var editFailure = await CheckEditorAsync ();
				await SaveScreenshotAsync ("completion.png");
				if (editFailure != null)
					return (ExitFailure, "editor: " + editFailure);
			}
			if (Environment.GetEnvironmentVariable ("MD_SMOKE_NAV") == "1") {
				var navigationFailure = await CheckNavigationAsync (sln);
				await SaveScreenshotAsync ("navigation.png");
				if (navigationFailure != null)
					return (ExitFailure, "navigation: " + navigationFailure);
			}
			if (Environment.GetEnvironmentVariable ("MD_SMOKE_CREATE") == "1") {
				var createFailure = await CheckNewItemsAsync (sln);
				await SaveScreenshotAsync ("create.png");
				if (createFailure != null)
					return (ExitFailure, "new items: " + createFailure);
			}
			if (Environment.GetEnvironmentVariable ("MD_SMOKE_NO_BUILD") == "1")
				return null;

			if (Environment.GetEnvironmentVariable ("MD_SMOKE_ERROR") == "1") {
				var errorFailure = await CheckErrorFlowAsync (sln);
				if (errorFailure != null)
					return (ExitFailure, "error list: " + errorFailure);
			}

			var result = await IdeApp.ProjectOperations.Build (sln).Task;
			var errors = result?.ErrorCount ?? 1;
			LoggingService.LogInfo ("Smoke test: build finished with {0} errors, {1} warnings", errors, result?.WarningCount ?? 0);
			if (result != null) {
				foreach (var error in result.Errors.Where (e => !e.IsWarning))
					LoggingService.LogError ("Smoke test: build error {0}({1},{2}): {3} {4}", error.FileName, error.Line, error.Column, error.ErrorNumber, error.ErrorText);
			}
			await Task.Delay (1000);
			await SaveScreenshotAsync ("build.png");
			var buildOutput = OutputText (ModernProgressMonitorManager.BuildOutputId) ?? "";
			LoggingService.LogInfo ("Smoke test: build output has {0} lines", buildOutput.Split ('\n').Length);
			if (errors > 0)
				return (ExitBuildErrors, errors + " build errors");

			if (Environment.GetEnvironmentVariable ("MD_SMOKE_RUN") == "1") {
				var runFailure = await RunStartupProjectAsync (sln);
				await SaveScreenshotAsync ("run.png");
				if (runFailure != null)
					return (ExitFailure, "run: " + runFailure);
			}

			if (Environment.GetEnvironmentVariable ("MD_SMOKE_THEME") == "1") {
				ModernTheme.Toggle ();
				await Task.Delay (500);
				await SaveScreenshotAsync ("theme.png");
				ModernTheme.Toggle ();
			}
			var gtkAtEnd = LoadedGtkAssemblies ();
			return gtkAtEnd.Count > 0 ? (ExitFailure, "GTK assemblies were loaded during the session: " + string.Join (", ", gtkAtEnd)) : null;
		}

		static async Task<string> OpenFromTreeAsync (Solution sln)
		{
			var pad = SolutionExplorerPad.Current;
			if (pad == null)
				return "the pad was not created";
			var requested = Environment.GetEnvironmentVariable ("MD_SMOKE_OPEN");
			var file = string.IsNullOrEmpty (requested)
				? sln.GetAllProjects ().SelectMany (p => p.Files).FirstOrDefault (f => f.FilePath.Extension == ".cs" && f.Subtype == Subtype.Code)
				: sln.GetAllProjects ().SelectMany (p => p.Files).FirstOrDefault (f => f.FilePath == sln.BaseDirectory.Combine (requested));
			if (file == null)
				return "no file to open";
			var navigator = pad.Model.GetNodeAtObject (file, true);
			if (navigator == null)
				return "no tree node for " + file.FilePath;
			navigator.ExpandToNode ();
			navigator.Selected = true;
			navigator.ScrollToNode ();
			LoggingService.LogInfo ("Smoke test: tree node {0} selected", navigator.NodeName);
			pad.Model.ActivateSelected ();
			for (var i = 0; i < 100; i++) {
				if (IdeApp.Workbench.ActiveDocument?.FilePath == file.FilePath) {
					LoggingService.LogInfo ("Smoke test: {0} opened from the tree", file.FilePath.FileName);
					await Task.Delay (500);
					return null;
				}
				await Task.Delay (100);
			}
			return file.FilePath.FileName + " did not open from the tree";
		}

		static async Task<string> CheckEditorAsync ()
		{
			var editor = IdeApp.Workbench.ActiveDocument?.GetContent<CodeEditor> ();
			if (editor == null)
				return "the active document has no Modern editor";
			for (var i = 0; i < 150 && editor.ColoredSpanCount == 0; i++)
				await Task.Delay (100);
			LoggingService.LogInfo ("Smoke test: editor has {0} characters, {1} colored spans, {2} diagnostics", editor.Document.TextLength, editor.ColoredSpanCount, editor.Diagnostics.Count);
			if (editor.Document.TextLength == 0)
				return "the editor is empty";
			if (editor.ColoredSpanCount == 0)
				return "the editor has no syntax colors";
			var insertAt = editor.Document.TextLength;
			const string Typed = "\nConsole.";
			editor.Document.Insert (insertAt, Typed);
			editor.TextArea.Caret.Offset = insertAt + Typed.Length;
			await Task.Delay (300);
			editor.Completion.Show ();
			for (var i = 0; i < 100 && !editor.Completion.IsOpen; i++)
				await Task.Delay (100);
			var items = editor.Completion.Items;
			LoggingService.LogInfo ("Smoke test: completion shows {0} items", items.Count);
			var hasWriteLine = items.Contains ("WriteLine");
			await Task.Delay (300);
			editor.Completion.Close ();
			editor.Document.Remove (insertAt, Typed.Length);
			return hasWriteLine ? null : "completion after Console. does not offer WriteLine";
		}

		async Task<string> CheckQuickSearchAsync ()
		{
			var search = ModernWorkbench.Instance.Toolbar.Search;
			search.Quick.Focus ();
			search.Text.Text = "prog";
			await Task.Delay (300);
			var files = search.Quick.Results.Select (item => item.Title).ToList ();
			await SaveScreenshotAsync ("palette.png", search.Quick.Popup.Child);
			search.Text.Text = "build";
			await Task.Delay (300);
			var commands = search.Quick.Results.Where (item => item.Kind == GettextCatalog.GetString ("Command")).Select (item => item.Title).ToList ();
			search.Text.Text = "";
			IdeApp.Workbench.ActiveDocument?.Select ();
			LoggingService.LogInfo ("Smoke test: quick search finds {0} for \"prog\" and {1} commands for \"build\" ({2})", string.Join (", ", files), commands.Count, string.Join (", ", commands.Take (5)));
			if (!files.Contains ("Program.cs"))
				return "\"prog\" does not find Program.cs";
			return commands.Count == 0 ? "\"build\" finds no command" : null;
		}

		static readonly string[] gtkAssemblyNames = { "GtkSharp", "GdkSharp", "GLibSharp", "PangoSharp", "CairoSharp", "AtkSharp", "GioSharp", "Xwt.Gtk3", "Mono.Addins.GuiGtk3", "Quark.Gtk" };

		static System.Collections.Generic.List<string> LoadedGtkAssemblies ()
			=> AppDomain.CurrentDomain.GetAssemblies ()
				.Select (assembly => assembly.GetName ().Name)
				.Where (name => gtkAssemblyNames.Contains (name) || name.EndsWith (".Gtk", StringComparison.Ordinal))
				.ToList ();

		const double SavedBottomDockSize = 300;

		static async Task<(int, string)> SaveLayoutAndExitAsync ()
		{
			var workbench = ModernWorkbench.Instance;
			workbench.SetDockSize (DockSide.Bottom, SavedBottomDockSize);
			workbench.SetDockVisible (DockSide.Right, false);
			if (ModernTheme.IsDark)
				ModernTheme.Toggle ();
			await Task.Delay (500);
			if (!await IdeApp.Exit ())
				return (ExitFailure, "the IDE refused to close");
			PropertyService.SaveProperties ();
			LoggingService.LogInfo ("Smoke test: saved a light theme, a {0} px bottom dock and a hidden right dock", SavedBottomDockSize);
			return (0, "layout saved");
		}

		static string CheckRestoredLayout ()
		{
			var workbench = ModernWorkbench.Instance;
			var bottom = workbench.GetDockSize (DockSide.Bottom);
			var rightVisible = workbench.IsDockVisible (DockSide.Right);
			LoggingService.LogInfo ("Smoke test: restored theme {0}, bottom dock {1:F0} px, right dock {2}", ModernTheme.IsDark ? "dark" : "light", bottom, rightVisible ? "visible" : "hidden");
			if (ModernTheme.IsDark)
				return "the light theme was not restored";
			if (Math.Abs (bottom - SavedBottomDockSize) > 4)
				return "the bottom dock is " + bottom + " px instead of " + SavedBottomDockSize;
			return rightVisible ? "the right dock is visible again" : null;
		}

		static async Task<string> CheckSidePadsAsync ()
		{
			var structure = IdeApp.Workbench.Pads.DocumentOutlinePad?.Content as StructurePad;
			var properties = IdeApp.Workbench.Pads.PropertyPad?.Content as PropertiesPad;
			if (structure == null || properties == null)
				return "the Structure or Properties pad is missing";
			for (var i = 0; i < 100 && (structure.Items.Count == 0 || properties.Values.Count == 0); i++)
				await Task.Delay (100);
			LoggingService.LogInfo ("Smoke test: structure shows {0}; properties show {1}", string.Join (", ", structure.Items.Select (item => item.Text)), string.Join (", ", properties.Values.Select (value => value.Name + "=" + value.Value)));
			if (structure.Items.Count == 0)
				return "the Structure pad is empty";
			return properties.Values.Count == 0 ? "the Properties pad is empty" : null;
		}

		async Task<string> CheckErrorFlowAsync (Solution sln)
		{
			var document = IdeApp.Workbench.ActiveDocument;
			var editor = document?.GetContent<CodeEditor> ();
			if (editor == null)
				return "the active document has no Modern editor";
			var insertAt = editor.Document.TextLength;
			const string Broken = "\nint broken = \"text\";\n";
			editor.Document.Insert (insertAt, Broken);
			try {
				await document.Save ();
				var result = await IdeApp.ProjectOperations.Build (sln).Task;
				LoggingService.LogInfo ("Smoke test: the broken build finished with {0} errors", result?.ErrorCount ?? -1);
				if ((result?.ErrorCount ?? 0) == 0)
					return "a type error did not fail the build";
				var pad = IdeApp.Workbench.Pads.ErrorsPad;
				if (pad?.Content is not ErrorListPad errorList)
					return "the errors pad is not the Modern error list";
				pad.BringToFront ();
				for (var i = 0; i < 50 && errorList.VisibleEntries.Count == 0; i++)
					await Task.Delay (100);
				var entry = errorList.VisibleEntries.FirstOrDefault (e => e.Severity == TaskSeverity.Error);
				if (entry == null)
					return "the error list shows no error";
				LoggingService.LogInfo ("Smoke test: the error list shows {0} entries, the first is {1} at {2}:{3}", errorList.VisibleEntries.Count, entry.Code, entry.FileName.FileName, entry.Line);
				await SaveScreenshotAsync ("errors.png");
				editor.GoTo (1, 1);
				errorList.JumpTo (entry);
				for (var i = 0; i < 50 && editor.TextArea.Caret.Line != entry.Line; i++)
					await Task.Delay (100);
				if (editor.TextArea.Caret.Line != entry.Line)
					return "jumping to the error put the caret on line " + editor.TextArea.Caret.Line + " instead of " + entry.Line;
				LoggingService.LogInfo ("Smoke test: jumped from the error list to line {0}", entry.Line);
				return null;
			} finally {
				editor.Document.Remove (insertAt, Broken.Length);
				await document.Save ();
			}
		}

		static async Task<string> RunStartupProjectAsync (Solution sln)
		{
			var name = Environment.GetEnvironmentVariable ("MD_SMOKE_RUN_PROJECT");
			var project = (name == null ? null : sln.GetAllProjects ().FirstOrDefault (p => p.Name == name))
				?? sln.StartupItem as Project ?? sln.GetAllProjects ().FirstOrDefault ();
			if (project == null)
				return "no project to run";
			foreach (var configuration in project.GetRunConfigurations ().OfType<ProcessRunConfiguration> ())
				configuration.ExternalConsole = false;
			var expected = Environment.GetEnvironmentVariable ("MD_SMOKE_RUN_EXPECT") ?? "Hello, World!";
			var operation = IdeApp.ProjectOperations.Execute (project);
			try {
				for (var i = 0; i < 600; i++) {
					var output = OutputText (ModernProgressMonitorManager.ApplicationOutputId);
					if (output != null && output.Contains (expected, StringComparison.Ordinal)) {
						LoggingService.LogInfo ("Smoke test: {0} wrote \"{1}\"", project.Name, expected);
						return null;
					}
					if (operation.IsCompleted && i > 0 && output != null) {
						LoggingService.LogInfo ("Smoke test: {0} ended; its output: {1}", project.Name, output);
						break;
					}
					await Task.Delay (100);
				}
				return "the application output does not contain \"" + expected + "\"";
			} finally {
				if (!operation.IsCompleted)
					operation.Cancel ();
				await Task.WhenAny (operation.Task, Task.Delay (10000));
			}
		}

		static string OutputText (string typeTag) => IdeApp.Workbench.Pads
			.Select (p => p.Content)
			.OfType<OutputPad> ()
			.FirstOrDefault (o => o.TypeTag == typeTag)?.Text;

		async Task SaveScreenshotAsync (string name, Avalonia.Controls.Control control = null)
		{
			try {
				await Dispatcher.UIThread.InvokeAsync (() => { }, DispatcherPriority.Background);
				var target = control ?? ModernWorkbench.Instance.Window;
				var size = new PixelSize ((int)Math.Ceiling (target.Bounds.Width), (int)Math.Ceiling (target.Bounds.Height));
				using var bitmap = new RenderTargetBitmap (size, new Vector (96, 96));
				bitmap.Render (target);
				bitmap.Save (outputDirectory.Combine (name), new PngBitmapEncoderOptions ());
			} catch (Exception ex) {
				LoggingService.LogError ("Smoke test: screenshot failed", ex);
			}
		}

		public void Dispose ()
		{
			watchdog?.Dispose ();
			logger?.Dispose ();
		}

		void Exit (int code, string reason)
		{
			if (Interlocked.Exchange (ref exited, 1) != 0)
				return;
			watchdog?.Dispose ();
			LoggingService.LogInfo ("Smoke test: exit code {0} ({1}) after {2:F1} s", code, reason, clock.Elapsed.TotalSeconds);
			LoggingService.RemoveLogger (logger.Name);
			logger.Dispose ();
			Environment.Exit (code);
		}
	}
}
