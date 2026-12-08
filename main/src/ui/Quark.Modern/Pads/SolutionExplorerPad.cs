//
// SolutionExplorerPad.cs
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
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using MonoDevelop.Components;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Components;
using MonoDevelop.Projects;
using Quark.Modern.Hosting;
using Quark.Modern.Pads.Tree;
using Quark.Modern.Shell;

namespace Quark.Modern.Pads
{
	sealed class SolutionExplorerPad : PadContent, ISolutionPadContent, ICommandDelegatorRouter, IMementoCapable
	{
		const int SearchFillLimit = 5000;

		readonly SolutionTreeModel model = new SolutionTreeModel ();
		readonly DockPanel root = new DockPanel ();
		readonly SolutionTreeView tree = new SolutionTreeView ();
		readonly TextBox search = new TextBox ();
		NodeBuilder[] builders = Array.Empty<NodeBuilder> ();
		TreePadOption[] options = Array.Empty<TreePadOption> ();
		string contextMenuPath;
		bool initialized;
		bool syncingSelection;

		public SolutionExplorerPad ()
		{
			Current = this;
			BuildLayout ();
			model.SelectionChanged += OnModelSelectionChanged;
			model.ScrollRequested += (sender, node) => Dispatcher.UIThread.Post (() => tree.ScrollIntoView (node));
			model.LabelEditRequested += (sender, args) => RenameSelected ();
		}

		public static SolutionExplorerPad Current { get; private set; }

		internal SolutionTreeModel Model => model;

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public void Configure (NodeBuilder[] builders, TreePadOption[] options, string contextMenuPath)
		{
			this.builders = builders;
			this.options = options;
			this.contextMenuPath = contextMenuPath;
		}

		public void UpdateBuilders (NodeBuilder[] builders, TreePadOption[] options)
		{
			this.builders = builders;
			this.options = options;
			if (initialized)
				model.UpdateBuilders (builders, options);
		}

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			if (initialized)
				return;
			initialized = true;
			model.Initialize (builders, options);
			IdeApp.Workspace.WorkspaceItemOpened += OnWorkspaceItemOpened;
			IdeApp.Workspace.WorkspaceItemClosed += OnWorkspaceItemClosed;
			foreach (var item in IdeApp.Workspace.Items)
				AddRoot (item);
		}

		public override void Dispose ()
		{
			IdeApp.Workspace.WorkspaceItemOpened -= OnWorkspaceItemOpened;
			IdeApp.Workspace.WorkspaceItemClosed -= OnWorkspaceItemClosed;
			model.Destroy ();
			base.Dispose ();
		}

		void OnWorkspaceItemOpened (object sender, WorkspaceItemEventArgs e)
		{
			if (model.FindFirst (e.Item) == null)
				AddRoot (e.Item);
		}

		void OnWorkspaceItemClosed (object sender, WorkspaceItemEventArgs e) => model.RemoveRoot (e.Item);

		void AddRoot (WorkspaceItem item)
		{
			var builder = model.AddRoot (item);
			if (model.Roots.Count == 1)
				builder.Expanded = true;
		}

		public ICustomXmlSerializer Memento {
			get => model.SaveTreeState ();
			set => model.RestoreTreeState (value as NodeState);
		}

		object ICommandDelegatorRouter.GetNextCommandTarget () => null;

		object ICommandDelegatorRouter.GetDelegatedCommandTarget () => model.GetDelegatedCommandTarget ();

		void BuildLayout ()
		{
			var toolbar = new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = 2,
				Margin = new Thickness (8, 6, 8, 4),
				Children = {
					ToolButton ("file-new", GettextCatalog.GetString ("Add New File"), () => Dispatch (ProjectCommands.AddNewFiles)),
					ToolButton ("folder-new", GettextCatalog.GetString ("New Folder"), () => Dispatch (ProjectCommands.NewFolder)),
					ToolButton ("refresh", GettextCatalog.GetString ("Refresh"), model.RefreshTree),
					ToolButton ("collapse", GettextCatalog.GetString ("Collapse All"), CollapseAll),
					ToolButton ("locate", GettextCatalog.GetString ("Locate Active Document"), LocateActiveDocument),
				},
			};
			DockPanel.SetDock (toolbar, Dock.Top);
			root.Children.Add (toolbar);

