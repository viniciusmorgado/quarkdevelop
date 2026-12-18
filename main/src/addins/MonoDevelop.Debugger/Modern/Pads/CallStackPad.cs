//
// CallStackPad.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Modern.Shell;

namespace MonoDevelop.Debugger.Modern
{
	sealed record CallStackRow (int Index, string Method, string File, int Line, bool IsExternal, bool IsCurrent);

	sealed class CallStackPad : TablePad<CallStackRow>
	{
		public CallStackPad () : base (GettextCatalog.GetString ("Call Stack"), "24,*,260",
			"", GettextCatalog.GetString ("Name"), GettextCatalog.GetString ("File"))
		{
			DebuggingService.CallStackChanged += OnChanged;
			DebuggingService.CurrentFrameChanged += OnChanged;
			DebuggingService.ResumedEvent += OnChanged;
			DebuggingService.StoppedEvent += OnChanged;
		}

		void OnChanged (object sender, EventArgs e) => Refresh ();

		protected override IEnumerable<CallStackRow> Load ()
		{
			if (!DebuggingService.IsPaused)
				return Array.Empty<CallStackRow> ();
			Backtrace backtrace;
			try {
				backtrace = DebuggingService.CurrentCallStack;
			} catch (Exception e) {
				LoggingService.LogError ("Could not read the call stack", e);
				return Array.Empty<CallStackRow> ();
			}
			return BuildRows (backtrace, DebuggingService.CurrentFrameIndex);
		}

		internal static List<CallStackRow> BuildRows (Backtrace backtrace, int currentIndex)
		{
			var rows = new List<CallStackRow> ();
			if (backtrace == null)
				return rows;
			var externalStart = -1;
			for (var i = 0; i < backtrace.FrameCount; i++) {
				var frame = backtrace.GetFrame (i);
				if (frame.IsDebuggerHidden)
					continue;
				if (frame.IsExternalCode && !ShowsExternalCode (frame.DebuggerSession?.Options)) {
					if (externalStart < 0) {
						externalStart = rows.Count;
						rows.Add (new CallStackRow (i, GettextCatalog.GetString ("[External Code]"), "", -1, true, i == currentIndex));
					} else if (i == currentIndex) {
						rows[externalStart] = rows[externalStart] with { IsCurrent = true };
					}
					continue;
				}
				externalStart = -1;
				var location = frame.SourceLocation;
				rows.Add (new CallStackRow (i, frame.FullStackframeText, location.FileName ?? "", location.Line, frame.IsExternalCode, i == currentIndex));
			}
			return rows;
		}

		static bool ShowsExternalCode (DebuggerSessionOptions options) =>
			options != null && (options.EvaluationOptions?.StackFrameFormat?.ExternalCode ?? options.ProjectAssembliesOnly);

		protected override Control CreateRow (CallStackRow row)
		{
			var grid = TableParts.Row (Columns);
			if (row.IsCurrent) {
				var arrow = Icons.Create ("chevron-right", 12, "State.Warning");
				arrow.HorizontalAlignment = HorizontalAlignment.Center;
				arrow.VerticalAlignment = VerticalAlignment.Center;
				grid.Children.Add (arrow);
			}
			var name = TableParts.Cell (grid, 1, row.Method, "codeSmall", row.IsExternal ? "Brush.Text.Tertiary" : null);
			if (row.IsCurrent)
				name.FontWeight = Avalonia.Media.FontWeight.SemiBold;
			var file = string.IsNullOrEmpty (row.File) ? "" : new FilePath (row.File).FileName + (row.Line > 0 ? ":" + row.Line : "");
			TableParts.Cell (grid, 2, file, "secondary");
			ToolTip.SetTip (grid, string.IsNullOrEmpty (row.File) ? row.Method : row.File);
			return grid;
		}

		protected override void Activate (CallStackRow row)
		{
			if (row.IsExternal && string.IsNullOrEmpty (row.File))
				return;
			DebuggingService.CurrentFrameIndex = row.Index;
		}

		public override void Dispose ()
		{
			DebuggingService.CallStackChanged -= OnChanged;
			DebuggingService.CurrentFrameChanged -= OnChanged;
			DebuggingService.ResumedEvent -= OnChanged;
			DebuggingService.StoppedEvent -= OnChanged;
			base.Dispose ();
		}
	}
}
