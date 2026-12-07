// GtkCompletionHost.cs
//
// Author:
//   Lluis Sanchez Gual <lluis@novell.com>
//
// Copyright (c) 2005 Novell, Inc (http://www.novell.com)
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
//
//

using System;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.CodeCompletion;
using Quark.Gtk.CodeCompletion;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	sealed class GtkCompletionHost : ICompletionHost
	{
		public static readonly GtkCompletionHost Instance = new GtkCompletionHost ();

		GtkCompletionHost ()
		{
		}

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
		public ICompletionView CreateCompletionView ()
		{
			return new CompletionListWindowGtk ();
		}

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
		public ICompletionView CreateDialogCompletionView ()
		{
			var gtkWindow = new CompletionListWindowGtk (Gtk.WindowType.Toplevel);
			gtkWindow.TypeHint = Gdk.WindowTypeHint.Dialog;
			gtkWindow.Decorated = false;
			return gtkWindow;
		}

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
		public IParameterInformationView CreateParameterInformationView ()
		{
			return new ParameterInformationWindow ();
		}

		public void TrackMainWindow (Action destroyed, Action stateChanged)
		{
			IdeApp.Workbench.RootWindow.Destroyed += (sender, e) => destroyed ();
			IdeApp.Workbench.RootWindow.WindowStateEvent += (o, args) => stateChanged ();
		}

		public void TrackMainWindowDestroyed (Action destroyed)
		{
			IdeApp.Workbench.RootWindow.Destroyed += (sender, e) => destroyed ();
		}
	}
}