			search.Classes.Add ("search");
			search.Classes.Add ("small");
			search.PlaceholderText = GettextCatalog.GetString ("Search Solution Explorer (Ctrl+;)");
			search.Margin = new Thickness (8, 0, 8, 6);
			search.InnerRightContent = Icons.Create ("search", 14, "Text.Tertiary");
			search.TextChanged += (sender, args) => ApplyFilter (search.Text);
			search.KeyDown += (sender, args) => {
				if (args.Key == Key.Escape) {
					search.Text = "";
					args.Handled = true;
				} else if (args.Key == Key.Down) {
					tree.Focus ();
					args.Handled = true;
				}
			};
			DockPanel.SetDock (search, Dock.Top);
			root.Children.Add (search);

			tree.ItemsSource = model.Roots;
			tree.SelectionMode = SelectionMode.Single;
			tree.ItemTemplate = new FuncTreeDataTemplate<TreeNode> ((node, scope) => node.IsPlaceholder ? new Border () : new TreeRow (node), node => node.Children);
			tree.ItemContainerTheme = ItemTheme ();
			tree.SelectionChanged += OnTreeSelectionChanged;
			tree.DoubleTapped += (sender, args) => {
				if (FromSource (args.Source) != null) {
					model.ActivateSelected ();
					args.Handled = true;
				}
			};
			tree.KeyDown += OnTreeKeyDown;
			tree.AddHandler (InputElement.PointerPressedEvent, OnTreePointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			root.Children.Add (tree);
		}

		static ControlTheme ItemTheme ()
		{
			var theme = new ControlTheme (typeof (Avalonia.Controls.TreeViewItem)) {
				BasedOn = Application.Current?.FindResource (typeof (Avalonia.Controls.TreeViewItem)) as ControlTheme,
			};
			theme.Setters.Add (new Setter (Avalonia.Controls.TreeViewItem.IsExpandedProperty, new Binding (nameof (TreeNode.IsExpanded)) { Mode = BindingMode.TwoWay }));
			theme.Setters.Add (new Setter (Visual.IsVisibleProperty, new Binding (nameof (TreeNode.IsVisible))));
			return theme;
		}

		static Button ToolButton (string icon, string tooltip, Action action)
		{
			var button = new Button {
				Content = Icons.Create (icon, 16),
				Classes = { "tool", "dock" },
				Focusable = false,
			};
			ToolTip.SetTip (button, tooltip);
			button.Click += (sender, args) => action ();
			return button;
		}

		void Dispatch (object command)
		{
			if (model.SelectedNode == null && model.Roots.Count > 0)
				model.Select (model.Roots[0]);
			IdeApp.CommandService.DispatchCommand (command, null, this, CommandSource.MainToolbar);
		}

		void OnModelSelectionChanged (object sender, EventArgs e)
		{
			if (syncingSelection)
				return;
			syncingSelection = true;
			try {
				tree.SelectedItem = model.SelectedNode;
			} finally {
				syncingSelection = false;
			}
		}

		void OnTreeSelectionChanged (object sender, SelectionChangedEventArgs e)
		{
			if (syncingSelection)
				return;
			syncingSelection = true;
			try {
				model.Select (tree.SelectedItem as TreeNode);
			} finally {
				syncingSelection = false;
			}
		}

		static TreeNode FromSource (object source)
		{
			for (var visual = source as StyledElement; visual != null; visual = visual.Parent) {
				if (visual is Avalonia.Controls.TreeViewItem item)
					return item.DataContext as TreeNode;
			}
			return null;
		}

		void OnTreePointerPressed (object sender, PointerPressedEventArgs e)
		{
			var point = e.GetCurrentPoint (tree);
			if (!point.Properties.IsRightButtonPressed)
				return;
			var node = FromSource (e.Source);
			if (node == null)
				return;
			model.Select (node);
			e.Handled = true;
			ShowContextMenu (node);
		}

		void ShowContextMenu (TreeNode node)
		{
			var path = (node.Chain.FirstOrDefault () as TypeNodeBuilder)?.ContextMenuAddinPath ?? contextMenuPath;
			if (string.IsNullOrEmpty (path))
				return;
			var entries = IdeApp.CommandService.CreateCommandEntrySet (path);
			CommandMenus.ShowContextMenu (IdeApp.CommandService, tree, default, entries, this);
		}

		void OnTreeKeyDown (object sender, KeyEventArgs e)
		{
			var node = model.SelectedNode;
			if (node == null)
				return;
			switch (e.Key) {
			case Key.Enter:
				model.ActivateSelected ();
				e.Handled = true;
				break;
			case Key.Delete:
				IdeApp.CommandService.DispatchCommand (EditCommands.Delete, null, this, CommandSource.Keybinding);
				e.Handled = true;
				break;
			case Key.F2:
				RenameSelected ();
				e.Handled = true;
				break;
			case Key.Left when node.IsExpanded:
				node.Collapse ();
				e.Handled = true;
				break;
			case Key.Right when !node.IsExpanded && (!node.Filled || node.Children.Count > 0):
				node.IsExpanded = true;
				e.Handled = true;
				break;
			}
		}

