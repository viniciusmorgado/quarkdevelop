//
// ModernPresenters.cs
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
using MonoDevelop.Components;
using MonoDevelop.Core;
using MonoDevelop.Core.Execution;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Execution;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Ide.Presentation;
using MonoDevelop.Ide.Projects;
using MonoDevelop.Projects;
using MonoDevelop.Projects.MSBuild;

namespace Quark.Modern.Hosting
{
	sealed class ModernProjectOperations : IProjectOperationsPresenter
	{
		public IExportSolutionPrompt CreateExportSolutionPrompt (IMSBuildFileObject item, MSBuildFileFormat format) => new UnavailablePrompt (GettextCatalog.GetString ("Export"));

		public IFileFormatPrompt CreateFileFormatPrompt (IMSBuildFileObject item) => new UnavailablePrompt (GettextCatalog.GetString ("File format selection"));

		public IMultiConfigOptionsPrompt CreateProjectOptionsPrompt (SolutionItem project) => new UnavailablePrompt (GettextCatalog.GetString ("Project options"));

		public ISolutionOptionsPrompt CreateSolutionOptionsPrompt (Solution solution) => new UnavailablePrompt (GettextCatalog.GetString ("Solution options"));

		public IOptionsPrompt CreateItemOptionsPrompt (WorkspaceObject item) => new UnavailablePrompt (GettextCatalog.GetString ("Options"));

		public bool RunNewFileDialog (Project parentProject, string basePath, SolutionFolder parentSolutionFolder, string selectedTemplateId)
		{
			var directory = !string.IsNullOrEmpty (basePath) ? (FilePath)basePath
				: parentProject?.BaseDirectory
				?? parentSolutionFolder?.BaseDirectory
				?? IdeApp.Workspace.GetAllSolutions ().FirstOrDefault ()?.BaseDirectory
				?? (FilePath)Environment.GetFolderPath (Environment.SpecialFolder.UserProfile);
			var dialog = new Shell.NewFileDialog (parentProject, directory);
			ModernWindows.RunModal (dialog, ModernWindows.Main);
			if (dialog.CreatedFiles.Count == 0)
				return false;
			foreach (var file in dialog.CreatedFiles.Where (f => !f.HasExtension (".csproj") && !f.HasExtension (".fsproj")).Take (5))
				IdeApp.Workbench.OpenDocument (file, parentProject, true).Ignore ();
			return true;
		}

		public IReadOnlyList<FilePath> SelectFilesToInclude (string title, FilePath baseDirectory, IEnumerable<string> files) => files.Select (f => (FilePath)f).ToList ();

		public Task<FilePath> CreateNewFolder (FilePath parentFolder)
		{
			var name = MessageService.GetTextResponse (GettextCatalog.GetString ("Folder name:"), GettextCatalog.GetString ("New Folder"), GettextCatalog.GetString ("New Folder"));
			if (string.IsNullOrWhiteSpace (name))
				return Task.FromResult (FilePath.Null);
			var path = parentFolder.Combine (name.Trim ());
			Directory.CreateDirectory (path);
			return Task.FromResult (path);
		}

		public IReferencesPrompt CreateReferencesPrompt () => new UnavailablePrompt (GettextCatalog.GetString ("Edit references"));

		public IConfirmProjectDeletePrompt CreateConfirmProjectDeletePrompt (IWorkspaceFileObject item) => new UnavailablePrompt (GettextCatalog.GetString ("Delete project"));

		public IAddExternalFilePrompt CreateAddExternalFilePrompt (string file) => new CopyExternalFilePrompt ();

		INewProjectDialogBackend IProjectOperationsPresenter.CreateNewProjectDialogBackend () => new Shell.ModernNewProjectBackend ();
	}

	sealed class ModernExecutionModes : IExecutionModePresenter
	{
		public void ShowExecutionModeManager (CommandExecutionContext context) => Unavailable.Notify (GettextCatalog.GetString ("Custom execution modes"));

		public bool IsRunWithPromptRequested () => false;

