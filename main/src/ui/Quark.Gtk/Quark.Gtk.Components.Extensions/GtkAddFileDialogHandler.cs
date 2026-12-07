// 
// GtkAddFileDialogHandler.cs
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

using System;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Extensions;

namespace Quark.Gtk.Components.Extensions
{
	using Gtk = global::Gtk;

	sealed class GtkAddFileDialogHandler : IAddFileDialogHandler
	{
		public bool Run (AddFileDialogData data)
		{
			FileSelector fdiag = new FileSelector (data.Title);

			fdiag.ShowHidden = data.ShowHidden;

			//add a combo that can be used to override the default build action
			Gtk.ComboBox combo = new Gtk.ComboBox (data.BuildActions ?? Array.Empty<string> ());
			combo.Sensitive = false;
			combo.Active = 0;
			combo.RowSeparatorFunc = delegate (Gtk.ITreeModel model, Gtk.TreeIter iter) {
				return "--" == ((string)model.GetValue (iter, 0));
			};

			Gtk.CheckButton check = new Gtk.CheckButton (GettextCatalog.GetString ("Override default build action"));
			check.Toggled += delegate { combo.Sensitive = check.Active; };

			Gtk.HBox box = new Gtk.HBox ();
			fdiag.ExtraWidget = box;
			box.PackStart (check, false, false, 4);
			box.PackStart (combo, false, false, 4);
			box.ShowAll ();

			GtkFileSelectorProperties.SetDefaultProperties (fdiag, data);

			int result;

			try {
				result = MessageService.RunCustomDialog (fdiag.ToDialog (), data.TransientFor ?? MessageService.RootWindow);
				GtkFileSelectorProperties.GetDefaultProperties (fdiag, data);
				if (check.Active)
					data.OverrideAction = Gtk3CompatExtensions.GetActiveText (combo);
				else
					data.OverrideAction = null;
				return result == (int)Gtk.ResponseType.Ok;
			} finally {
				fdiag.Destroy ();
				fdiag.Dispose ();
			}
		}
	}
}
