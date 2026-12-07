//
// IdeApp.DesktopServiceGtk.cs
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
using MonoDevelop.Components.MainToolbar;
using Quark.Gtk.Components.MainToolbar;
using MonoDevelop.Ide.Desktop;
using Quark.Gtk.Desktop;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide;

	public static class DesktopServiceGtkExtensions
	{
		extension(DesktopService desktop)
		{
			public Xwt.Drawing.Image GetIconForFile (string filename, Gtk.IconSize size)
			{
				return desktop.PlatformService.GetIconForFile (filename).WithSize (size);
			}

			public Xwt.Drawing.Image GetIconForType (string mimeType, Gtk.IconSize size)
			{
				return desktop.PlatformService.GetIconForType (mimeType).WithSize (size);
			}

			/// <summary>
			/// Grab the desktop focus for the window.
			/// </summary>
			internal void GrabDesktopFocus (Gtk.Window window)
			{
				desktop.PlatformService.GrabDesktopFocus (window);
			}

			internal MainToolbarController CreateMainToolbar (Gtk.Window window)
			{
				return new MainToolbarController (desktop.PlatformService.CreateMainToolbar (window));
			}

			internal void AttachMainToolbar (Gtk.VBox parent, MainToolbarController toolbar)
			{
				desktop.PlatformService.AttachMainToolbar (parent, toolbar.ToolbarView);
				toolbar.Initialize ();
			}

			internal void AddChildWindow (Gtk.Window parent, Gtk.Window child)
			{
				desktop.PlatformService.AddChildWindow (parent, child);
			}

			internal void RemoveChildWindow (Gtk.Window parent, Gtk.Window child)
			{
				desktop.PlatformService.RemoveChildWindow (parent, child);
			}

			internal void PlaceWindow (Gtk.Window window, int x, int y, int width, int height)
			{
				desktop.PlatformService.PlaceWindow (window, x, y, width, height);
			}
		}
	}
}
