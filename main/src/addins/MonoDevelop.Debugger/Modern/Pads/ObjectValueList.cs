//
// ObjectValueList.cs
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
using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Core;
using Quark.Modern.Shell;

namespace MonoDevelop.Debugger.Modern
{
	enum ValueRowKind
	{
		Value,
		ShowMore,
		AddExpression,
	}

	sealed record ValueRow (ObjectValueNode Node, int Depth, ValueRowKind Kind);

	sealed class ObjectValueList : DockPanel, IObjectValueTreeView
	{
		const string Columns = "2*,3*,2*";
		const double Indent = 16;

		readonly ObjectValueTreeViewController controller;
		readonly ListBox list = new ListBox ();
		readonly ObservableCollection<ValueRow> rows = new ObservableCollection<ValueRow> ();
		ObjectValueNode editingValue;
		ObjectValueNode editingExpression;

		public ObjectValueList (ObjectValueTreeViewController controller)
		{
			this.controller = controller;
			var header = TableParts.Header (Columns, GettextCatalog.GetString ("Name"), GettextCatalog.GetString ("Value"), GettextCatalog.GetString ("Type"));
			SetDock (header, Dock.Top);
			list.Classes.Add ("table");
			list.ItemsSource = rows;
			list.ItemTemplate = new FuncDataTemplate<ValueRow> ((row, scope) => CreateRow (row), true);
			list.SelectionMode = SelectionMode.Single;
			list.DoubleTapped += (sender, args) => OnActivated ();
			list.KeyDown += OnListKeyDown;
			ScrollViewer.SetHorizontalScrollBarVisibility (list, ScrollBarVisibility.Disabled);
			Children.Add (header);
			Children.Add (list);
			controller.Attach (this);
			Rebuild ();
		}

		public IReadOnlyList<ValueRow> Rows => rows;

		public bool AllowEditing { get; set; }

		public bool AllowExpanding { get; set; } = true;

		public PinnedWatch PinnedWatch { get; set; }

		public int PinnedWatchOffset => 0;

		public event EventHandler<ObjectValueNodeEventArgs> NodeExpand;
		public event EventHandler<ObjectValueNodeEventArgs> NodeCollapse;
		public event EventHandler<ObjectValueNodeEventArgs> NodeLoadMoreChildren;
		public event EventHandler<ObjectValueNodeEventArgs> NodeRefresh;
		public event EventHandler<ObjectValueNodeEventArgs> NodeGetCanEdit;
		public event EventHandler<ObjectValueEditEventArgs> NodeEditValue;
		public event EventHandler<ObjectValueNodeEventArgs> NodeRemoved;
		public event EventHandler<ObjectValueNodeEventArgs> NodePinned { add { } remove { } }
		public event EventHandler<EventArgs> NodeUnpinned { add { } remove { } }
		public event EventHandler<ObjectValueNodeEventArgs> NodeShowVisualiser { add { } remove { } }
		public event EventHandler<ObjectValueExpressionEventArgs> ExpressionAdded;
		public event EventHandler<ObjectValueExpressionEventArgs> ExpressionEdited;
		public event EventHandler StartEditing;
		public event EventHandler EndEditing;

		public void Cleared () => Rebuild ();

		public void Appended (ObjectValueNode node) => Rebuild ();

		public void Appended (IList<ObjectValueNode> nodes) => Rebuild ();

		public void LoadNodeChildren (ObjectValueNode node, int startIndex, int count) => Rebuild ();

		public void LoadEvaluatedNode (ObjectValueNode node, ObjectValueNode[] replacementNodes) => Rebuild ();

		public void OnNodeExpanded (ObjectValueNode node) => Rebuild ();

		public void Toggle (ObjectValueNode node)
		{
			if (!AllowExpanding || !node.HasChildren)
				return;
			if (node.IsExpanded) {
				NodeCollapse?.Invoke (this, new ObjectValueNodeEventArgs (node));
				Rebuild ();
			} else {
				NodeExpand?.Invoke (this, new ObjectValueNodeEventArgs (node));
			}
		}

		public void LoadMore (ObjectValueNode enumerable) => NodeLoadMoreChildren?.Invoke (this, new ObjectValueNodeEventArgs (enumerable));

		public void AddExpression (string expression)
		{
			if (!string.IsNullOrWhiteSpace (expression))
				ExpressionAdded?.Invoke (this, new ObjectValueExpressionEventArgs (null, expression.Trim ()));
		}

