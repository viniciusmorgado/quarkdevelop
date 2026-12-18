//
// TablePad.cs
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

using System.Collections.Generic;
using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Threading;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Hosting;

namespace MonoDevelop.Debugger.Modern
{
	abstract class TablePad<T> : PadContent where T : class
	{
		readonly string title;
		readonly ObservableCollection<T> rows = new ObservableCollection<T> ();
		bool refreshScheduled;

		protected TablePad (string title, string columns, params string[] headers)
		{
			this.title = title;
			Columns = columns;
			Root = new DockPanel ();
			var header = TableParts.Header (columns, headers);
			DockPanel.SetDock (header, Dock.Top);
			List.Classes.Add ("table");
			List.ItemsSource = rows;
			List.ItemTemplate = new FuncDataTemplate<T> ((row, scope) => row == null ? new Panel () : CreateRow (row), true);
			List.SelectionMode = SelectionMode.Single;
			List.DoubleTapped += (sender, args) => ActivateSelected ();
			List.KeyDown += (sender, args) => {
				if (args.Key == Key.Enter) {
					ActivateSelected ();
					args.Handled = true;
				} else if (OnKey (args.Key, List.SelectedItem as T)) {
					args.Handled = true;
				}
			};
			ScrollViewer.SetHorizontalScrollBarVisibility (List, ScrollBarVisibility.Disabled);
			Root.Children.Add (header);
			Root.Children.Add (List);
		}

		protected string Columns { get; }

		protected DockPanel Root { get; }

		protected ListBox List { get; } = new ListBox ();

		public IReadOnlyList<T> Rows => rows;

		public override MonoDevelop.Components.Control Control => Root.ToControl ();

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			window.Title = title;
			RefreshNow ();
		}

		protected void Refresh ()
		{
			if (refreshScheduled)
				return;
			refreshScheduled = true;
			Dispatcher.UIThread.Post (RefreshNow, DispatcherPriority.Background);
		}

		public void RefreshNow ()
		{
			refreshScheduled = false;
			var selected = List.SelectedItem as T;
			rows.Clear ();
			foreach (var row in Load ())
				rows.Add (row);
			if (selected != null && rows.Contains (selected))
				List.SelectedItem = selected;
		}

		protected abstract IEnumerable<T> Load ();

		protected abstract Control CreateRow (T row);

		protected abstract void Activate (T row);

		protected virtual bool OnKey (Key key, T row) => false;

		void ActivateSelected ()
		{
			if (List.SelectedItem is T row)
				Activate (row);
		}
	}
}