		void RenameSelected ()
		{
			var node = model.SelectedNode;
			if (node == null)
				return;
			var navigator = new TreeNavigator (model, node);
			foreach (var builder in node.Chain) {
				var handler = builder.CommandHandler;
				handler.SetCurrentNode (navigator);
				var text = node.Label;
				int start = 0, length = text.Length;
				handler.OnRenameStarting (ref text, ref start, ref length);
				var name = MessageService.GetTextResponse (GettextCatalog.GetString ("New name:"), GettextCatalog.GetString ("Rename"), text);
				if (!string.IsNullOrEmpty (name) && name != text)
					handler.RenameItem (name);
				return;
			}
		}

		void CollapseAll ()
		{
			foreach (var node in model.Roots)
				Collapse (node);
		}

		static void Collapse (TreeNode node)
		{
			foreach (var child in node.Children)
				Collapse (child);
			node.Collapse ();
		}

		void LocateActiveDocument ()
		{
			var file = IdeApp.Workbench.ActiveDocument?.FilePath;
			if (file == null || file.Value.IsNullOrEmpty)
				return;
			foreach (var project in IdeApp.Workspace.GetAllProjects ()) {
				var projectFile = project.Files.GetFile (file.Value);
				if (projectFile == null)
					continue;
				var navigator = model.GetNodeAtObject (projectFile, true);
				if (navigator == null)
					continue;
				navigator.ExpandToNode ();
				navigator.Selected = true;
				navigator.ScrollToNode ();
				return;
			}
		}

		void ApplyFilter (string text)
		{
			text = text?.Trim () ?? "";
			if (text.Length > 0) {
				var budget = SearchFillLimit;
				foreach (var node in model.Roots)
					FillAll (node, ref budget);
			}
			foreach (var node in model.Roots)
				Filter (node, text);
		}

		void FillAll (TreeNode node, ref int budget)
		{
			if (budget <= 0 || node.IsPlaceholder)
				return;
			budget--;
			model.EnsureFilled (node);
			foreach (var child in node.Children.ToList ())
				FillAll (child, ref budget);
		}

		static bool Filter (TreeNode node, string text)
		{
			if (node.IsPlaceholder)
				return false;
			var anyChild = false;
			foreach (var child in node.Children)
				anyChild |= Filter (child, text);
			var matches = text.Length == 0 || node.Label.Contains (text, StringComparison.OrdinalIgnoreCase);
			node.IsVisible = text.Length == 0 || matches || anyChild;
			if (text.Length > 0 && anyChild)
				node.IsExpanded = true;
			return matches || anyChild;
		}

		sealed class TreeRow : Grid
		{
			readonly TreeNode node;
			readonly ContentControl icon = new ContentControl { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
			readonly TextBlock label = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
			readonly TextBlock secondary = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (6, 0, 0, 0), Classes = { "small", "tertiary" } };

			public TreeRow (TreeNode node)
			{
				this.node = node;
				ColumnDefinitions = new ColumnDefinitions ("Auto,Auto,*");
				label.Margin = new Thickness (6, 0, 0, 0);
				Children.Add (icon);
				SetColumn (label, 1);
				Children.Add (label);
				SetColumn (secondary, 2);
				Children.Add (secondary);
				Background = Brushes.Transparent;
				Refresh ();
				AttachedToVisualTree += (sender, args) => node.PropertyChanged += OnNodeChanged;
				DetachedFromVisualTree += (sender, args) => node.PropertyChanged -= OnNodeChanged;
			}

			void OnNodeChanged (object sender, System.ComponentModel.PropertyChangedEventArgs e)
			{
				if (e.PropertyName is nameof (TreeNode.Info) or nameof (TreeNode.IsExpanded))
					Refresh ();
			}

			void Refresh ()
			{
				label.Text = node.Label;
				secondary.Text = node.SecondaryLabel;
				label.Opacity = node.Disabled ? 0.55 : 1;
				icon.Content = NodeIcons.For (node);
				ToolTip.SetTip (this, string.IsNullOrEmpty (node.Info.StatusMessage) ? null : node.Info.StatusMessage);
			}
		}
	}
}
