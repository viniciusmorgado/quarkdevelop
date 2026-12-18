//
// BreakpointsPad.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Modern.Shell;

namespace MonoDevelop.Debugger.Modern
{
	sealed class BreakpointsPad : TablePad<BreakEvent>
	{
		public BreakpointsPad () : base (GettextCatalog.GetString ("Breakpoints"), "32,*,260,200",
			"", GettextCatalog.GetString ("Location"), GettextCatalog.GetString ("File"), GettextCatalog.GetString ("Condition"))
		{
			var removeAll = new Button {
				Classes = { "tool" },
				Content = Icons.Create ("close", 14),
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness (6, 4),
			};
			ToolTip.SetTip (removeAll, GettextCatalog.GetString ("Remove All Breakpoints"));
			removeAll.Click += (sender, args) => RemoveAll ();
			DockPanel.SetDock (removeAll, Dock.Top);
			Root.Children.Insert (0, removeAll);
			var store = DebuggingService.Breakpoints;
			store.BreakpointAdded += OnChanged;
			store.BreakpointRemoved += OnChanged;
			store.BreakpointModified += OnChanged;
			store.BreakpointStatusChanged += OnChanged;
			store.Changed += OnChanged;
		}

		void OnChanged (object sender, EventArgs e) => Refresh ();

		protected override IEnumerable<BreakEvent> Load () =>
			DebuggingService.Breakpoints.GetBreakevents ().Where (b => b is not RunToCursorBreakpoint).ToList ();

		internal static string LocationOf (BreakEvent breakEvent) => breakEvent switch {
			FunctionBreakpoint function => function.FunctionName,
			Catchpoint catchpoint => GettextCatalog.GetString ("When {0} is thrown", catchpoint.ExceptionName),
			Breakpoint breakpoint => GettextCatalog.GetString ("Line {0}", breakpoint.Line),
			_ => "",
		};

		internal static string FileOf (BreakEvent breakEvent) =>
			breakEvent is Breakpoint { FileName: { Length: > 0 } file } and not FunctionBreakpoint ? new FilePath (file).FileName : "";

		protected override Control CreateRow (BreakEvent row)
		{
			var grid = TableParts.Row (Columns);
			var enabled = new CheckBox {
				IsChecked = row.Enabled,
				IsEnabled = !DebuggingService.Breakpoints.IsReadOnly,
				Margin = new Thickness (8, 0, 0, 0),
				VerticalAlignment = VerticalAlignment.Center,
			};
			enabled.IsCheckedChanged += (sender, args) => row.Enabled = enabled.IsChecked == true;
			grid.Children.Add (enabled);
			TableParts.Cell (grid, 1, LocationOf (row), "codeSmall");
			TableParts.Cell (grid, 2, FileOf (row), "secondary");
			TableParts.Cell (grid, 3, row.ConditionExpression ?? "", "codeSmall", "Brush.Text.Secondary");
			if (row is Breakpoint { FileName: { Length: > 0 } file })
				ToolTip.SetTip (grid, file);
			return grid;
		}

		protected override void Activate (BreakEvent row)
		{
			if (row is Breakpoint { FileName: { Length: > 0 } file } breakpoint and not FunctionBreakpoint)
				IdeApp.Workbench.OpenDocument (file, null, breakpoint.Line, breakpoint.Column).Ignore ();
		}

		protected override bool OnKey (Key key, BreakEvent row)
		{
			if (row == null || DebuggingService.Breakpoints.IsReadOnly)
				return false;
			switch (key) {
			case Key.Delete:
				DebuggingService.Breakpoints.Remove (row);
				return true;
			case Key.Space:
				row.Enabled = !row.Enabled;
				return true;
			}
			return false;
		}

		static void RemoveAll ()
		{
			if (DebuggingService.Breakpoints.IsReadOnly)
				return;
			if (MessageService.Confirm (GettextCatalog.GetString ("Are you sure you want to delete all breakpoints?"), AlertButton.Delete))
				DebuggingService.Breakpoints.Clear ();
		}

		public override void Dispose ()
		{
			var store = DebuggingService.Breakpoints;
			store.BreakpointAdded -= OnChanged;
			store.BreakpointRemoved -= OnChanged;
			store.BreakpointModified -= OnChanged;
			store.BreakpointStatusChanged -= OnChanged;
			store.Changed -= OnChanged;
			base.Dispose ();
		}
	}
}
