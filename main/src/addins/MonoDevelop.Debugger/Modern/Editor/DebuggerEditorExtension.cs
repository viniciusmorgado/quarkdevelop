//
// DebuggerEditorExtension.cs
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
using System.Linq;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using Mono.Debugging.Client;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Modern.Editor;

namespace MonoDevelop.Debugger.Modern
{
	sealed class DebuggerEditorExtension : CodeEditorExtension
	{
		BreakpointMargin margin;
		DebugLineRenderer lines;

		internal BreakpointMargin Margin => margin;

		protected override void Initialize ()
		{
			margin = new BreakpointMargin (Editor);
			margin.LineClicked += (sender, line) => ToggleBreakpointAt (line);
			Editor.TextArea.LeftMargins.Insert (0, margin);
			lines = new DebugLineRenderer (Editor);
			Editor.TextArea.TextView.BackgroundRenderers.Add (lines);
			var breakpoints = DebuggingService.Breakpoints;
			breakpoints.Changed += OnDebuggerStateChanged;
			breakpoints.BreakpointStatusChanged += OnDebuggerStateChanged;
			DebuggingService.PausedEvent += OnDebuggerStateChanged;
			DebuggingService.ResumedEvent += OnDebuggerStateChanged;
			DebuggingService.StoppedEvent += OnDebuggerStateChanged;
			DebuggingService.CurrentFrameChanged += OnDebuggerStateChanged;
			DebuggingService.ExecutionLocationChanged += OnDebuggerStateChanged;
		}

		void OnDebuggerStateChanged (object sender, EventArgs e) => Dispatcher.UIThread.Post (Refresh);

		internal void Refresh ()
		{
			margin.InvalidateVisual ();
			Editor.TextArea.TextView.InvalidateLayer (KnownLayer.Background);
		}

		internal Breakpoint ToggleBreakpointAt (int line)
		{
			var file = Editor.FileName;
			if (file.IsNullOrEmpty || DebuggingService.Breakpoints.IsReadOnly || line < 1 || line > Editor.Document.LineCount)
				return null;
			var breakpoint = DebuggingService.Breakpoints.Toggle (file, line, FirstColumn (line));
			Refresh ();
			return breakpoint;
		}

		int FirstColumn (int line)
		{
			var documentLine = Editor.Document.GetLineByNumber (line);
			var text = Editor.Document.GetText (documentLine.Offset, documentLine.Length);
			var indentation = text.Length - text.TrimStart ().Length;
			return indentation + 1;
		}

		int CaretLine => Editor.TextArea.Caret.Line;

		int CaretColumn => Editor.TextArea.Caret.Column;

		bool CanEditBreakpoints =>
			!Editor.FileName.IsNullOrEmpty && !DebuggingService.Breakpoints.IsReadOnly && DebuggingService.IsFeatureSupported (DebuggerFeatures.Breakpoints);

		[CommandHandler (DebugCommands.ToggleBreakpoint)]
		void ToggleBreakpoint ()
		{
			var line = CaretLine;
			var breakpoint = ToggleBreakpointAt (line);
			var message = breakpoint == null
				? GettextCatalog.GetString ("Removed breakpoint, line {0}, file {1}", line, Editor.FileName.FileName)
				: GettextCatalog.GetString ("Added breakpoint, line {0}, file {1}", line, Editor.FileName.FileName);
			DebuggerPresenter.Current.Announce (message);
		}

		[CommandUpdateHandler (DebugCommands.ToggleBreakpoint)]
		void UpdateToggleBreakpoint (CommandInfo info)
		{
			info.Visible = DebuggingService.IsFeatureSupported (DebuggerFeatures.Breakpoints);
			info.Enabled = CanEditBreakpoints;
		}

		[CommandHandler (DebugCommands.EnableDisableBreakpoint)]
		void EnableDisableBreakpoint ()
		{
			foreach (var breakpoint in DebuggingService.Breakpoints.GetBreakpointsAtFileLine (Editor.FileName, CaretLine))
				breakpoint.Enabled = !breakpoint.Enabled;
			Refresh ();
		}

		[CommandUpdateHandler (DebugCommands.EnableDisableBreakpoint)]
		void UpdateEnableDisableBreakpoint (CommandInfo info)
		{
			info.Visible = DebuggingService.IsFeatureSupported (DebuggerFeatures.Breakpoints);
			var atLine = CanEditBreakpoints ? DebuggingService.Breakpoints.GetBreakpointsAtFileLine (Editor.FileName, CaretLine) : null;
			info.Enabled = atLine?.Count > 0;
			info.Text = atLine?.Count > 0 && !atLine[0].Enabled
				? GettextCatalog.GetString ("Enable Breakpoint")
				: GettextCatalog.GetString ("Disable Breakpoint");
		}

