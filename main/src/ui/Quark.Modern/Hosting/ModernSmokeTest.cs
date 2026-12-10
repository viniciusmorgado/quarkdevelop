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

#pragma warning disable CS0612, CS0618

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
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
using TextEditor = MonoDevelop.Ide.Editor.TextEditor;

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
			if (ModernTextEditorFactory.UsesTextEditorView) {
				var viewFailure = await CheckTextEditorViewAsync ();
				await SaveScreenshotAsync ("text-editor-view.png");
				if (viewFailure != null)
					return (ExitFailure, "text editor view: " + viewFailure);
			}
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

			if (Environment.GetEnvironmentVariable ("MD_SMOKE_DEBUG") == "1") {
				var debugFailure = await CheckDebuggingAsync (sln);
				if (debugFailure != null)
					return (ExitFailure, "debugging: " + debugFailure);
			}

			if (Environment.GetEnvironmentVariable ("MD_SMOKE_RUN") == "1") {
				var runFailure = await RunStartupProjectAsync (sln);
				await SaveScreenshotAsync ("run.png");
				if (runFailure != null)
					return (ExitFailure, "run: " + runFailure);
			}

			if (Environment.GetEnvironmentVariable ("MD_SMOKE_PREFERENCES") == "1") {
				var preferencesFailure = await CheckPreferencesAsync ();
				if (preferencesFailure != null)
					return (ExitFailure, "preferences: " + preferencesFailure);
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

		static async Task<string> CheckTextEditorViewAsync ()
		{
			var document = IdeApp.Workbench.ActiveDocument;
			var editor = document?.GetContent<TextEditor> ();
			if (editor == null)
				return "the active document has no text editor";
			if (editor.Implementation is not ModernTextEditorView view)
				return "the text editor is a " + editor.Implementation.GetType ().FullName;
			LoggingService.LogInfo ("Smoke test: text editor view with {0} characters, highlighting {1}", editor.Length, view.SyntaxHighlighting?.GetType ().Name ?? "none");
			if (editor.Length == 0)
				return "the editor is empty";
			if (view.SyntaxHighlighting == null)
				return "the editor has no syntax highlighting";
			var original = await File.ReadAllTextAsync (document.FilePath);
			const string Typed = "\n// edited in the text editor view";
			editor.CaretOffset = editor.Length;
			editor.InsertAtCaret (Typed);
			if (!document.IsDirty)
				return "the document is not dirty after an edit";
			await document.Save ();
			var saved = await File.ReadAllTextAsync (document.FilePath);
			if (document.IsDirty || !saved.EndsWith (Typed, StringComparison.Ordinal))
				return "the edit was not saved";
			editor.RemoveText (editor.Length - Typed.Length, Typed.Length);
			await document.Save ();
			if (await File.ReadAllTextAsync (document.FilePath) != original)
				return "the file was not restored";
			var gtk = LoadedGtkAssemblies ();
			if (gtk.Count > 0)
				return "GTK assemblies were loaded with the editor: " + string.Join (", ", gtk);
			LoggingService.LogInfo ("Smoke test: text editor view edited and saved {0}", document.FilePath.FileName);
			return null;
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

		async Task<string> CheckPreferencesAsync ()
		{
			using var model = new MonoDevelop.Ide.Gui.Dialogs.OptionsDialogModel (Options.ModernOptionsPresenter.GlobalOptionsPath, null);
			var dialog = new Options.ModernOptionsDialog (GettextCatalog.GetString ("Preferences"), model);
			dialog.Show (ModernWorkbench.Instance.Window);
			try {
				foreach (var id in new[] { "Style", "GeneralAuthorInfo", "LoadSave", "Build" }) {
					var page = model.FindPage (id);
					if (page == null)
						return "the page " + id + " is missing";
					model.Select (page);
					await Task.Delay (100);
					if (page.Panels.Count == 0 || page.Panels.Any (panel => panel.Widget == null))
						return "the page " + id + " shows no panel";
				}
				LoggingService.LogInfo ("Smoke test: preferences show {0}", string.Join (", ", model.AllPages.Select (page => page.Id)));
				await SaveScreenshotAsync ("preferences.png", dialog);
				return model.ValidateChanges () ? null : "the preferences do not validate";
			} finally {
				dialog.Close ();
				ModernWorkbench.Instance.Window.Activate ();
				await Task.Delay (200);

			}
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

		async Task<string> CheckDebuggingAsync (Solution sln)
		{
			var service = AppDomain.CurrentDomain.GetAssemblies ()
				.Select (a => a.GetType ("MonoDevelop.Debugger.DebuggingService"))
				.FirstOrDefault (t => t != null);
			if (service == null)
				return "the debugger add-in is not loaded";
			bool State (string name) => (bool)service.GetProperty (name).GetValue (null);

			var name = Environment.GetEnvironmentVariable ("MD_SMOKE_RUN_PROJECT");
			var project = (name == null ? null : sln.GetAllProjects ().FirstOrDefault (p => p.Name == name))
				?? sln.StartupItem as Project ?? sln.GetAllProjects ().FirstOrDefault ();
			var program = project?.Files.FirstOrDefault (f => f.FilePath.FileName == "Program.cs");
			if (program == null)
				return "the startup project has no Program.cs";
			if (!int.TryParse (Environment.GetEnvironmentVariable ("MD_SMOKE_DEBUG_LINE"), out var line) || line < 1)
				line = 1;
			foreach (var configuration in project.GetRunConfigurations ().OfType<ProcessRunConfiguration> ())
				configuration.ExternalConsole = false;
			sln.StartupItem = project;

			await IdeApp.Workbench.OpenDocument (program.FilePath, project, line, 1);
			CodeEditor editor = null;
			for (var i = 0; i < 300 && (editor = ActiveEditor (program.FilePath)) == null; i++)
				await Task.Delay (100);
			if (editor == null)
				return "could not open " + program.FilePath;
			editor.TextArea.Caret.Line = line;
			editor.Focus ();

			if (!IdeApp.CommandService.DispatchCommand ("MonoDevelop.Debugger.DebugCommands.ToggleBreakpoint"))
				return "the Toggle Breakpoint command is not available";
			var breakpoints = service.GetProperty ("Breakpoints").GetValue (null);
			var atLine = (System.Collections.ICollection)breakpoints.GetType ()
				.GetMethod ("GetBreakpointsAtFileLine", new[] { typeof (string), typeof (int) })
				.Invoke (breakpoints, new object[] { (string)program.FilePath, line });
			if (atLine.Count != 1)
				return $"Toggle Breakpoint set {atLine.Count} breakpoints at line {line}";
			LoggingService.LogInfo ("Smoke test: breakpoint set at {0}:{1}", program.FilePath.FileName, line);

			if (!IdeApp.CommandService.DispatchCommand ("MonoDevelop.Debugger.DebugCommands.Debug"))
				return "the Debug command is not available";
			var url = Environment.GetEnvironmentVariable ("MD_SMOKE_DEBUG_URL");
			using var http = new HttpClient { Timeout = TimeSpan.FromMinutes (3) };
			var request = url == null ? null : RequestWhenListeningAsync (http, url);
			for (var i = 0; i < 900 && !State ("IsPaused"); i++)
				await Task.Delay (100);
			if (!State ("IsPaused"))
				return "the debugger did not stop at the breakpoint";
			for (var i = 0; i < 100 && ActiveEditor (program.FilePath)?.TextArea.Caret.Line != line; i++)
				await Task.Delay (100);
			editor = ActiveEditor (program.FilePath);
			if (editor?.TextArea.Caret.Line != line)
				return $"stopped, but the active document is {IdeApp.Workbench.ActiveDocument?.FileName.ToString () ?? "none"}:{editor?.TextArea.Caret.Line}";
			var workbench = ModernWorkbench.Instance;
			if (workbench.CurrentLayout != "Debug" || !workbench.Toolbar.IsCommandBarVisible ("Debug"))
				return $"paused, but the layout is {workbench.CurrentLayout} and the debug toolbar is {(workbench.Toolbar.IsCommandBarVisible ("Debug") ? "shown" : "hidden")}";
			LoggingService.LogInfo ("Smoke test: the debugger stopped at the breakpoint {0}:{1}", program.FilePath.FileName, line);

			var localsPad = IdeApp.Workbench.Pads.FirstOrDefault (p => p.Id == "MonoDevelop.Debugger.LocalsPad");
			if (localsPad == null)
				return "no Locals pad";
			localsPad.BringToFront (true);
			var locals = Array.Empty<string> ();
			for (var i = 0; i < 100 && (locals = PadRows (localsPad.Content)).Length == 0; i++)
				await Task.Delay (100);
			LoggingService.LogInfo ("Smoke test: Locals shows {0}", string.Join (", ", locals));
			if (locals.Length == 0)
				return "the Locals pad is empty";
			var stackPad = IdeApp.Workbench.Pads.FirstOrDefault (p => p.Id == "MonoDevelop.Debugger.StackTracePad");
			if (stackPad != null) {
				stackPad.BringToFront (true);
				var frames = Array.Empty<string> ();
				for (var i = 0; i < 50 && (frames = TableRows (stackPad.Content)).Length == 0; i++)
					await Task.Delay (100);
				LoggingService.LogInfo ("Smoke test: Call Stack shows {0}", string.Join (" | ", frames.Take (12)));
				localsPad.BringToFront (true);
			}
			await Task.Delay (1000);
			await SaveScreenshotAsync ("debug.png");
			var tipFailure = await CheckDataTipAsync (editor, Environment.GetEnvironmentVariable ("MD_SMOKE_DEBUG_TIP") ?? "args");
			if (tipFailure != null)
				return "data tip: " + tipFailure;

			if (!IdeApp.CommandService.DispatchCommand ("MonoDevelop.Debugger.DebugCommands.StepOver"))
				return "the Step Over command is not available";
			int? stepped = null;
			for (var i = 0; i < 300; i++) {
				if (!State ("IsDebugging"))
					break;
				stepped = State ("IsPaused") ? ActiveEditor (program.FilePath)?.TextArea.Caret.Line : null;
				if (stepped != null && stepped != line)
					break;
				await Task.Delay (100);
			}
			LoggingService.LogInfo ("Smoke test: Step Over {0}", State ("IsDebugging") ? "stopped at line " + stepped : "ran to the end of the program");
			if (State ("IsDebugging") && (stepped == null || stepped == line))
				return "Step Over did not move from line " + line;

			if (State ("IsDebugging") && !IdeApp.CommandService.DispatchCommand ("MonoDevelop.Debugger.DebugCommands.Continue"))
				return "the Continue command is not available";
			var expected = Environment.GetEnvironmentVariable ("MD_SMOKE_DEBUG_EXPECT") ?? "Hello, MonoDevelop!";
			if (request != null) {
				var response = await request;
				LoggingService.LogInfo ("Smoke test: GET {0} answered {1}", url, response);
				if (response?.Contains (expected, StringComparison.Ordinal) != true)
					return $"GET {url} did not answer \"{expected}\" (debugging: {State ("IsDebugging")}, paused: {State ("IsPaused")}): {OutputText (ModernProgressMonitorManager.ApplicationOutputId)}";
				if (!IdeApp.CommandService.DispatchCommand ("MonoDevelop.Ide.Commands.ProjectCommands.Stop"))
					return "the Stop command is not available";
			}
			for (var i = 0; i < 600 && State ("IsDebugging"); i++)
				await Task.Delay (100);
			if (State ("IsDebugging"))
				return "the debug session did not end";
			if (request == null) {
				string output = null;
				for (var i = 0; i < 50 && (output = OutputText (ModernProgressMonitorManager.ApplicationOutputId))?.Contains (expected, StringComparison.Ordinal) != true; i++)
					await Task.Delay (100);
				if (output?.Contains (expected, StringComparison.Ordinal) != true)
					return $"the application output does not contain \"{expected}\": {output}";
			}
			for (var i = 0; i < 50 && (workbench.CurrentLayout == "Debug" || workbench.Toolbar.IsCommandBarVisible ("Debug")); i++)
				await Task.Delay (100);
			if (workbench.CurrentLayout == "Debug" || workbench.Toolbar.IsCommandBarVisible ("Debug"))
				return "the session ended, but the debug layout is still shown";
			LoggingService.LogInfo (request == null ? "Smoke test: the debug session ended; the application wrote \"{0}\"" : "Smoke test: Stop ended the debug session after the response \"{0}\"", expected);
			return null;
		}

		static async Task<string> RequestWhenListeningAsync (HttpClient http, string url)
		{
			for (var i = 0; i < 180; i++) {
				try {
					return await http.GetStringAsync (url);
				} catch (HttpRequestException e) {
					LoggingService.LogInfo ("Smoke test: GET {0}: {1}", url, e.InnerException?.Message ?? e.Message);
					await Task.Delay (500);
				}
			}
			return null;
		}

		static async Task<string> CheckDataTipAsync (CodeEditor editor, string expression)
		{
			const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
			var extension = editor.Extensions.FirstOrDefault (e => e.GetType ().Name == "DebuggerEditorExtension");
			var tip = extension?.GetType ().GetProperty ("DataTip", Internal)?.GetValue (extension);
			if (tip == null)
				return "the editor has no data tip";
			var show = (Task)tip.GetType ().GetMethod ("ShowAsync").Invoke (tip, new object[] { expression, new Point (120, 40) });
			await show;
			var open = (bool)tip.GetType ().GetProperty ("IsOpen").GetValue (tip);
			var rows = PadRows (tip);
			LoggingService.LogInfo ("Smoke test: the data tip of {0} shows {1}", expression, string.Join (", ", rows));
			if (!open || rows.Length == 0)
				return $"no value shown for {expression}";
			tip.GetType ().GetMethod ("Close").Invoke (tip, null);
			return null;
		}

		static CodeEditor ActiveEditor (FilePath file)
		{
			var document = IdeApp.Workbench.ActiveDocument;
			return document?.FileName == file ? document.GetContent<CodeEditor> () : null;
		}

		static string[] PadRows (object padContent)
		{
			var list = padContent?.GetType ().GetProperty ("List")?.GetValue (padContent);
			if (list?.GetType ().GetProperty ("Rows")?.GetValue (list) is not System.Collections.IEnumerable rows)
				return Array.Empty<string> ();
			return rows.Cast<object> ()
				.Select (row => row.GetType ().GetProperty ("Node")?.GetValue (row))
				.Where (node => node != null)
				.Select (node => node.GetType ().GetProperty ("Name")?.GetValue (node) + " = " + node.GetType ().GetProperty ("Value")?.GetValue (node))
				.ToArray ();
		}

		static string[] TableRows (object padContent) =>
			padContent?.GetType ().GetProperty ("Rows")?.GetValue (padContent) is System.Collections.IEnumerable rows
				? rows.Cast<object> ().Select (row => (row.GetType ().GetProperty ("Method")?.GetValue (row) ?? row).ToString ()).ToArray ()
				: Array.Empty<string> ();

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
