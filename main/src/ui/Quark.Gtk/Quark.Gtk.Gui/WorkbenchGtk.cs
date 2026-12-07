//
// WorkbenchGtk.cs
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
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.MainToolbar;
using Quark.Gtk.Components.MainToolbar;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Ide.Projects;
using Quark.Gtk.Projects;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide;

	public static class WorkbenchGtkExtensions
	{
		static Properties properties = ((Properties)PropertyService.Get (
			"MonoDevelop.TextEditor.Document.Document.DefaultDocumentAggregatorProperties",
			new Properties ()));

		extension(Workbench workbench)
		{
			public Gtk.Window RootWindow {
				get { return (Gtk.Window)workbench.Shell; }
			}

			internal MainToolbarController Toolbar {
				get {
					return ((DefaultWorkbench)workbench.Shell).Toolbar;
				}
			}

			public void ShowGlobalPreferencesDialog (Gtk.Window parentWindow)
			{
				workbench.ShowGlobalPreferencesDialog (parentWindow.ToWindow (), null);
			}

			public void ShowGlobalPreferencesDialog (Window parentWindow, string panelId, Action<OptionsDialog> configurationAction = null)
			{
				if (parentWindow == null && IdeApp.Workbench.RootWindow.Visible)
					parentWindow = IdeApp.Workbench.RootWindow.ToWindow ();

				OptionsDialog ops = new OptionsDialog (
					parentWindow,
					properties,
					"/MonoDevelop/Ide/GlobalOptionsDialog");

				ops.Title = Platform.IsWindows
					? GettextCatalog.GetString ("Options")
					: GettextCatalog.GetString ("Preferences");

				try {
					if (panelId != null)
						ops.SelectPanel (panelId);
					if (configurationAction != null)
						configurationAction (ops);
					if (MessageService.RunCustomDialog (ops.ToDialog (), parentWindow) == (int)Gtk.ResponseType.Ok) {
						PropertyService.SaveProperties ();
						MonoDevelop.Projects.Policies.PolicyService.SavePolicies ();
					}
				} finally {
					ops.Destroy ();
					ops.Dispose ();
				}
			}

			public void ShowDefaultPoliciesDialog (Window parentWindow)
			{
				workbench.ShowDefaultPoliciesDialog (parentWindow, null);
			}

			public void ShowDefaultPoliciesDialog (Window parentWindow, string panelId)
			{
				if (parentWindow == null)
					parentWindow = IdeServices.DesktopService.GetFocusedTopLevelWindow ();

				var ops = new DefaultPolicyOptionsDialog (parentWindow);

				try {
					if (panelId != null)
						ops.SelectPanel (panelId);

					MessageService.RunCustomDialog (ops.ToDialog (), parentWindow);
				} finally {
					ops.Destroy ();
					ops.Dispose ();
				}
			}
		}
	}
}
