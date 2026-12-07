//
// GtkFindInFilesPresenter.cs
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

using MonoDevelop.Ide.FindInFiles;
using Quark.Gtk.FindInFiles;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk
{
	sealed class GtkFindInFilesPresenter : IFindInFilesPresenter
	{
		public void ShowFind ()
		{
			FindInFilesDialog.ShowFind ();
		}

		public void ShowReplace ()
		{
			FindInFilesDialog.ShowReplace ();
		}

		public void FindInPath (string path)
		{
			FindInFilesDialog.FindInPath (path);
		}

		public void Search (string findPattern, Scope scope, FilterOptions options)
		{
			FindInFilesDialog.SearchReplace (findPattern, null, scope, options, null, null);
		}
	}
}
