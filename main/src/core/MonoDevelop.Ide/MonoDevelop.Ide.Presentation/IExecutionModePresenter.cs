//
// IExecutionModePresenter.cs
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
using MonoDevelop.Components;
using MonoDevelop.Core.Execution;
using MonoDevelop.Ide.Execution;
using MonoDevelop.Projects;

namespace MonoDevelop.Ide.Presentation
{
	public interface IExecutionModePresenter
	{
		void ShowExecutionModeManager (CommandExecutionContext context);

		bool IsRunWithPromptRequested ();

		ICustomExecutionModePrompt CreateCustomExecutionModePrompt ();

		IRunWithCustomParametersPrompt CreateRunWithCustomParametersPrompt (Project project);

		IExecutionModeSelectorPrompt CreateExecutionModeSelectorPrompt ();

		IExecutionConfigurationEditor CreateCustomArgsEditor ();
	}

	public interface ICustomExecutionModePrompt : IDialogPrompt, IDisposable
	{
		void Initialize (CommandExecutionContext context, IExecutionMode modeToExecute, IExecutionMode data);

		IExecutionMode GetConfigurationData ();

		bool Save { get; }
	}

	public interface IExecutionModeSelectorPrompt : IDisposable
	{
		void Load (IRunTarget item);

		Xwt.Command Run ();

		RunConfiguration SelectedConfiguration { get; }

		IExecutionMode SelectedExecutionMode { get; }

		IExecutionModeSet SelectedExecutionModeSet { get; }
	}

	public interface IRunWithCustomParametersPrompt : IDisposable
	{
		Xwt.Command Run (Window parent);

		RunConfiguration SelectedConfiguration { get; }

		IExecutionMode SelectedExecutionMode { get; }
	}
}
