//
// IPresentationLayer.cs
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

namespace MonoDevelop.Ide.Presentation
{
	public interface IPresentationLayer
	{
		string Id { get; }

		string AddinRegistryName { get; }

		void HandleUnhandledExceptions (Action<Exception, bool> handler);

		void InitializeTypeSystem ();

		void InitializeToolkit (string programName, ref string[] args);

		void EnableToolkitLogging ();

		string ToolkitVersion { get; }

		void InitializeXwt ();

		IMainLoop CreateMainLoop ();

		Func<System.Threading.Tasks.Task> StartSmokeTest (ref string[] args);

		INativeWidgetHost NativeWidgetHost { get; }

		IDialogHost DialogHost { get; }

		IKeyboardHost KeyboardHost { get; }

		ICommandHost CommandHost { get; }

		IDesktopHost DesktopHost { get; }

		internal ICompletionHost CompletionHost { get; }

		internal IEditorHost EditorHost { get; }

		internal IWelcomePageHost WelcomePageHost { get; }

		internal IImageHost ImageHost { get; }

		internal IThemeHost ThemeHost { get; }

		internal ISolutionPadHost SolutionPadHost { get; }

		void RegisterServices ();

		void SetupTheme ();

		void SetupGlobalMenu ();

		void Run (Action started);

		bool ShowAddinLoadErrors (IReadOnlyList<AddinError> errors, bool warning);

		void AttachDialogsToWorkbench ();

		void Shutdown ();
	}
}
