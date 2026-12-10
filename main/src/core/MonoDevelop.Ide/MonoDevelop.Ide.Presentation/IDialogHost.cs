//
// IDialogHost.cs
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

using MonoDevelop.Components;
using MonoDevelop.Components.Extensions;
using MonoDevelop.Core;

namespace MonoDevelop.Ide.Presentation
{
	public interface IDialogHost
	{
		int RunCustomDialog (Dialog dialog, Window parent);

		int ShowCustomDialog (Dialog dialog, Window parent);

		void PlaceDialog (Window child, Window parent);

		IDialogHandler<T> GetDefaultHandler<T> () where T : PlatformDialogData;

		void RunAddinManager ();

		ProgressMonitor CreateMessageDialogProgressMonitor (bool showProgress, bool allowCancel, bool showDetails, bool hideWhenDone, Window parent);

		void ShowMessagesDialog (System.Collections.Generic.IEnumerable<string> errors, System.Collections.Generic.IEnumerable<string> warnings, Window parent);

		bool RunWizard (MonoDevelop.Ide.Gui.Wizard.IWizardDialogController controller, Xwt.WindowFrame parent);

		IProjectOperationsPresenter ProjectOperations { get; }

		IExecutionModePresenter ExecutionModes { get; }

		IFindInFilesPresenter FindInFiles { get; }

		IOptionsPresenter Options { get; }
	}
}
