//
// PlatformServiceGtk.cs
//
// Author:
//   Geoff Norton  <gnorton@novell.com>
//
// Copyright (C) 2007 Novell, Inc (http://www.novell.com)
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

using MonoDevelop.Components.MainToolbar;
using Quark.Gtk.Components.MainToolbar;
using MonoDevelop.Core;

namespace Quark.Gtk.Desktop
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide.Desktop;
	using MonoDevelop.Ide;

	static class PlatformServiceGtkExtensions
	{
		extension(PlatformService platform)
		{
			/// <summary>
			/// Grab the desktop focus for the window.
			/// </summary>
			internal void GrabDesktopFocus (Gtk.Window window)
			{
				if (Platform.IsWindows && window.IsRealized) {
					/* On Windows calling Present() will break out of window edge snapping mode. */
					window.GdkWindow.Focus (0);
					window.GdkWindow.Raise ();
				} else {
					window.Present ();
				}
			}

			internal void RemoveWindowShadow (Gtk.Window window)
			{
			}

			internal void SetMainWindowDecorations (Gtk.Window window)
			{
			}

			internal IMainToolbarView CreateMainToolbar (Gtk.Window window)
			{
				// This is overridden by MacPlatform
#if MAC
				return null;
#else
				return new MainToolbar ();
#endif
			}

			internal void AttachMainToolbar (Gtk.VBox parent, IMainToolbarView toolbar)
			{
#if !MAC
				var toolbarBox = new Gtk.HBox ();
				parent.PackStart (toolbarBox, false, false, 0);
				toolbarBox.PackStart ((MainToolbar)toolbar, true, true, 0);
#endif
			}

			internal void AddChildWindow (Gtk.Window parent, Gtk.Window child)
			{
			}

			internal void RemoveChildWindow (Gtk.Window parent, Gtk.Window child)
			{
			}

			internal void PlaceWindow (Gtk.Window window, int x, int y, int width, int height)
			{
				window.Move (x, y);
				window.Resize (width, height);
			}
		}
	}
}
