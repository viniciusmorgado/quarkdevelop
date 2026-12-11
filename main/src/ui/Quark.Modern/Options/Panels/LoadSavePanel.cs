//
// LoadSavePanel.cs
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
using Quark.Modern.Hosting;
using static Quark.Modern.Options.Panels.ModernOptionsLayout;

namespace Quark.Modern.Options.Panels
{
	sealed class LoadSavePanel : OptionsPanel
	{
		const string StartupGroup = "LoadSavePanel.Startup";

		TextBox solutionLocation;
		CheckBox loadUserData;
		RadioButton startWindow;
		RadioButton previousSolution;
		RadioButton emptyEnvironment;
		CheckBox backupCopies;

		public override MonoDevelop.Components.Control CreatePanelWidget ()
		{
			var preferences = IdeApp.Preferences;
			var startup = preferences.StartupBehaviour.Value;
			var page = Page ();
			page.Children.Add (Field (GettextCatalog.GetString ("Default solution location:"), solutionLocation = new TextBox { Text = preferences.ProjectsDefaultPath.Value ?? "" }));
			page.Children.Add (Heading (GettextCatalog.GetString ("Load")));
			page.Children.Add (loadUserData = Check (GettextCatalog.GetString ("Load user-specific settings with the document"), preferences.LoadDocumentUserProperties));
			page.Children.Add (Heading (GettextCatalog.GetString ("Start")));
			page.Children.Add (startWindow = Radio (StartupGroup, GettextCatalog.GetString ("Always show me the Start Window"), startup == OnStartupBehaviour.ShowStartWindow));
			page.Children.Add (previousSolution = Radio (StartupGroup, GettextCatalog.GetString ("Load previous solution on startup"), startup == OnStartupBehaviour.LoadPreviousSolution));
			page.Children.Add (emptyEnvironment = Radio (StartupGroup, GettextCatalog.GetString ("Show empty environment"), startup == OnStartupBehaviour.EmptyEnvironment));
			page.Children.Add (Heading (GettextCatalog.GetString ("Save")));
			page.Children.Add (backupCopies = Check (GettextCatalog.GetString ("Always create backup copy"), preferences.CreateFileBackupCopies));
			return page.ToControl ();
		}

		public override bool ValidateChanges ()
		{
			var path = solutionLocation.Text ?? "";
			if (path.Length > 0 && !FileService.IsValidPath (path)) {
				MessageService.ShowError (GettextCatalog.GetString ("Invalid project path specified"));
				return false;
			}
			return true;
		}

		public override void ApplyChanges ()
		{
			var preferences = IdeApp.Preferences;
			if (startWindow.IsOn ())
				preferences.StartupBehaviour.Value = OnStartupBehaviour.ShowStartWindow;
			else if (previousSolution.IsOn ())
				preferences.StartupBehaviour.Value = OnStartupBehaviour.LoadPreviousSolution;
			else if (emptyEnvironment.IsOn ())
				preferences.StartupBehaviour.Value = OnStartupBehaviour.EmptyEnvironment;
			preferences.LoadDocumentUserProperties.Value = loadUserData.IsOn ();
			preferences.CreateFileBackupCopies.Value = backupCopies.IsOn ();
			preferences.ProjectsDefaultPath.Value = solutionLocation.Text ?? "";
		}
	}
}