		public bool BeginEditValue (ObjectValueNode node)
		{
			if (!AllowEditing)
				return false;
			var args = new ObjectValueNodeEventArgs (node);
			NodeGetCanEdit?.Invoke (this, args);
			if (args.Response is not true)
				return false;
			editingValue = node;
			editingExpression = null;
			StartEditing?.Invoke (this, EventArgs.Empty);
			Rebuild ();
			return true;
		}

		public bool CommitValue (ObjectValueNode node, string value)
		{
			var args = new ObjectValueEditEventArgs (node, value);
			NodeEditValue?.Invoke (this, args);
			StopEditing ();
			return args.Response is true;
		}

		public void BeginEditExpression (ObjectValueNode node)
		{
			if (!controller.AllowWatchExpressions || node.Parent != controller.Root)
				return;
			editingExpression = node;
			editingValue = null;
			StartEditing?.Invoke (this, EventArgs.Empty);
			Rebuild ();
		}

		public void CommitExpression (ObjectValueNode node, string expression)
		{
			StopEditing ();
			if (string.IsNullOrWhiteSpace (expression))
				Remove (node);
			else
				ExpressionEdited?.Invoke (this, new ObjectValueExpressionEventArgs (node, expression.Trim ()));
		}

		public void Remove (ObjectValueNode node)
		{
			if (controller.AllowWatchExpressions && node.Parent == controller.Root)
				NodeRemoved?.Invoke (this, new ObjectValueNodeEventArgs (node));
			Rebuild ();
		}

		void StopEditing ()
		{
			if (editingValue == null && editingExpression == null)
				return;
			editingValue = null;
			editingExpression = null;
			EndEditing?.Invoke (this, EventArgs.Empty);
			Rebuild ();
		}

		void Rebuild ()
		{
			var selected = (list.SelectedItem as ValueRow)?.Node;
			rows.Clear ();
			foreach (var node in controller.Root.Children)
				AddRows (node, 0);
			if (controller.AllowWatchExpressions)
				rows.Add (new ValueRow (null, 0, ValueRowKind.AddExpression));
			if (selected == null)
				return;
			foreach (var row in rows) {
				if (row.Node == selected && row.Kind == ValueRowKind.Value) {
					list.SelectedItem = row;
					break;
				}
			}
		}

		void AddRows (ObjectValueNode node, int depth)
		{
			rows.Add (new ValueRow (node, depth, ValueRowKind.Value));
			if (!node.IsExpanded)
				return;
			foreach (var child in node.Children)
				AddRows (child, depth + 1);
			if (node.IsEnumerable && !node.ChildrenLoaded && node.Children.Count > 0)
				rows.Add (new ValueRow (node, depth + 1, ValueRowKind.ShowMore));
		}

		void OnActivated ()
		{
			if (list.SelectedItem is not ValueRow row)
				return;
			switch (row.Kind) {
			case ValueRowKind.ShowMore:
				LoadMore (row.Node);
				break;
			case ValueRowKind.Value when row.Node.IsImplicitNotSupported || row.Node.CanRefresh && row.Node.IsUnknown:
				NodeRefresh?.Invoke (this, new ObjectValueNodeEventArgs (row.Node));
				Rebuild ();
				break;
			case ValueRowKind.Value when !BeginEditValue (row.Node):
				Toggle (row.Node);
				break;
			}
		}

		void OnListKeyDown (object sender, KeyEventArgs e)
		{
			if (list.SelectedItem is not ValueRow { Kind: ValueRowKind.Value } row)
				return;
			switch (e.Key) {
			case Key.Right when !row.Node.IsExpanded:
			case Key.Left when row.Node.IsExpanded:
				Toggle (row.Node);
				break;
			case Key.Enter:
				Toggle (row.Node);
				break;
			case Key.F2:
				if (!BeginEditValue (row.Node))
					BeginEditExpression (row.Node);
				break;
			case Key.Delete:
				Remove (row.Node);
				break;
			default:
				return;
			}
			e.Handled = true;
		}

		Control CreateRow (ValueRow row)
		{
			if (row == null)
				return new Panel ();
			return row.Kind switch {
				ValueRowKind.ShowMore => CreateShowMoreRow (row),
				ValueRowKind.AddExpression => CreateAddExpressionRow (),
				_ => CreateValueRow (row),
			};
		}