		[CommandHandler (DebugCommands.RemoveBreakpoint)]
		void RemoveBreakpoint ()
		{
			foreach (var breakpoint in DebuggingService.Breakpoints.GetBreakpointsAtFileLine (Editor.FileName, CaretLine).ToList ())
				DebuggingService.Breakpoints.Remove (breakpoint);
			Refresh ();
		}

		[CommandUpdateHandler (DebugCommands.RemoveBreakpoint)]
		void UpdateRemoveBreakpoint (CommandInfo info)
		{
			info.Visible = DebuggingService.IsFeatureSupported (DebuggerFeatures.Breakpoints);
			info.Enabled = CanEditBreakpoints && DebuggingService.Breakpoints.GetBreakpointsAtFileLine (Editor.FileName, CaretLine).Count > 0;
		}

		[CommandHandler (DebugCommands.RunToCursor)]
		void RunToCursor ()
		{
			if (DebuggingService.IsPaused) {
				DebuggingService.RunToCursor (Editor.FileName, CaretLine, CaretColumn);
				return;
			}
			if (!IdeApp.Workspace.IsOpen)
				return;
			DebuggingService.Breakpoints.Add (new RunToCursorBreakpoint (Editor.FileName, CaretLine, CaretColumn));
			var target = DebugHandler.GetRunTarget ();
			if (target != null)
				IdeApp.ProjectOperations.Debug (target);
		}

		[CommandUpdateHandler (DebugCommands.RunToCursor)]
		void UpdateRunToCursor (CommandInfo info)
		{
			info.Visible = true;
			if (!IdeApp.Workspace.IsOpen || !DebuggingService.IsDebuggingSupported || !CanEditBreakpoints) {
				info.Enabled = false;
				return;
			}
			if (DebuggingService.IsDebugging) {
				info.Enabled = DebuggingService.IsPaused;
				return;
			}
			var target = DebugHandler.GetRunTarget ();
			info.Enabled = target != null && IdeApp.ProjectOperations.CanDebug (target);
		}

		[CommandHandler (DebugCommands.SetNextStatement)]
		void SetNextStatement ()
		{
			try {
				DebuggingService.SetNextStatement (Editor.FileName, CaretLine, CaretColumn);
			} catch (Exception e) when (e is NotSupportedException || e.InnerException is NotSupportedException) {
				MessageService.ShowError (GettextCatalog.GetString ("Unable to set the next statement to this location."));
			}
		}

		[CommandUpdateHandler (DebugCommands.SetNextStatement)]
		void UpdateSetNextStatement (CommandInfo info)
		{
			info.Visible = DebuggingService.IsPaused;
			info.Enabled = DebuggingService.IsPaused && !Editor.FileName.IsNullOrEmpty && DebuggingService.DebuggerSession.CanSetNextStatement;
		}

		[CommandHandler (DebugCommands.AddWatch)]
		void AddWatch ()
		{
			var expression = ExpressionAtCaret ();
			if (!string.IsNullOrWhiteSpace (expression))
				DebuggingService.AddWatch (expression);
		}

		[CommandUpdateHandler (DebugCommands.AddWatch)]
		void UpdateAddWatch (CommandInfo info)
		{
			info.Visible = DebuggingService.IsDebugging;
			info.Enabled = DebuggingService.IsDebugging && !string.IsNullOrWhiteSpace (ExpressionAtCaret ());
		}

		internal string ExpressionAtCaret ()
		{
			var selection = Editor.TextArea.Selection;
			if (!selection.IsEmpty) {
				var selected = selection.GetText ();
				return selected.Contains ('\n') ? null : selected.Trim ();
			}
			return ExpressionText.At (Editor.Document.Text, Editor.CaretOffset);
		}

		public override void Dispose ()
		{
			var breakpoints = DebuggingService.Breakpoints;
			breakpoints.Changed -= OnDebuggerStateChanged;
			breakpoints.BreakpointStatusChanged -= OnDebuggerStateChanged;
			DebuggingService.PausedEvent -= OnDebuggerStateChanged;
			DebuggingService.ResumedEvent -= OnDebuggerStateChanged;
			DebuggingService.StoppedEvent -= OnDebuggerStateChanged;
			DebuggingService.CurrentFrameChanged -= OnDebuggerStateChanged;
			DebuggingService.ExecutionLocationChanged -= OnDebuggerStateChanged;
			Editor.TextArea.TextView.BackgroundRenderers.Remove (lines);
			Editor.TextArea.LeftMargins.Remove (margin);
			base.Dispose ();
		}
	}
}
