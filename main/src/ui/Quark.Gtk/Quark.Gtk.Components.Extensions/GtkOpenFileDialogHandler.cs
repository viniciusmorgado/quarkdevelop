// 
// FileOpenDialog.cs
//  
// Author:
//       Lluis Sanchez Gual <lluis@novell.com>
// 
// Copyright (c) 2010 Novell, Inc (http://www.novell.com)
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
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Extensions;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Projects.Text;

namespace Quark.Gtk.Components.Extensions
{
	using Gtk = global::Gtk;

	sealed class GtkOpenFileDialogHandler : IOpenFileDialogHandler
	{
		public bool Run (OpenFileDialogData data)
		{
			var win = new FileSelectorDialog (data.Title, data.Action.ToGtkAction ());
			win.SelectedEncoding = TextEncoding.GetEncoding (data.Encoding);
			win.ShowEncodingSelector = data.ShowEncodingSelector;
			win.ShowViewerSelector = data.ShowViewerSelector;
			bool pathAlreadySet = false;
			win.CurrentFolderChanged += (s, e) => {
				var selectedPath = data.OnDirectoryChanged (data.Owner, win.CurrentFolder);
				if (selectedPath.IsNull)
					return;
				data.SelectedFiles = new FilePath[] { selectedPath };
				pathAlreadySet = true;
				win.Respond (Gtk.ResponseType.Cancel);
			};

			GtkFileSelectorProperties.SetDefaultProperties (win, data);

			try {
				var result = MessageService.RunCustomDialog (win.ToDialog (), data.TransientFor ?? MessageService.RootWindow);
				if (result == (int)Gtk.ResponseType.Ok) {
					GtkFileSelectorProperties.GetDefaultProperties (win, data);
					data.Encoding = win.SelectedEncoding?.Encoding;
					data.CloseCurrentWorkspace = win.CloseCurrentWorkspace;
					data.SelectedViewer = win.SelectedViewer;
					return true;
				} else
					return pathAlreadySet;
			} finally {
				win.Destroy ();
				win.Dispose ();
			}
		}
	}
}
