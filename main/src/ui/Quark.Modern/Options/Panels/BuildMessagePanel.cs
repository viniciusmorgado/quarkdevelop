//
// BuildMessagePanel.cs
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
	sealed class BuildMessagePanel : OptionsPanel
	{
		ComboBox jumpToFirst;
		ComboBox errorPadAfter;
		ComboBox messageBubbles;

		public override MonoDevelop.Components.Control CreatePanelWidget ()
		{
			var preferences = IdeApp.Preferences;
			var never = GettextCatalog.GetString ("Never");
			var page = Page ();
			page.Children.Add (Heading (GettextCatalog.GetString ("Errors and Warnings")));
			jumpToFirst = Combo ((int)preferences.JumpToFirstErrorOrWarning.Value, never, GettextCatalog.GetString ("Error"), GettextCatalog.GetString ("Error or Warning"));
			page.Children.Add (Field (GettextCatalog.GetString ("Jump to first error or warning:"), jumpToFirst));
			errorPadAfter = Combo ((int)preferences.ShowErrorPadAfterBuild.Value, never, GettextCatalog.GetString ("Always"), GettextCatalog.GetString ("On Errors"), GettextCatalog.GetString ("On Errors or Warnings"));
			page.Children.Add (Field (GettextCatalog.GetString ("Show error pad:"), errorPadAfter));
			messageBubbles = Combo ((int)preferences.ShowMessageBubbles.Value, never, GettextCatalog.GetString ("For Errors"), GettextCatalog.GetString ("For Errors and Warnings"));
			page.Children.Add (Field (GettextCatalog.GetString ("Show message bubbles:"), messageBubbles));
			return page.ToControl ();
		}

		public override void ApplyChanges ()
		{
			var preferences = IdeApp.Preferences;
			if (jumpToFirst.SelectedIndex >= 0)
				preferences.JumpToFirstErrorOrWarning.Value = (JumpToFirst)jumpToFirst.SelectedIndex;
			if (errorPadAfter.SelectedIndex >= 0)
				preferences.ShowErrorPadAfterBuild.Value = (BuildResultStates)errorPadAfter.SelectedIndex;
			if (messageBubbles.SelectedIndex >= 0)
				preferences.ShowMessageBubbles.Value = (ShowMessageBubbles)messageBubbles.SelectedIndex;
		}
	}
}
