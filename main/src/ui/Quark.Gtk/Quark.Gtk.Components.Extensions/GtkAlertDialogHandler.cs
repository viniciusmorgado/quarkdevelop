// 
// GtkAlertDialogHandler.cs
//  
// Author:
//       Michael Hutchinson <mhutchinson@novell.com>
// 
// Copyright (c) 2010 Novell, Inc.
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
using MonoDevelop.Components.Extensions;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;

namespace Quark.Gtk.Components.Extensions
{
	using Gtk = global::Gtk;

	sealed class GtkAlertDialogHandler : IAlertDialogHandler
	{
		public bool Run (AlertDialogData data)
		{
			var alertDialog = new GtkAlertDialog (data.Message);
			alertDialog.FocusButton (data.Message.DefaultButton);

			if (data.Message.CancellationToken.CanBeCanceled) {
				data.Message.CancellationToken.Register (delegate {
					Gtk.Application.Invoke ((o, args) => {
						if (alertDialog != null) {
							alertDialog.Respond (Gtk.ResponseType.DeleteEvent);
						}
					});
				});
			}

			if (!data.Message.CancellationToken.IsCancellationRequested) {
				using (alertDialog) {
					MessageService.ShowCustomDialog (alertDialog.ToDialog (), data.TransientFor);
					if (alertDialog.ApplyToAll)
						data.ApplyToAll = true;
					data.ResultButton = alertDialog.ResultButton;
				}
			}
			alertDialog = null;

			if (data.ResultButton == null || data.Message.CancellationToken.IsCancellationRequested) {
				data.SetResultToCancelled ();
			}

			return true;
		}
	}
}
