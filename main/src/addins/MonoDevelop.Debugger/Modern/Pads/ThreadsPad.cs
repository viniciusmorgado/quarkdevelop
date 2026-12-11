//
// ThreadsPad.cs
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
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using Quark.Modern.Shell;

namespace MonoDevelop.Debugger.Modern
{
	sealed record ThreadRow (ThreadInfo Thread, long Id, string Name, string Location, bool IsActive);

	sealed class ThreadsPad : TablePad<ThreadRow>
	{
		public ThreadsPad () : base (GettextCatalog.GetString ("Threads"), "24,90,240,*",
			"", GettextCatalog.GetString ("Id"), GettextCatalog.GetString ("Name"), GettextCatalog.GetString ("Location"))
		{
			DebuggingService.PausedEvent += OnChanged;
			DebuggingService.ResumedEvent += OnChanged;
			DebuggingService.StoppedEvent += OnChanged;
			DebuggingService.CallStackChanged += OnChanged;
		}

		void OnChanged (object sender, EventArgs e) => Refresh ();

		protected override IEnumerable<ThreadRow> Load ()
		{
			var rows = new List<ThreadRow> ();
			if (!DebuggingService.IsPaused)
				return rows;
			try {
				foreach (var session in DebuggingService.GetSessions ()) {
					var active = session.ActiveThread;
					foreach (var process in session.GetProcesses ()) {
						var threads = process.GetThreads ();
						Array.Sort (threads, (a, b) => a.Id.CompareTo (b.Id));
						session.FetchFrames (threads);
						foreach (var thread in threads)
							rows.Add (RowOf (thread, active));
					}
				}
			} catch (Exception e) {
				LoggingService.LogError ("Could not read the threads", e);
			}
			return rows;
		}

		internal static ThreadRow RowOf (ThreadInfo thread, ThreadInfo active)
		{
			var name = thread.Name == null && thread.Id == 1 ? GettextCatalog.GetString ("Main Thread") : thread.Name ?? "";
			return new ThreadRow (thread, thread.Id, name, thread.Location ?? "", thread == active);
		}

		protected override Control CreateRow (ThreadRow row)
		{
			var grid = TableParts.Row (Columns);
			if (row.IsActive) {
				var arrow = Icons.Create ("chevron-right", 12, "State.Warning");
				arrow.HorizontalAlignment = HorizontalAlignment.Center;
				arrow.VerticalAlignment = VerticalAlignment.Center;
				grid.Children.Add (arrow);
			}
			var weight = row.IsActive ? FontWeight.SemiBold : FontWeight.Normal;
			TableParts.Cell (grid, 1, row.Id.ToString (System.Globalization.CultureInfo.InvariantCulture), "codeSmall").FontWeight = weight;
			TableParts.Cell (grid, 2, row.Name).FontWeight = weight;
			TableParts.Cell (grid, 3, row.Location, "codeSmall", "Brush.Text.Secondary");
			return grid;
		}

		protected override void Activate (ThreadRow row)
		{
			if (!row.IsActive && DebuggingService.IsPaused)
				DebuggingService.ActiveThread = row.Thread;
		}

		public override void Dispose ()
		{
			DebuggingService.PausedEvent -= OnChanged;
			DebuggingService.ResumedEvent -= OnChanged;
			DebuggingService.StoppedEvent -= OnChanged;
			DebuggingService.CallStackChanged -= OnChanged;
			base.Dispose ();
		}
	}
}
