//
// GtkDebuggerPresenter.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Mono.Addins;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Debugger.Viewers;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Components;
using Quark.Gtk;
using Quark.Gtk.Components;
using Quark.Gtk.Components.AtkCocoaHelper;

namespace MonoDevelop.Debugger
{
	sealed class GtkDebuggerPresenter : IDebuggerPresenter
	{
		static ExceptionCaughtMessage exceptionMessage;

		readonly BusyEvaluator busyEvaluator = new BusyEvaluator ();

		Document disassemblyDoc;
		DisassemblyView disassemblyView;
		Document noSourceDoc;
		NoSourceView noSourceView;

		internal static ExceptionCaughtMessage ExceptionCaughtMessage => exceptionMessage;

		public void ShowExceptionCaught (ExceptionInfo exception, FilePath file, int line, int column)
		{
			var message = new ExceptionCaughtMessage (exception, file, line, column);
			exceptionMessage = message;
			if (!file.IsNull)
				message.ShowButton ();
			else
				message.ShowDialog ();
			message.Closed += (o, args) => {
				if (exceptionMessage == message)
					exceptionMessage = null;
			};
		}

		public void HideExceptionCaught ()
		{
			if (exceptionMessage != null) {
				exceptionMessage.Dispose ();
				exceptionMessage = null;
			}
		}

		public void UpdateBusyState (BusyStateEventArgs args) => busyEvaluator.UpdateBusyState (args);

		public bool IsBusyEvaluatorVisible => busyEvaluator.Dialog.Visible;

		public void ShowBusyEvaluator () =>
			MessageService.PlaceDialog (busyEvaluator.Dialog.ToWindow (), MessageService.RootWindow);

		internal static IEnumerable<ValueVisualizer> GetValueVisualizers (ObjectValue value)
		{
			foreach (object v in AddinManager.GetExtensionObjects ("/MonoDevelop/Debugging/ValueVisualizers", false)) {
				if (v is ValueVisualizer visualizer && visualizer.CanVisualize (value))
					yield return visualizer;
			}
		}

		public bool HasValueVisualizers (ObjectValue value) => GetValueVisualizers (value).Any ();

		public bool ShowValueVisualizer (ObjectValue value)
		{
			using (var dlg = new ValueVisualizerDialog ()) {
				dlg.Show (value);
				return MessageService.ShowCustomDialog (dlg.ToDialog ()) == (int)Gtk.ResponseType.Ok;
			}
		}

		public static void ShowPreviewVisualizer (ObjectValue value, Control widget, Gdk.Rectangle previewButtonArea) =>
			PreviewWindowManager.Show (value, widget, previewButtonArea);

		public bool ShowBreakpointProperties (ref BreakEvent breakEvent, BreakpointType breakpointType)
		{
			using (var dlg = new BreakpointPropertiesDialog (breakEvent, breakpointType)) {
				Xwt.WindowFrame parentWindow = Xwt.Toolkit.CurrentEngine.WrapWindow (IdeApp.Workbench.RootWindow);
				Xwt.Command response = dlg.Run (parentWindow);
				if (breakEvent == null)
					breakEvent = dlg.GetBreakEvent ();
				return response == Xwt.Command.Ok;
			}
		}

		public void ShowExpressionEvaluator (string expression)
		{
			var dlg = new ExpressionEvaluatorDialog ();
			if (expression != null)
				dlg.Expression = expression;
			dlg.TransientFor = MessageService.RootWindow.ToGtkWindow ();
			dlg.Show ();
			MessageService.PlaceDialog (dlg.ToWindow (), MessageService.RootWindow);
		}

		public void AddWatch (string expression)
		{
			var pad = IdeApp.Workbench.GetPad<WatchPad> ();
			var wp = (WatchPad)pad.Content;

			pad.BringToFront (false);
			wp.AddWatch (expression);
		}

		public void Announce (string message) =>
			IdeApp.Workbench.RootWindow.Accessible.MakeAccessibilityAnnouncement (message);

		public void DebugApplication () => GtkDebugApplicationDialog.Run ();

		public void AttachToProcess () => GtkAttachToProcessDialog.Run ();

		public async Task ShowNoSourceAsync (DebuggerSessionOptions options, StackFrame frame, bool disassemblySupported)
		{
			if (noSourceDoc == null) {
				noSourceView = new NoSourceView ();
				noSourceView.Update (options, frame, disassemblySupported);
				noSourceDoc = await IdeApp.Workbench.OpenDocument (noSourceView, true);
				noSourceDoc.Closed += delegate {
					noSourceDoc = null;
					noSourceView = null;
				};
			} else {
				noSourceView.Update (options, frame, disassemblySupported);
				noSourceDoc.Select ();
			}
		}

		public bool HasDisassembly => disassemblyDoc != null;

		public bool IsDisassemblyActive => disassemblyDoc != null && IdeApp.Workbench.ActiveDocument == disassemblyDoc;

		public async void ShowDisassembly ()
		{
			if (disassemblyDoc == null) {
				disassemblyView = new DisassemblyView ();
				disassemblyDoc = await IdeApp.Workbench.OpenDocument (disassemblyView, true);
				disassemblyDoc.Closed += delegate {
					disassemblyDoc = null;
					disassemblyView = null;
				};
			} else {
				disassemblyDoc.Select ();
			}
			disassemblyView.Update ();
		}

		public void SelectDisassembly () => disassemblyDoc?.Select ();

		public void UpdateDisassembly () => disassemblyView?.Update ();

		public void CloseDisassembly ()
		{
			if (disassemblyDoc == null)
				return;
			disassemblyDoc.Close ().Ignore ();
			disassemblyDoc = null;
			disassemblyView = null;
		}
	}
}
