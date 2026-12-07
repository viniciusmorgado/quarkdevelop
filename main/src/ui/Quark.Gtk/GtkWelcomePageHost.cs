//
// GtkWelcomePageHost.cs
//
// Author:
//       Lluis Sanchez Gual <lluis@xamarin.com>
//
// Copyright (c) 2012 Xamarin Inc. (http://xamarin.com)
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
using System.Linq;
using Mono.Addins;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Ide.Presentation;
using MonoDevelop.Ide.WelcomePage;
using Quark.Gtk.WelcomePage;

namespace Quark.Gtk
{
	sealed class GtkWelcomePageHost : IWelcomePageHost
	{
		public static readonly GtkWelcomePageHost Instance = new GtkWelcomePageHost ();

		GtkWelcomePageHost ()
		{
		}

		public object CreateWelcomePage ()
		{
			var provider = AddinManager.GetExtensionObjects<IWelcomePageProvider> ().FirstOrDefault ();
			return new WelcomePageFrame ((provider != null ? provider.CreateWidget () : new DefaultWelcomePage ().ToControl ()).ToGtkWidget ());
		}

		public void ShowWelcomePage (object page, bool animate)
		{
			var welcomePage = (WelcomePageFrame)page;
			welcomePage.UpdateProjectBar ();

			var rootWindow = (DefaultWorkbench)IdeApp.Workbench.RootWindow;
			if (rootWindow.BottomBar is MonoDevelopStatusBar statusBar) {
				statusBar.Visible = false;
			}

			if (rootWindow.DockFrame is Quark.Gtk.Components.Docking.DockFrame dockFrame) {
				dockFrame.AddOverlayWidget (welcomePage, animate);
			}
			welcomePage.GrabFocus ();
		}

		public void HideWelcomePage (bool animate)
		{
			((DefaultWorkbench)IdeApp.Workbench.RootWindow).BottomBar.Show ();
			((DefaultWorkbench)IdeApp.Workbench.RootWindow).DockFrame.RemoveOverlayWidget (animate);
		}

		public void OnMainWindowHidden (Action handler)
		{
			IdeApp.Workbench.RootWindow.Hidden += (sender, e) => handler ();
		}
	}
}