		Grid CreateValueRow (ValueRow row)
		{
			var node = row.Node;
			var grid = TableParts.Row (Columns);
			var nameCell = new DockPanel { Margin = new Thickness (6 + row.Depth * Indent, 0, 6, 0) };
			var chevron = new Button {
				Classes = { "tool" },
				Width = 16,
				Height = 16,
				Padding = new Thickness (0),
				Focusable = false,
				VerticalAlignment = VerticalAlignment.Center,
				IsVisible = AllowExpanding && node.HasChildren,
				Content = Icons.Create (node.IsExpanded ? "chevron-down" : "chevron-right", 12, "Text.Secondary"),
			};
			chevron.Click += (sender, args) => Toggle (node);
			var spacer = new Panel { Width = 16, IsVisible = !chevron.IsVisible };
			SetDock (chevron, Dock.Left);
			SetDock (spacer, Dock.Left);
			nameCell.Children.Add (chevron);
			nameCell.Children.Add (spacer);
			if (node == editingExpression)
				nameCell.Children.Add (EditBox (node.Expression, text => CommitExpression (node, text)));
			else
				nameCell.Children.Add (TableParts.Text (node.Name, "codeSmall"));
			grid.Children.Add (nameCell);

			Control valueCell = node == editingValue
				? EditBox (node.Value, text => CommitValue (node, text))
				: TableParts.Text (DisplayValue (node), "codeSmall", ValueBrush (node));
			Grid.SetColumn (valueCell, 1);
			valueCell.Margin = new Thickness (10, 0);
			grid.Children.Add (valueCell);
			TableParts.Cell (grid, 2, node.TypeName ?? "", "secondary");
			ToolTip.SetTip (grid, node.Value);
			return grid;
		}

		Grid CreateShowMoreRow (ValueRow row)
		{
			var grid = TableParts.Row (Columns);
			var link = TableParts.Text (GettextCatalog.GetString ("Show more values…"), null, "Brush.Accent.Base");
			link.Margin = new Thickness (6 + row.Depth * Indent + 16, 0, 6, 0);
			link.Cursor = new Cursor (StandardCursorType.Hand);
			link.PointerPressed += (sender, args) => LoadMore (row.Node);
			grid.Children.Add (link);
			return grid;
		}

		Grid CreateAddExpressionRow ()
		{
			var grid = TableParts.Row (Columns);
			var box = new TextBox {
				BorderThickness = new Thickness (0),
				PlaceholderText = GettextCatalog.GetString ("Add an expression to watch"),
				Margin = new Thickness (22, 0, 6, 0),
				VerticalAlignment = VerticalAlignment.Center,
			};
			box.KeyDown += (sender, args) => {
				if (args.Key != Key.Enter)
					return;
				var text = box.Text;
				box.Text = "";
				AddExpression (text);
				args.Handled = true;
			};
			Grid.SetColumnSpan (box, 2);
			grid.Children.Add (box);
			return grid;
		}

		TextBox EditBox (string text, Action<string> commit)
		{
			var box = new TextBox { Text = text, Classes = { "codeSmall" }, VerticalAlignment = VerticalAlignment.Center };
			var done = false;
			box.KeyDown += (sender, args) => {
				if (args.Key == Key.Enter) {
					done = true;
					commit (box.Text);
					args.Handled = true;
				} else if (args.Key == Key.Escape) {
					done = true;
					StopEditing ();
					args.Handled = true;
				}
			};
			box.LostFocus += (sender, args) => {
				if (!done) {
					done = true;
					StopEditing ();
				}
			};
			box.AttachedToVisualTree += (sender, args) => {
				box.Focus ();
				box.SelectAll ();
			};
			return box;
		}

		static string DisplayValue (ObjectValueNode node)
		{
			if (node.IsEvaluating)
				return GettextCatalog.GetString ("Evaluating…");
			if (node.IsImplicitNotSupported)
				return GettextCatalog.GetString ("Implicit evaluation is disabled. Double-click to evaluate.");
			var value = string.IsNullOrEmpty (node.DisplayValue) ? node.Value : node.DisplayValue;
			return value?.Replace ('\n', ' ') ?? "";
		}

		static string ValueBrush (ObjectValueNode node)
		{
			if (node.IsError || node.IsNotSupported)
				return "Brush.State.Error";
			if (node.IsEvaluating || node.IsUnknown || node.IsImplicitNotSupported)
				return "Brush.Text.Tertiary";
			return null;
		}
	}
}
