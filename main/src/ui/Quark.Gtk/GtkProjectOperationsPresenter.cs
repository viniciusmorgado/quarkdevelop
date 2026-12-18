//
// GtkProjectOperationsPresenter.cs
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
using System.Threading.Tasks;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Ide.Presentation;
using MonoDevelop.Ide.Projects;
using Quark.Gtk.Projects;
using Quark.Gtk.Projects.OptionPanels;
using MonoDevelop.Projects;
using MonoDevelop.Projects.MSBuild;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	sealed class GtkProjectOperationsPresenter : IProjectOperationsPresenter
	{
		public IExportSolutionPrompt CreateExportSolutionPrompt (IMSBuildFileObject item, MSBuildFileFormat format)
		{
			return new ExportSolutionPrompt (new ExportSolutionDialog (item, format));
		}

		public IFileFormatPrompt CreateFileFormatPrompt (IMSBuildFileObject item)
		{
			return new FileFormatPrompt (new SelectFileFormatDialog (item));
		}

		public IMultiConfigOptionsPrompt CreateProjectOptionsPrompt (SolutionItem project)
		{
			return new MultiConfigOptionsPrompt<ProjectOptionsDialog> (new ProjectOptionsDialog (IdeApp.Workbench.RootWindow.ToWindow (), project));
		}

		public ISolutionOptionsPrompt CreateSolutionOptionsPrompt (Solution solution)
		{
			return new SolutionOptionsPrompt (new CombineOptionsDialog (IdeApp.Workbench.RootWindow.ToWindow (), solution));
		}

		public IOptionsPrompt CreateItemOptionsPrompt (WorkspaceObject item)
		{
			return new OptionsPrompt<ItemOptionsDialog> (new ItemOptionsDialog (IdeApp.Workbench.RootWindow.ToWindow (), item));
		}

		public bool RunNewFileDialog (Project parentProject, string basePath, SolutionFolder parentSolutionFolder, string selectedTemplateId)
		{
			using (var nfd = new NewFileDialog (parentProject, basePath, parentSolutionFolder)) {
				if (selectedTemplateId != null)
					nfd.SelectTemplate (selectedTemplateId);
				return MessageService.ShowCustomDialog (nfd.ToDialog ()) == (int)Gtk.ResponseType.Ok;
			}
		}

		public IReadOnlyList<FilePath> SelectFilesToInclude (string title, FilePath baseDirectory, IEnumerable<string> files)
		{
			using (var dialog = new IncludeNewFilesDialog (title, baseDirectory)) {
				dialog.AddFiles (files);
				if (MessageService.ShowCustomDialog (dialog.ToDialog ()) != (int)Gtk.ResponseType.Ok)
					return null;
				return dialog.SelectedFiles;
			}
		}

		public Task<FilePath> CreateNewFolder (FilePath parentFolder)
		{
			return NewFolderDialog.Open (parentFolder);
		}

		public IReferencesPrompt CreateReferencesPrompt ()
		{
			var dialog = new SelectReferenceDialog ();
			dialog.TransientFor = MessageService.RootWindow.ToGtkWindow ();
			return new ReferencesPrompt (dialog);
		}

		public IConfirmProjectDeletePrompt CreateConfirmProjectDeletePrompt (IWorkspaceFileObject item)
		{
			return new ConfirmProjectDeletePrompt (new ConfirmProjectDeleteDialog (item));
		}

		public IAddExternalFilePrompt CreateAddExternalFilePrompt (string file)
		{
			return new AddExternalFilePrompt (new AddExternalFileDialog (file));
		}

		INewProjectDialogBackend IProjectOperationsPresenter.CreateNewProjectDialogBackend ()
		{
			return new GtkNewProjectDialogBackend ();
		}

		sealed class ExportSolutionPrompt : GtkDialogPrompt<ExportSolutionDialog>, IExportSolutionPrompt
		{
			public ExportSolutionPrompt (ExportSolutionDialog dialog) : base (dialog)
			{
			}

			public string TargetFolder => Dialog.TargetFolder;

			public MSBuildFileFormat Format => Dialog.Format;
		}

		sealed class FileFormatPrompt : GtkDialogPrompt<SelectFileFormatDialog>, IFileFormatPrompt
		{
			public FileFormatPrompt (SelectFileFormatDialog dialog) : base (dialog)
			{
			}

			public MSBuildFileFormat Format => Dialog.Format;
		}

		class OptionsPrompt<TDialog> : GtkDialogPrompt<TDialog>, IOptionsPrompt where TDialog : OptionsDialog
		{
			public OptionsPrompt (TDialog dialog) : base (dialog)
			{
			}

			public void SelectPanel (string id)
			{
				Dialog.SelectPanel (id);
			}

			public HashSet<object> ModifiedObjects => Dialog.ModifiedObjects;
		}

		class MultiConfigOptionsPrompt<TDialog> : OptionsPrompt<TDialog>, IMultiConfigOptionsPrompt where TDialog : MultiConfigItemOptionsDialog
		{
			public MultiConfigOptionsPrompt (TDialog dialog) : base (dialog)
			{
			}

			public string CurrentConfig {
				get => Dialog.CurrentConfig;
				set => Dialog.CurrentConfig = value;
			}

			public string CurrentPlatform {
				get => Dialog.CurrentPlatform;
				set => Dialog.CurrentPlatform = value;
			}
		}

		sealed class SolutionOptionsPrompt : MultiConfigOptionsPrompt<CombineOptionsDialog>, ISolutionOptionsPrompt
		{
			public SolutionOptionsPrompt (CombineOptionsDialog dialog) : base (dialog)
			{
			}

			public void ShowRunConfigurationWhenShown (MultiItemSolutionRunConfiguration runConfiguration)
			{
				var optionsDialog = Dialog;
				void shownCallback (object sender, EventArgs args)
				{
					var panel = optionsDialog.GetPanel<SolutionRunConfigurationsPanel> ("General");
					if (panel != null) {
						panel.ShowConfiguration (runConfiguration);
					}
					optionsDialog.Shown -= shownCallback;
				}

				optionsDialog.Shown += shownCallback;
			}
		}

		sealed class ReferencesPrompt : IReferencesPrompt
		{
			readonly SelectReferenceDialog dialog;

			public ReferencesPrompt (SelectReferenceDialog dialog)
			{
				this.dialog = dialog;
			}

			public bool Run ()
			{
				return MessageService.RunCustomDialog (dialog.ToDialog ()) == (int)Gtk.ResponseType.Ok;
			}

			public void SetProject (DotNetProject project)
			{
				dialog.SetProject (project);
			}

			public ProjectReferenceCollection ReferenceInformations => dialog.ReferenceInformations;

			public void Hide ()
			{
				dialog.Hide ();
			}
		}

		sealed class ConfirmProjectDeletePrompt : GtkDialogPrompt<ConfirmProjectDeleteDialog>, IConfirmProjectDeletePrompt
		{
			public ConfirmProjectDeletePrompt (ConfirmProjectDeleteDialog dialog) : base (dialog)
			{
			}

			public List<FilePath> GetFilesToDelete ()
			{
				return Dialog.GetFilesToDelete ();
			}
		}

		sealed class AddExternalFilePrompt : GtkDialogPrompt<AddExternalFileDialog>, IAddExternalFilePrompt
		{
			public AddExternalFilePrompt (AddExternalFileDialog dialog) : base (dialog)
			{
			}

			public override bool Run ()
			{
				int response = MessageService.RunCustomDialog (Dialog.ToDialog ());
				// A dialog emits DeleteEvent rather than Cancel in response to Escape being pressed
				return !(response == (int)Gtk.ResponseType.Cancel || response == (int)Gtk.ResponseType.DeleteEvent);
			}

			public void ShowKeepOption (string dir)
			{
				Dialog.ShowKeepOption (dir);
			}

			public void DisableLinkOption ()
			{
				Dialog.DisableLinkOption ();
			}

			public bool ShowApplyAll {
				get => Dialog.ShowApplyAll;
				set => Dialog.ShowApplyAll = value;
			}

			public AddAction SelectedAction {
				get => Dialog.SelectedAction;
				set => Dialog.SelectedAction = value;
			}

			public bool ApplyToAll {
				get => Dialog.ApplyToAll;
				set => Dialog.ApplyToAll = value;
			}
		}
	}
}