		public ICustomExecutionModePrompt CreateCustomExecutionModePrompt () => new UnavailablePrompt (GettextCatalog.GetString ("Custom execution modes"));

		public IRunWithCustomParametersPrompt CreateRunWithCustomParametersPrompt (Project project) => new UnavailableCommandPrompt ();

		public IExecutionModeSelectorPrompt CreateExecutionModeSelectorPrompt () => new UnavailableCommandPrompt ();

		public IExecutionConfigurationEditor CreateCustomArgsEditor () => null;
	}

	sealed class ModernFindInFiles : IFindInFilesPresenter
	{
		public void ShowFind () => Show (false, null);

		public void ShowReplace () => Show (true, null);

		public void FindInPath (string path) => Show (false, path);

		public void Search (string findPattern, Scope scope, FilterOptions options) => Shell.FindInFilesRunner.RunAsync (scope, findPattern, null, options).Ignore ();

		static void Show (bool replace, string directory)
		{
			var seed = IdeApp.Workbench.ActiveDocument?.GetContent<Editor.IModernCodeDocument> ()?.SearchSeed;
			var dialog = new Shell.FindInFilesDialog (replace, string.IsNullOrEmpty (seed) ? null : seed, directory);
			ModernWindows.RunModal (dialog, ModernWindows.Main);
			if (dialog.Request != null)
				Shell.FindInFilesRunner.RunAsync (dialog.Request).Ignore ();
		}
	}

	sealed class UnavailablePrompt : IExportSolutionPrompt, IFileFormatPrompt, ISolutionOptionsPrompt, IReferencesPrompt,
		IConfirmProjectDeletePrompt, ICustomExecutionModePrompt
	{
		readonly string feature;

		public UnavailablePrompt (string feature)
		{
			this.feature = feature;
		}

		public bool Run ()
		{
			Unavailable.Notify (feature);
			return false;
		}

		public void Dispose ()
		{
		}

		public string TargetFolder => null;

		public MSBuildFileFormat Format => null;

		public void SelectPanel (string id)
		{
		}

		public HashSet<object> ModifiedObjects { get; } = new HashSet<object> ();

		public string CurrentConfig { get; set; }

		public string CurrentPlatform { get; set; }

		public void ShowRunConfigurationWhenShown (MultiItemSolutionRunConfiguration runConfiguration)
		{
		}

		public void SetProject (DotNetProject project)
		{
		}

		public ProjectReferenceCollection ReferenceInformations { get; } = new ProjectReferenceCollection ();

		public void Hide ()
		{
		}

		public List<FilePath> GetFilesToDelete () => new List<FilePath> ();

		public void Initialize (CommandExecutionContext context, IExecutionMode modeToExecute, IExecutionMode data)
		{
		}

		public IExecutionMode GetConfigurationData () => null;

		public bool Save => false;
	}

	sealed class UnavailableCommandPrompt : IRunWithCustomParametersPrompt, IExecutionModeSelectorPrompt
	{
		public Xwt.Command Run (MonoDevelop.Components.Window parent) => Run ();

		public Xwt.Command Run ()
		{
			Unavailable.Notify (GettextCatalog.GetString ("Run with custom parameters"));
			return Xwt.Command.Cancel;
		}

		public void Load (IRunTarget item)
		{
		}

		public RunConfiguration SelectedConfiguration => null;

		public IExecutionMode SelectedExecutionMode => null;

		public IExecutionModeSet SelectedExecutionModeSet => null;

		public void Dispose ()
		{
		}
	}

	sealed class CopyExternalFilePrompt : IAddExternalFilePrompt
	{
		public bool Run () => true;

		public void Dispose ()
		{
		}

		public void ShowKeepOption (string dir)
		{
		}

		public void DisableLinkOption ()
		{
		}

		public bool ShowApplyAll { get; set; }

		public AddAction SelectedAction { get; set; } = AddAction.Copy;

		public bool ApplyToAll { get; set; } = true;
	}

}
