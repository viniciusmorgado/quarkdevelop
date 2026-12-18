//
// ModernSmokeTest.Create.cs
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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Projects;
using Quark.Modern.Shell;

namespace Quark.Modern.Hosting
{
	sealed partial class ModernSmokeTest
	{
		static async Task<T> WaitForModalAsync<T> (Func<T, bool> ready) where T : Avalonia.Controls.Window
		{
			for (var i = 0; i < 600; i++) {
				if (ModernWindows.ActiveModal is T dialog && ready (dialog))
					return dialog;
				await Task.Delay (100);
			}
			return null;
		}

		async Task<string> CheckNewItemsAsync (Solution sln)
		{
			var project = sln.GetAllProjects ().FirstOrDefault (p => p.Name == "Greeter");
			if (project == null)
				return "the Greeter project is missing";
			string fileFailure = null;
			var driveFile = DriveAsync (async () => {
				var dialog = await WaitForModalAsync<NewFileDialog> (d => d.TemplatesLoaded);
				if (dialog == null) {
					fileFailure = "the new file dialog did not open";
					return;
				}
				if (!dialog.SelectTemplate ("class")) {
					fileFailure = "the new file dialog has no class template";
					dialog.Close ();
					return;
				}
				dialog.ItemName = "Farewells";
				await SaveScreenshotAsync ("newfile.png", dialog);
				await dialog.CreateAsync ();
			});
			IdeApp.ProjectOperations.CreateProjectFile (project, project.BaseDirectory);
			await driveFile;
			if (fileFailure != null)
				return fileFailure;
			var created = project.BaseDirectory.Combine ("Farewells.cs");
			for (var i = 0; i < 50 && IdeApp.Workbench.ActiveDocument?.FileName != created; i++)
				await Task.Delay (100);
			var inProject = project.Files.GetFile (created) != null;
			var content = File.Exists (created) ? await File.ReadAllTextAsync (created) : "";
			LoggingService.LogInfo ("Smoke test: new file created Farewells.cs: {0}, in the project: {1}, open: {2}, declares the class: {3}",
				File.Exists (created), inProject, IdeApp.Workbench.ActiveDocument?.FileName == created, content.Contains ("class Farewells", StringComparison.Ordinal));
			if (!File.Exists (created) || !inProject || !content.Contains ("class Farewells", StringComparison.Ordinal))
				return "the new file was not created from the class template";

			string projectFailure = null;
			var driveProject = DriveAsync (async () => {
				var dialog = await WaitForModalAsync<NewProjectDialog> (d => d.IsVisible);
				if (dialog == null) {
					projectFailure = "the new project dialog did not open";
					return;
				}
				if (!dialog.SelectTemplate (t => t.Name.Contains ("Console", StringComparison.OrdinalIgnoreCase))) {
					projectFailure = "no console template among: " + string.Join (", ", dialog.TemplateNames.Take (20));
					dialog.Close ();
					return;
				}
				await SaveScreenshotAsync ("newproject-templates.png", dialog);
				await dialog.NextAsync ();
				dialog.ProjectName = "Tool";
				await Task.Delay (200);
				await SaveScreenshotAsync ("newproject-configuration.png", dialog);
				await dialog.NextAsync ();
			});
			IdeApp.ProjectOperations.CreateProject (sln.RootFolder);
			await driveProject;
			if (projectFailure != null)
				return projectFailure;
			Project tool = null;
			for (var i = 0; i < 100 && tool == null; i++) {
				tool = sln.GetAllProjects ().FirstOrDefault (p => p.Name == "Tool");
				if (tool == null)
					await Task.Delay (100);
			}
			LoggingService.LogInfo ("Smoke test: new project Tool added to the solution: {0} ({1})", tool != null, tool?.FileName);
			return tool == null ? "the console project was not added to the solution" : null;
		}

		static Task<bool> DriveAsync (Func<Task> steps)
		{
			var completion = new TaskCompletionSource<bool> ();
			Avalonia.Threading.Dispatcher.UIThread.Post (() => RunAsync ().Ignore ());
			return completion.Task;

			async Task RunAsync ()
			{
				try {
					await steps ();
				} catch (Exception ex) {
					LoggingService.LogError ("Smoke test: driving a dialog failed", ex);
				} finally {
					completion.TrySetResult (true);
				}
			}
		}
	}
}
