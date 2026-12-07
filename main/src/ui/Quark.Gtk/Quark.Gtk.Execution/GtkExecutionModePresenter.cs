// 
// GtkExecutionModePresenter.cs
//  
// Author:
//       Lluis Sanchez Gual <lluis@novell.com>
// 
// Copyright (c) 2009 Novell, Inc (http://www.novell.com)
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

using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Core.Execution;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Execution;
using Quark.Gtk.Execution;
using MonoDevelop.Ide.Presentation;
using MonoDevelop.Projects;

namespace Quark.Gtk.Execution
{
	using Gtk = global::Gtk;

	sealed class GtkExecutionModePresenter : IExecutionModePresenter
	{
		public void ShowExecutionModeManager (CommandExecutionContext context)
		{
			using (var dlg = new CustomExecutionModeManagerDialog (context))
				MessageService.ShowCustomDialog (dlg.ToDialog ());
		}

		public bool IsRunWithPromptRequested ()
		{
			Gdk.ModifierType mtype;
			return Gtk.Global.GetCurrentEventState (out mtype) && (mtype & Gdk.ModifierType.ControlMask) != 0;
		}

		public ICustomExecutionModePrompt CreateCustomExecutionModePrompt ()
		{
			return new CustomExecutionModePrompt (new CustomExecutionModeDialog ());
		}

		public IRunWithCustomParametersPrompt CreateRunWithCustomParametersPrompt (Project project)
		{
			return new RunWithCustomParametersPrompt (new RunWithCustomParametersDialog (project));
		}

		public IExecutionModeSelectorPrompt CreateExecutionModeSelectorPrompt ()
		{
			return new ExecutionModeSelectorPrompt (new ExecutionModeSelectorDialog ());
		}

		public IExecutionConfigurationEditor CreateCustomArgsEditor ()
		{
			return new CustomExecutionModeWidget ();
		}

		sealed class CustomExecutionModePrompt : GtkDialogPrompt<CustomExecutionModeDialog>, ICustomExecutionModePrompt
		{
			public CustomExecutionModePrompt (CustomExecutionModeDialog dialog) : base (dialog)
			{
			}

			public void Initialize (CommandExecutionContext context, IExecutionMode modeToExecute, IExecutionMode data)
			{
				Dialog.Initialize (context, modeToExecute, (CustomExecutionMode)data);
			}

			public IExecutionMode GetConfigurationData ()
			{
				return Dialog.GetConfigurationData ();
			}

			public bool Save => Dialog.Save;
		}

		sealed class ExecutionModeSelectorPrompt : IExecutionModeSelectorPrompt
		{
			readonly ExecutionModeSelectorDialog dialog;

			public ExecutionModeSelectorPrompt (ExecutionModeSelectorDialog dialog)
			{
				this.dialog = dialog;
			}

			public void Load (IRunTarget item)
			{
				dialog.Load (item);
			}

			public Xwt.Command Run ()
			{
				return dialog.Run ();
			}

			public RunConfiguration SelectedConfiguration => dialog.SelectedConfiguration;

			public IExecutionMode SelectedExecutionMode => dialog.SelectedExecutionMode;

			public IExecutionModeSet SelectedExecutionModeSet => dialog.SelectedExecutionModeSet;

			public void Dispose ()
			{
				dialog.Dispose ();
			}
		}

		sealed class RunWithCustomParametersPrompt : IRunWithCustomParametersPrompt
		{
			readonly RunWithCustomParametersDialog dialog;

			public RunWithCustomParametersPrompt (RunWithCustomParametersDialog dialog)
			{
				this.dialog = dialog;
			}

			public Xwt.Command Run (Window parent)
			{
				return dialog.Run (parent);
			}

			public RunConfiguration SelectedConfiguration => dialog.SelectedConfiguration;

			public IExecutionMode SelectedExecutionMode => dialog.SelectedExecutionMode;

			public void Dispose ()
			{
				dialog.Dispose ();
			}
		}
	}
}
