//
// IProjectOperationsPresenter.cs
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
using System.Threading.Tasks;
using MonoDevelop.Core;
using MonoDevelop.Ide.Projects;
using MonoDevelop.Projects;
using MonoDevelop.Projects.MSBuild;

namespace MonoDevelop.Ide.Presentation
{
	public interface IProjectOperationsPresenter
	{
		IExportSolutionPrompt CreateExportSolutionPrompt (IMSBuildFileObject item, MSBuildFileFormat format);

		IFileFormatPrompt CreateFileFormatPrompt (IMSBuildFileObject item);

		IMultiConfigOptionsPrompt CreateProjectOptionsPrompt (SolutionItem project);

		ISolutionOptionsPrompt CreateSolutionOptionsPrompt (Solution solution);

		IOptionsPrompt CreateItemOptionsPrompt (WorkspaceObject item);

		bool RunNewFileDialog (Project parentProject, string basePath, SolutionFolder parentSolutionFolder, string selectedTemplateId);

		IReadOnlyList<FilePath> SelectFilesToInclude (string title, FilePath baseDirectory, IEnumerable<string> files);

		Task<FilePath> CreateNewFolder (FilePath parentFolder);

		IReferencesPrompt CreateReferencesPrompt ();

		IConfirmProjectDeletePrompt CreateConfirmProjectDeletePrompt (IWorkspaceFileObject item);

		IAddExternalFilePrompt CreateAddExternalFilePrompt (string file);

		internal INewProjectDialogBackend CreateNewProjectDialogBackend ();
	}

	public interface IExportSolutionPrompt : IDialogPrompt, IDisposable
	{
		string TargetFolder { get; }

		MSBuildFileFormat Format { get; }
	}

	public interface IFileFormatPrompt : IDialogPrompt, IDisposable
	{
		MSBuildFileFormat Format { get; }
	}

	public interface IOptionsPrompt : IDialogPrompt, IDisposable
	{
		void SelectPanel (string id);

		HashSet<object> ModifiedObjects { get; }
	}

	public interface IMultiConfigOptionsPrompt : IOptionsPrompt
	{
		string CurrentConfig { get; set; }

		string CurrentPlatform { get; set; }
	}

	public interface ISolutionOptionsPrompt : IMultiConfigOptionsPrompt
	{
		void ShowRunConfigurationWhenShown (MultiItemSolutionRunConfiguration runConfiguration);
	}

	public interface IReferencesPrompt : IDialogPrompt
	{
		void SetProject (DotNetProject project);

		ProjectReferenceCollection ReferenceInformations { get; }

		void Hide ();
	}

	public interface IConfirmProjectDeletePrompt : IDialogPrompt, IDisposable
	{
		List<FilePath> GetFilesToDelete ();
	}

	public interface IAddExternalFilePrompt : IDialogPrompt, IDisposable
	{
		void ShowKeepOption (string dir);

		void DisableLinkOption ();

		bool ShowApplyAll { get; set; }

		AddAction SelectedAction { get; set; }

		bool ApplyToAll { get; set; }
	}
}
