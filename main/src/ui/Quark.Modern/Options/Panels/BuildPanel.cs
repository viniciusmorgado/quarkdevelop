//
// BuildPanel.cs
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

using Avalonia.Controls;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui.Dialogs;
using MonoDevelop.Projects.MSBuild;
using Quark.Modern.Hosting;
using static Quark.Modern.Options.Panels.ModernOptionsLayout;

namespace Quark.Modern.Options.Panels
{
	sealed class BuildPanel : OptionsPanel
	{
		const string SaveGroup = "BuildPanel.Save";

		CheckBox buildBeforeRun;
		CheckBox runWithWarnings;
		CheckBox buildBeforeTests;
		CheckBox skipUnmodified;
		CheckBox parallelBuild;
		ComboBox verbosity;
		RadioButton saveChanges;
		RadioButton promptChanges;
		RadioButton noSave;

		public override MonoDevelop.Components.Control CreatePanelWidget ()
		{
			var preferences = IdeApp.Preferences;
			var action = preferences.BeforeBuildSaveAction.Value;
			var page = Page ();
			page.Children.Add (buildBeforeRun = Check (GettextCatalog.GetString ("Build project before running"), preferences.BuildBeforeExecuting));
			page.Children.Add (runWithWarnings = Check (GettextCatalog.GetString ("Run project if build completed with warnings"), preferences.RunWithWarnings));
			page.Children.Add (buildBeforeTests = Check (GettextCatalog.GetString ("Build project before executing unit tests"), preferences.BuildBeforeRunningTests));
			page.Children.Add (skipUnmodified = Check (GettextCatalog.GetString ("Skip building unmodified projects"), Runtime.Preferences.SkipBuildingUnmodifiedProjects));
			page.Children.Add (parallelBuild = Check (GettextCatalog.GetString ("Enable parallel build of projects"), Runtime.Preferences.ParallelBuild.Value));
			verbosity = Combo ((int)preferences.MSBuildVerbosity.Value,
				GettextCatalog.GetString ("Quiet"), GettextCatalog.GetString ("Minimal"), GettextCatalog.GetString ("Normal"),
				GettextCatalog.GetString ("Detailed"), GettextCatalog.GetString ("Diagnostic"));
			page.Children.Add (Field (GettextCatalog.GetString ("Log verbosity:"), verbosity));
			page.Children.Add (Heading (GettextCatalog.GetString ("File Save Options Before Building")));
			page.Children.Add (saveChanges = Radio (SaveGroup, GettextCatalog.GetString ("Save changes to open documents"), action == BeforeCompileAction.SaveAllFiles));
			page.Children.Add (promptChanges = Radio (SaveGroup, GettextCatalog.GetString ("Prompt to save changes to open documents"), action == BeforeCompileAction.PromptForSave));
			page.Children.Add (noSave = Radio (SaveGroup, GettextCatalog.GetString ("Don't save changes to open documents"), action == BeforeCompileAction.Nothing));
			return page.ToControl ();
		}

		public override void ApplyChanges ()
		{
			var preferences = IdeApp.Preferences;
			preferences.RunWithWarnings.Value = runWithWarnings.IsOn ();
			preferences.BuildBeforeExecuting.Value = buildBeforeRun.IsOn ();
			if (verbosity.SelectedIndex >= 0)
				preferences.MSBuildVerbosity.Value = (MSBuildVerbosity)verbosity.SelectedIndex;
			preferences.BuildBeforeRunningTests.Value = buildBeforeTests.IsOn ();
			Runtime.Preferences.SkipBuildingUnmodifiedProjects.Value = skipUnmodified.IsOn ();
			Runtime.Preferences.ParallelBuild.Value = parallelBuild.IsOn ();
			if (saveChanges.IsOn ())
				preferences.BeforeBuildSaveAction.Value = BeforeCompileAction.SaveAllFiles;
			else if (promptChanges.IsOn ())
				preferences.BeforeBuildSaveAction.Value = BeforeCompileAction.PromptForSave;
			else if (noSave.IsOn ())
				preferences.BeforeBuildSaveAction.Value = BeforeCompileAction.Nothing;
		}
	}
}
