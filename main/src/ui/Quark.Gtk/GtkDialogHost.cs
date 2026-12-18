//
// GtkDialogHost.cs
//
// Author:
//   Mike Krüger <mkrueger@novell.com>
//
// Copyright (C) 2008 Novell, Inc (http://www.novell.com)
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
using MonoDevelop.Components.Extensions;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Gtk;
using MonoDevelop.Ide.Presentation;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Gtk.Gui.Dialogs;
using MonoDevelop.Ide.ProgressMonitoring;
using Quark.Gtk.ProgressMonitoring;
using Mono.Addins.GuiGtk3;
using Quark.Gtk.Components.Extensions;
using Quark.Gtk.Execution;

#if MAC
using AppKit;
using MonoDevelop.Components.Mac;
#endif

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	sealed class GtkDialogHost : IDialogHost
	{
		public static GtkDialogHost Instance { get; } = new GtkDialogHost ();

		readonly object[] defaultHandlers = {
			new GtkAlertDialogHandler (),
			new GtkTextQuestionDialogHandler (),
			new GtkSelectFileDialogHandler (),
			new GtkOpenFileDialogHandler (),
			new GtkAddFileDialogHandler (),
		};

		GtkDialogHost ()
		{
		}

		public IProjectOperationsPresenter ProjectOperations { get; } = new GtkProjectOperationsPresenter ();

		public IExecutionModePresenter ExecutionModes { get; } = new GtkExecutionModePresenter ();

		public IFindInFilesPresenter FindInFiles { get; } = new GtkFindInFilesPresenter ();

		public IOptionsPresenter Options { get; } = new GtkOptionsPresenter ();

		public ProgressMonitor CreateMessageDialogProgressMonitor (bool showProgress, bool allowCancel, bool showDetails, bool hideWhenDone, Window parent)
		{
			return new MessageDialogProgressMonitor (showProgress, allowCancel, showDetails, hideWhenDone, parent);
		}

		public void ShowMessagesDialog (System.Collections.Generic.IEnumerable<string> errors, System.Collections.Generic.IEnumerable<string> warnings, Window parent)
		{
			using (var resultDialog = new MultiMessageDialog () {
				Modal = true,
			}) {
				foreach (var m in errors)
					resultDialog.AddError (m);
				foreach (var m in warnings)
					resultDialog.AddWarning (m);
				MessageService.ShowCustomDialog (resultDialog.ToDialog (), parent);
			}
		}

		public bool RunWizard (MonoDevelop.Ide.Gui.Wizard.IWizardDialogController controller, Xwt.WindowFrame parent)
		{
			using (var dialog = new Quark.Gtk.Gui.Wizard.WizardDialog (controller)) {
				return dialog.Run (parent);
			}
		}

		public void RunAddinManager ()
		{
			// the macOS branch (parenting to the native welcome window) is gone on Linux
			AddinManagerWindow.Run (IdeApp.Workbench.RootWindow);
		}

		public IDialogHandler<T> GetDefaultHandler<T> () where T : PlatformDialogData
		{
			foreach (var handler in defaultHandlers) {
				if (handler is IDialogHandler<T> typedHandler)
					return typedHandler;
			}
			return null;
		}

		public int ShowCustomDialog (Dialog dlg, Window parent)
		{
			Gtk.Dialog dialog = dlg.ToGtkDialog ();
			try {
				return RunCustomDialog (dlg, parent);
			} finally {
				dialog?.Destroy ();
			}
		}

		public int RunCustomDialog (Dialog dlg, Window parent)
		{
			// if dialog is modal, make sure it's parented on any existing modal dialog
			Gtk.Dialog dialog = dlg.ToGtkDialog ();
			if (dialog.Modal) {
				parent = IdeServices.DesktopService.GetParentForModalWindow ();
			}

			//ensure the dialog has a parent
			if (parent == null) {
				if (dialog.TransientFor != null)
					parent = dialog.TransientFor.ToWindow ();
				else
					parent = IdeServices.DesktopService.GetFocusedTopLevelWindow ();
			}

			//TODO: use native parenting API for native windows
			if (parent?.nativeWidget is Gtk.Window) {
				dialog.TransientFor = parent.ToGtkWindow ();
				dialog.DestroyWithParent = true;
			}

			Quark.Gtk.Components.IdeThemeGtkExtensions.ApplyTheme (dialog);

			if (dialog.Title == null)
				dialog.Title = BrandingService.ApplicationName;

#if MAC
			Runtime.RunInMainThread (() => {
				// If there is a native NSWindow model window running, we need
				// to show the new dialog over that window.
				if (NSApplication.SharedApplication.ModalWindow != null || parent?.nativeWidget is NSWindow) {
					if (dialog.Modal) {
						EventHandler shownHandler = null;
						shownHandler = (s, e) => {
							ShowCustomModalDialog (dialog, parent);
							dialog.Shown -= shownHandler;
						};
						dialog.Shown += shownHandler;
					} else {
						// If parent is a native NSWindow, run the dialog modally anyway
						ShowCustomModalDialog (dialog, parent);
					}
				} else {
					PlaceDialog (dialog, parent);
				}
			}).Wait ();
#endif

			var initialRootWindow = Xwt.MessageDialog.RootWindow;
			try {
				Xwt.MessageDialog.RootWindow = Xwt.Toolkit.CurrentEngine.WrapWindow (dialog);
				IdeApp.DisableIdleActions ();
				IdeApp.CommandService.RegisterTopWindow (dialog.ToWindow ());
				int result = GtkWorkarounds.RunDialogWithNotification (dialog);
				// Focus parent window once the dialog is ran, as focus gets lost
				if (parent != null) {
					IdeServices.DesktopService.FocusWindow (parent);
				}

				return result;
			} finally {
				Xwt.MessageDialog.RootWindow = initialRootWindow;
				IdeApp.EnableIdleActions ();
			}
		}

#if MAC

		static void ShowCustomModalDialog (Gtk.Window dialog, Window parent)
		{
			CenterWindow (dialog, parent);

			var nsdialog = GtkMacInterop.GetNSWindow (dialog);
			// Make the GTK window modal WRT the current modal NSWindow

			NSWindow nativeParent = null;
			try {
				nativeParent = parent;
				if (nativeParent.Handle == nsdialog.Handle)
					throw new InvalidOperationException ("Can't add dialog as child to itself.");
				nativeParent.AddChildWindow (nsdialog, NSWindowOrderingMode.Above);
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Failed to get the native parent window", ex);
			}
			var s = NSApplication.SharedApplication.BeginModalSession (nsdialog);
			void unrealizer (object sender, EventArgs e)
			{
				if (nativeParent != null) {
					nativeParent.RemoveChildWindow (nsdialog);
				}
				NSApplication.SharedApplication.EndModalSession (s);
				dialog.Unrealized -= unrealizer;
			}
			dialog.Unrealized += unrealizer;

		}
#endif

		public void PlaceDialog (Window childControl, Window parent)
		{
			//HACK: this is a workaround for broken automatic window placement on Mac
			if (!Platform.IsMac)
				return;

			if (parent == null) {
				if (childControl.nativeWidget is Gtk.Window gtkChild) {
					if (gtkChild.Modal)
						parent = IdeServices.DesktopService.GetParentForModalWindow ();
				}
			}

			CenterWindow (childControl, parent);
		}

		static void CenterWindow (Window childControl, Window parentControl)
		{
			var gtkChild = childControl?.nativeWidget as Gtk.Window;
			var gtkParent = parentControl?.nativeWidget as Gtk.Window;
#if MAC
			var nsChild = childControl?.nativeWidget as NSWindow;
			var nsParent = parentControl?.nativeWidget as NSWindow ?? parentControl;

			if (nsChild != null) {
				if (nsParent == null || !nsParent.IsVisible) {
					nsChild.Center ();
				} else {
					int x = (int) (nsParent.Frame.Left + (nsParent.Frame.Width - nsChild.Frame.Width) / 2);
					int y = (int) (nsParent.Frame.Top + (nsParent.Frame.Height - nsChild.Frame.Height) / 2);
					nsChild.SetFrameOrigin (new CoreGraphics.CGPoint (x, y));
				}

				return;
			}
#endif
			if (gtkChild != null) {
				gtkChild.Show ();
				int x, y;
				gtkChild.GetSize (out var w, out var h);
				if (gtkParent != null) {
					gtkParent.GetSize (out var winw, out var winh);
					gtkParent.GetPosition (out var winx, out var winy);
					x = Math.Max (0, (winw - w) / 2) + winx;
					y = Math.Max (0, (winh - h) / 2) + winy;
					gtkChild.Move (x, y);
#if MAC
				} else if (nsParent != null) {
					x = (int) (nsParent.Frame.Left + (nsParent.Frame.Width - w) / 2);
					y = (int) (nsParent.Frame.Top + (nsParent.Frame.Height - h) / 2);
					nsChild = GtkMacInterop.GetNSWindow (gtkChild);
					if (nsChild != null) {
						nsChild.SetFrameOrigin (new CoreGraphics.CGPoint (x, y));
					} else {
						gtkChild.Move (x, y);
					}
#endif
				} else {
#if MAC
					// There is no parent, so just center the dialog
					nsChild = GtkMacInterop.GetNSWindow (gtkChild);
					if (nsChild != null) {
						nsChild.Center ();
					}
#else
					gtkChild.SetPosition (Gtk.WindowPosition.Center);
#endif
				}
			}
		}
	}
}
