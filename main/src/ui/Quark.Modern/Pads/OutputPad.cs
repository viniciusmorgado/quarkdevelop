//
// OutputPad.cs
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
using System.IO;
using System.Text;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using MonoDevelop.Core;
using MonoDevelop.Core.Execution;
using MonoDevelop.Core.ProgressMonitoring;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Pads
{
	sealed class OutputPad : PadContent
	{
		readonly TextEditor editor;
		readonly DockPanel root = new DockPanel ();
		readonly StringBuilder pending = new StringBuilder ();
		readonly object pendingLock = new object ();
		bool flushScheduled;

		public OutputPad (string typeTag, string title, int instanceNum)
		{
			TypeTag = typeTag;
			Title = title;
			InstanceNum = instanceNum;
			editor = new TextEditor {
				IsReadOnly = true,
				ShowLineNumbers = false,
				WordWrap = false,
				Padding = new Thickness (8, 4),
				HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
				VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
			};
			editor.Classes.Add ("codeSmall");
			editor.Bind (TextEditor.FontFamilyProperty, editor.GetResourceObservable ("Font.Code"));
			editor.Bind (TextEditor.ForegroundProperty, editor.GetResourceObservable ("Brush.Text.Primary"));
			editor.Background = Brushes.Transparent;
			editor.FontSize = 12;
			editor.Options.AllowScrollBelowDocument = false;
			var clear = new Button { Classes = { "tool", "dock" }, Content = Icons.Create ("clean", 16), Focusable = false };
			ToolTip.SetTip (clear, GettextCatalog.GetString ("Clear"));
			clear.Click += (sender, args) => Clear ();
			var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness (6, 4), Children = { clear } };
			DockPanel.SetDock (toolbar, Dock.Top);
			root.Children.Add (toolbar);
			root.Children.Add (editor);
		}

		public string TypeTag { get; }

		public string Title { get; set; }

		public int InstanceNum { get; }

		public string Text {
			get {
				lock (pendingLock)
					return editor.Document.Text + pending;
			}
		}

		public bool AllowReuse { get; private set; } = true;

		public ProgressMonitor CurrentMonitor { get; private set; }

		public Pad StatusSourcePad { get; set; }

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public OutputMonitor BeginProgress (string title)
		{
			AllowReuse = false;
			Clear ();
			var monitor = new OutputMonitor (this);
			CurrentMonitor = monitor;
			return monitor;
		}

		public void EndProgress (ProgressMonitor monitor)
		{
			if (CurrentMonitor == monitor)
				AllowReuse = true;
		}

		internal bool IsCurrent (ProgressMonitor monitor) => CurrentMonitor == monitor;

		public void Clear ()
		{
			lock (pendingLock)
				pending.Clear ();
			Dispatcher.UIThread.Post (() => editor.Document.Text = "");
		}

		public void Append (string text)
		{
			if (string.IsNullOrEmpty (text))
				return;
			lock (pendingLock) {
				pending.Append (text);
				if (flushScheduled)
					return;
				flushScheduled = true;
			}
			Dispatcher.UIThread.Post (Flush, DispatcherPriority.Background);
		}

		void Flush ()
		{
			string text;
			lock (pendingLock) {
				text = pending.ToString ();
				pending.Clear ();
				flushScheduled = false;
			}
			if (text.Length == 0)
				return;
			var atEnd = editor.VerticalOffset + editor.ViewportHeight >= editor.ExtentHeight - 4;
			editor.Document.Insert (editor.Document.TextLength, text);
			if (atEnd)
				editor.ScrollToEnd ();
		}
	}

	sealed class OutputMonitor : OutputProgressMonitor
	{
		readonly OutputPad pad;
		readonly OutputConsoleWriter console;

		public OutputMonitor (OutputPad pad) : base (Runtime.MainSynchronizationContext)
		{
			this.pad = pad;
			console = new OutputConsoleWriter (this, CancellationToken);
		}

		public override OperationConsole Console => console;

		internal void Write (string text)
		{
			if (pad.IsCurrent (this))
				pad.Append (text);
		}

		protected override void OnWriteLog (string message) => Write (message);

		protected override void OnWriteErrorLog (string message) => Write (message);

		protected override void OnErrorReported (string message, Exception exception)
		{
			Write ((message ?? exception?.Message) + Environment.NewLine);
			base.OnErrorReported (message, exception);
		}

		protected override void OnWarningReported (string message)
		{
			Write (message + Environment.NewLine);
			base.OnWarningReported (message);
		}

		protected override void OnCompleted ()
		{
			pad.EndProgress (this);
			base.OnCompleted ();
		}

		protected override void OnDispose (bool disposing)
		{
			console.Dispose ();
			base.OnDispose (disposing);
		}
	}

	sealed class OutputConsoleWriter : OperationConsole
	{
		readonly LogTextWriter output = new LogTextWriter ();
		readonly LogTextWriter error = new LogTextWriter ();
		readonly LogTextWriter log = new LogTextWriter ();
		OutputMonitor monitor;

		public OutputConsoleWriter (OutputMonitor monitor, CancellationToken token)
		{
			this.monitor = monitor;
			CancellationSource = CancellationTokenSource.CreateLinkedTokenSource (token);
			output.TextWritten += monitor.Write;
			error.TextWritten += monitor.Write;
			log.TextWritten += monitor.Write;
		}

		public override void Dispose ()
		{
			var owner = monitor;
			monitor = null;
			owner?.Dispose ();
			base.Dispose ();
		}

		public override TextReader In => TextReader.Null;

		public override TextWriter Out => output;

		public override TextWriter Error => error;

		public override TextWriter Log => log;
	}
}
