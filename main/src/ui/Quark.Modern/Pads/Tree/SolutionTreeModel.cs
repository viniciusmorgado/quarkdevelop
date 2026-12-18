//
// SolutionTreeModel.cs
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
using System.Linq;
using System.Runtime.CompilerServices;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui.Components;
using MonoDevelop.Ide.Gui.Pads;

namespace Quark.Modern.Pads.Tree
{
	sealed class SolutionTreeModel : IExtensibleTreeView, ITreeBuilderContext
	{
		readonly Dictionary<Type, NodeBuilder[]> chains = new Dictionary<Type, NodeBuilder[]> ();
		readonly HashSet<Type> referenceTypes = new HashSet<Type> ();
		readonly Dictionary<object, List<TreeNode>> nodes;
		readonly Dictionary<object, List<TreeNodeCallback>> callbacks;
		readonly Dictionary<string, Xwt.Drawing.Image> icons = new Dictionary<string, Xwt.Drawing.Image> ();
		readonly ConditionalWeakTable<Xwt.Drawing.Image, Dictionary<object, Xwt.Drawing.Image>> composedIcons = new ConditionalWeakTable<Xwt.Drawing.Image, Dictionary<object, Xwt.Drawing.Image>> ();
		NodeBuilder[] builders = Array.Empty<NodeBuilder> ();
		TreePadOption[] padOptions = Array.Empty<TreePadOption> ();

		public SolutionTreeModel ()
		{
			var comparer = new NodeKeyComparer (referenceTypes);
			nodes = new Dictionary<object, List<TreeNode>> (comparer);
			callbacks = new Dictionary<object, List<TreeNodeCallback>> (comparer);
			Options = new TreeOptions (this);
		}

		public ObservableCollection<TreeNode> Roots { get; } = new ObservableCollection<TreeNode> ();

		public TreeOptions Options { get; }

		public TreeNode SelectedNode { get; private set; }

		public bool IsDestroyed { get; private set; }

		public event EventHandler SelectionChanged;

		public event EventHandler<TreeNode> ScrollRequested;

		public event EventHandler LabelEditRequested;

		IExtensibleTreeView ITreeBuilderContext.Tree => this;

		public void Initialize (NodeBuilder[] nodeBuilders, TreePadOption[] options)
		{
			padOptions = options ?? Array.Empty<TreePadOption> ();
			foreach (var option in padOptions)
				Options.SetSilently (option.Id, option.DefaultValue);
			SetBuilders (nodeBuilders);
		}

		public void UpdateBuilders (NodeBuilder[] nodeBuilders, TreePadOption[] options)
		{
			var state = SaveTreeState ();
			var rootItems = Roots.Select (r => r.DataItem).ToList ();
			Clear ();
			chains.Clear ();
			Initialize (nodeBuilders, options);
			foreach (var item in rootItems)
				AddRoot (item);
			RestoreTreeState (state);
		}

		void SetBuilders (NodeBuilder[] nodeBuilders)
		{
			var list = nodeBuilders.Where (b => b is not TreeViewItemBuilder).ToList ();
			list.Add (new TreeViewItemBuilder ());
			referenceTypes.Clear ();
			foreach (var builder in list.OfType<TypeNodeBuilder> ()) {
				if (builder.UseReferenceEquality)
					referenceTypes.Add (builder.NodeDataType);
			}
			var kept = new HashSet<NodeBuilder> (list);
			foreach (var old in builders) {
				if (!kept.Contains (old))
					old.Dispose ();
			}
			builders = list.ToArray ();
			foreach (var builder in builders)
				builder.SetContext (this);
		}

		public void Destroy ()
		{
			if (IsDestroyed)
				return;
			IsDestroyed = true;
			Clear ();
			foreach (var builder in builders)
				builder.Dispose ();
			builders = Array.Empty<NodeBuilder> ();
		}

		public ITreeBuilder AddRoot (object dataObject)
		{
			var navigator = new TreeNavigator (this, null);
			navigator.AddChild (dataObject, true);
			return navigator;
		}

		public void RemoveRoot (object dataObject)
		{
			var node = Roots.FirstOrDefault (r => Same (r.DataItem, dataObject));
			if (node != null)
				RemoveNode (node);
		}

		public void Clear ()
		{
			foreach (var root in Roots.ToList ())
				RemoveNode (root);
			Select (null);
		}

		bool Same (object a, object b) => nodes.Comparer.Equals (a, b);

		public NodeBuilder[] GetBuilderChain (Type type)
		{
			if (chains.TryGetValue (type, out var chain))
				return chain;
			var list = new List<NodeBuilder> ();
			TypeNodeBuilder best = null;
			foreach (var builder in builders) {
				if (builder is TypeNodeBuilder typeBuilder) {
					if (typeBuilder.NodeDataType.IsAssignableFrom (type) && (best == null || best.NodeDataType.IsAssignableFrom (typeBuilder.NodeDataType)))
						best = typeBuilder;
				} else if (builder is NodeBuilderExtension extension) {
					try {
						if (extension.CanBuildNode (type))
							list.Add (extension);
					} catch (Exception ex) {
						LoggingService.LogError ("Tree node builder extension failed", ex);
					}
				}
			}
			if (best != null) {
				list.Insert (0, best);
				chain = list.ToArray ();
			}
			chains[type] = chain;
			return chain;
		}

		public string GetNodeName (TreeNode node)
		{
			if (node.IsPlaceholder || node.Chain is not { Length: > 0 } || node.Chain[0] is not TypeNodeBuilder builder)
				return "";
			try {
				return builder.GetNodeName (new TreeNavigator (this, node), node.DataItem) ?? "";
			} catch (Exception ex) {
				LoggingService.LogError ("Tree node name failed", ex);
				return "";
			}
		}

		public IList<TreeNode> Siblings (TreeNode node) => node.Parent == null ? Roots : node.Parent.Children;

		public TreeNode CreateNode (TreeNode parent, object dataObject)
		{
			var chain = GetBuilderChain (dataObject.GetType ());
			if (chain == null)
				return null;
			var parentNavigator = new TreeNavigator (this, parent);
			if ((GetAttributes (parentNavigator, chain, dataObject) & NodeAttributes.Hidden) != 0)
				return null;
			var node = new TreeNode (this, parent, dataObject, chain);
			Register (node, true);
			UpdateNode (node);
			if (HasChildNodes (node)) {
				node.Filled = false;
				node.Children.Add (TreeNode.Placeholder (this, node));
			} else {
				node.Filled = true;
			}
			InsertSorted (Siblings (node), node);
			NotifyInserted (node);
			return node;
		}

		static NodeAttributes GetAttributes (TreeNavigator navigator, NodeBuilder[] chain, object dataObject)
		{
			var position = navigator.CurrentPosition;
			var attributes = NodeAttributes.None;
			foreach (var builder in chain) {
				try {
					builder.GetNodeAttributes (navigator, dataObject, ref attributes);
				} catch (Exception ex) {
					LoggingService.LogError ("Tree node attributes failed", ex);
				}
				navigator.MoveToPosition (position);
			}
			return attributes;
		}

		public void UpdateNode (TreeNode node)
		{
			var navigator = new TreeNavigator (this, node);
			var position = navigator.CurrentPosition;
			var info = new NodeInfo ();
			foreach (var builder in node.Chain) {
				try {
					builder.BuildNode (navigator, node.DataItem, info);
				} catch (Exception ex) {
					LoggingService.LogError ("Tree node build failed", ex);
				}
				navigator.MoveToPosition (position);
			}
			info.ClosedIcon ??= info.Icon;
			node.SetInfo (info);
		}

		public bool HasChildNodes (TreeNode node)
		{
			var navigator = new TreeNavigator (this, node);
			var position = navigator.CurrentPosition;
			foreach (var builder in node.Chain) {
				try {
					if (builder.HasChildNodes (navigator, node.DataItem))
						return true;
				} catch (Exception ex) {
					LoggingService.LogError ("Tree node child check failed", ex);
				} finally {
					navigator.MoveToPosition (position);
				}
			}
			return false;
		}

		public void EnsureFilled (TreeNode node)
		{
			if (!node.Filled)
				Fill (node);
		}

		public void OnExpanding (TreeNode node) => EnsureFilled (node);

		public void Fill (TreeNode node)
		{
			node.Filled = true;
			foreach (var placeholder in node.Children.Where (c => c.IsPlaceholder).ToList ())
				node.Children.Remove (placeholder);
			var navigator = new TreeNavigator (this, node);
			var position = navigator.CurrentPosition;
			foreach (var builder in node.Chain) {
				try {
					builder.PrepareChildNodes (node.DataItem);
				} catch (Exception ex) {
					LoggingService.LogError ("Tree node preparation failed", ex);
				}
			}
			foreach (var builder in node.Chain) {
				try {
					builder.BuildChildNodes (navigator, node.DataItem);
				} catch (Exception ex) {
					LoggingService.LogError ("Tree child nodes failed", ex);
				}
				navigator.MoveToPosition (position);
			}
		}

		public void RemoveNode (TreeNode node)
		{
			RemoveChildren (node);
			Unregister (node);
			Siblings (node).Remove (node);
			if (SelectedNode == node)
				Select (null);
		}

		void RemoveChildren (TreeNode node)
		{
			foreach (var child in node.Children.ToList ()) {
				RemoveChildren (child);
				if (!child.IsPlaceholder)
					Unregister (child);
				node.Children.Remove (child);
				if (SelectedNode == child)
					Select (null);
			}
		}

		void Register (TreeNode node, bool notify)
		{
			if (nodes.TryGetValue (node.DataItem, out var list)) {
				list.Add (node);
				return;
			}
			nodes[node.DataItem] = new List<TreeNode> { node };
			if (!notify)
				return;
			foreach (var builder in node.Chain) {
				try {
					builder.OnNodeAdded (node.DataItem);
				} catch (Exception ex) {
					LoggingService.LogError ("Tree node added handler failed", ex);
				}
			}
		}

		void Unregister (TreeNode node)
		{
			node.IsRemoved = true;
			if (!nodes.TryGetValue (node.DataItem, out var list))
				return;
			list.Remove (node);
			if (list.Count > 0)
				return;
			nodes.Remove (node.DataItem);
			foreach (var builder in node.Chain) {
				try {
					builder.OnNodeRemoved (node.DataItem);
				} catch (Exception ex) {
					LoggingService.LogError ("Tree node removed handler failed", ex);
				}
			}
		}

		void NotifyInserted (TreeNode node)
		{
			if (!callbacks.Remove (node.DataItem, out var list))
				return;
			var navigator = new TreeNavigator (this, node);
			var position = navigator.CurrentPosition;
			foreach (var callback in list) {
				callback (navigator);
				navigator.MoveToPosition (position);
			}
		}

		void InsertSorted (IList<TreeNode> siblings, TreeNode node)
		{
			var index = siblings.Count;
			for (var i = 0; i < siblings.Count; i++) {
				if (!siblings[i].IsPlaceholder && Compare (node, siblings[i]) < 0) {
					index = i;
					break;
				}
			}
			siblings.Insert (index, node);
		}

		int Compare (TreeNode a, TreeNode b)
		{
			var first = new TreeNavigator (this, a);
			var second = new TreeNavigator (this, b);
			var sortA = SortIndex (a.Chain, first);
			var sortB = SortIndex (b.Chain, second);
			if (sortA != sortB)
				return sortA < sortB ? -1 : 1;
			var result = CompareObjects (a.Chain, first, second);
			if (result != NodeBuilder.DefaultSort)
				return result;
			if (a.Chain != b.Chain) {
				result = CompareObjects (b.Chain, second, first);
				if (result != NodeBuilder.DefaultSort)
					return -result;
			}
			return string.Compare (GetNodeName (a), GetNodeName (b), StringComparison.OrdinalIgnoreCase);
		}

		static int SortIndex (NodeBuilder[] chain, TreeNavigator node)
		{
			var result = 0;
			foreach (var builder in chain) {
				var index = builder.GetSortIndex (node);
				if (index != NodeBuilder.DefaultSort)
					result = index;
			}
			return result;
		}

		static int CompareObjects (NodeBuilder[] chain, TreeNavigator node, TreeNavigator other)
		{
			var result = NodeBuilder.DefaultSort;
			foreach (var builder in chain) {
				var compare = builder.CompareObjects (node, other);
				if (compare != NodeBuilder.DefaultSort)
					result = compare;
			}
			return result;
		}

		public TreeNode FindFirst (object dataObject) => dataObject != null && nodes.TryGetValue (dataObject, out var list) && list.Count > 0 ? list[0] : null;

		public IReadOnlyList<TreeNode> FindAll (object dataObject) => dataObject != null && nodes.TryGetValue (dataObject, out var list) ? list.ToArray () : Array.Empty<TreeNode> ();

		public TreeNode FindNext (TreeNode node)
		{
			if (!nodes.TryGetValue (node.DataItem, out var list))
				return null;
			var index = list.IndexOf (node);
			return index >= 0 && index + 1 < list.Count ? list[index + 1] : null;
		}

		public void Select (TreeNode node)
		{
			if (SelectedNode == node)
				return;
			if (SelectedNode != null)
				SelectedNode.IsSelected = false;
			SelectedNode = node;
			if (node != null) {
				node.IsSelected = true;
				NotifyItemSelected (node);
			}
			SelectionChanged?.Invoke (this, EventArgs.Empty);
		}

		void NotifyItemSelected (TreeNode node)
		{
			foreach (var builder in node.Chain) {
				try {
					var handler = builder.CommandHandler;
					handler.SetCurrentNode (new TreeNavigator (this, node));
					handler.OnItemSelected ();
				} catch (Exception ex) {
					LoggingService.LogError ("Tree selection handler failed", ex);
				}
			}
		}

		public void RequestScroll (TreeNode node)
		{
			if (node != null)
				ScrollRequested?.Invoke (this, node);
		}

		public void ActivateSelected ()
		{
			var node = SelectedNode;
			if (node == null)
				return;
			foreach (var builder in node.Chain) {
				try {
					var handler = builder.CommandHandler;
					handler.SetCurrentNodes (new ITreeNavigator[] { new TreeNavigator (this, node) });
					handler.ActivateMultipleItems ();
				} catch (Exception ex) {
					LoggingService.LogError ("Tree item activation failed", ex);
				}
				if (node.IsRemoved)
					break;
			}
		}

		public object GetDelegatedCommandTarget ()
		{
			var node = SelectedNode;
			if (node == null || node.Chain.Length == 0)
				return null;
			var navigators = new ITreeNavigator[] { new TreeNavigator (this, node) };
			NodeCommandTarget first = null;
			NodeCommandTarget last = null;
			foreach (var builder in node.Chain) {
				var target = new NodeCommandTarget (builder.CommandHandler, navigators);
				if (first == null)
					first = target;
				else
					last.Next = target;
				last = target;
			}
			return first;
		}

		public NodeState SaveTreeState ()
		{
			if (Roots.Count == 0)
				return null;
			var state = NodeState.CreateRoot ();
			state.ChildrenState = Roots.Select (r => new TreeNavigator (this, r).SaveState ()).ToList ();
			var changed = padOptions.Where (o => Options[o.Id] != o.DefaultValue).ToDictionary (o => o.Id, o => Options[o.Id]);
			if (changed.Count > 0)
				state.Options = changed;
			return state;
		}

		public void RestoreTreeState (NodeState state)
		{
			if (state == null || Roots.Count == 0)
				return;
			if (state.IsRoot) {
				foreach (var childState in state.ChildrenState ?? new List<NodeState> ()) {
					var root = Roots.FirstOrDefault (r => GetNodeName (r) == childState.NodeName);
					if (root != null)
						new TreeNavigator (this, root).RestoreState (childState);
				}
			} else {
				new TreeNavigator (this, Roots[0]).RestoreState (state);
			}
			foreach (var option in padOptions)
				Options.SetSilently (option.Id, state.Options != null && state.Options.TryGetValue (option.Id, out var value) ? value : option.DefaultValue);
		}

		public ITreeNavigator GetNodeAtObject (object dataObject) => GetNodeAtObject (dataObject, false);

		public ITreeNavigator GetNodeAtObject (object dataObject, bool createTreeBranch)
		{
			var node = FindFirst (dataObject);
			if (node == null && createTreeBranch) {
				var builder = GetBuilderChain (dataObject.GetType ())?[0] as TypeNodeBuilder;
				var parent = builder?.GetParentObject (dataObject);
				if (parent == null || parent == dataObject || dataObject.Equals (parent))
					return null;
				var parentNavigator = GetNodeAtObject (parent, true);
				if (parentNavigator == null)
					return null;
				parentNavigator.MoveToFirstChild ();
				node = FindFirst (dataObject);
			}
			return node == null ? null : new TreeNavigator (this, node);
		}

		public void AddNodeInsertCallback (object dataObject, TreeNodeCallback callback)
		{
			var node = FindFirst (dataObject);
			if (node != null) {
				callback (new TreeNavigator (this, node));
				return;
			}
			if (!callbacks.TryGetValue (dataObject, out var list))
				callbacks[dataObject] = list = new List<TreeNodeCallback> ();
			list.Add (callback);
		}

		public void StartLabelEdit () => LabelEditRequested?.Invoke (this, EventArgs.Empty);

		public void RefreshTree ()
		{
			foreach (var root in Roots.ToList ())
				new TreeNavigator (this, root).UpdateAll ();
		}

		void IExtensibleTreeView.LockUpdates ()
		{
		}

		void IExtensibleTreeView.UnlockUpdates ()
		{
		}

		void IExtensibleTreeView.ResetState (ITreeNavigator navigator)
		{
			if (navigator is not TreeNavigator { Current: { } node })
				return;
			UpdateNode (node);
			RemoveChildren (node);
			node.Collapse ();
			if (!HasChildNodes (node)) {
				Fill (node);
			} else {
				node.Filled = false;
				node.Children.Add (TreeNode.Placeholder (this, node));
			}
		}

		ITreeBuilder ITreeBuilderContext.GetTreeBuilder () => new TreeNavigator (this, Roots.FirstOrDefault ());

		ITreeBuilder ITreeBuilderContext.GetTreeBuilder (object dataObject)
		{
			var node = FindFirst (dataObject);
			return node == null ? null : new TreeNavigator (this, node);
		}

		ITreeBuilder ITreeBuilderContext.GetTreeBuilder (ITreeNavigator navigator) => new TreeNavigator (this, (navigator as TreeNavigator)?.Current);

		ITreeNavigator ITreeBuilderContext.GetTreeNavigator (object dataObject)
		{
			var node = FindFirst (dataObject);
			return node == null ? null : new TreeNavigator (this, node);
		}

		Xwt.Drawing.Image ITreeBuilderContext.GetIcon (string iconId)
		{
			if (!icons.TryGetValue (iconId, out var icon))
				icons[iconId] = icon = ImageService.GetIcon (iconId, StockIconSize.Menu);
			return icon;
		}

		Xwt.Drawing.Image ITreeBuilderContext.GetComposedIcon (Xwt.Drawing.Image baseIcon, object compositionKey)
			=> baseIcon != null && composedIcons.TryGetValue (baseIcon, out var table) && table.TryGetValue (compositionKey, out var icon) ? icon : null;

		Xwt.Drawing.Image ITreeBuilderContext.CacheComposedIcon (Xwt.Drawing.Image baseIcon, object compositionKey, Xwt.Drawing.Image composedIcon)
		{
			if (baseIcon != null)
				composedIcons.GetOrCreateValue (baseIcon)[compositionKey] = composedIcon;
			return composedIcon;
		}

		sealed class NodeKeyComparer : IEqualityComparer<object>
		{
			readonly HashSet<Type> referenceTypes;

			public NodeKeyComparer (HashSet<Type> referenceTypes) => this.referenceTypes = referenceTypes;

			bool ByReference (object value) => referenceTypes.Count > 0 && referenceTypes.Any (t => t.IsInstanceOfType (value));

			public new bool Equals (object x, object y)
			{
				if (ReferenceEquals (x, y))
					return true;
				if (x == null || y == null || ByReference (x))
					return false;
				return x.Equals (y);
			}

			public int GetHashCode (object obj) => ByReference (obj) ? RuntimeHelpers.GetHashCode (obj) : obj.GetHashCode ();
		}

		sealed class NodeCommandTarget : ICommandDelegatorRouter
		{
			readonly NodeCommandHandler handler;
			readonly ITreeNavigator[] navigators;

			public NodeCommandTarget (NodeCommandHandler handler, ITreeNavigator[] navigators)
			{
				this.handler = handler;
				this.navigators = navigators;
			}

			public NodeCommandTarget Next { get; set; }

			public object GetNextCommandTarget ()
			{
				handler.SetCurrentNodes (null);
				return Next;
			}

			public object GetDelegatedCommandTarget ()
			{
				handler.SetCurrentNodes (navigators);
				return handler;
			}
		}
	}

	sealed class TreeOptions : ITreeOptions
	{
		readonly Dictionary<string, bool> values = new Dictionary<string, bool> ();
		readonly SolutionTreeModel model;

		public TreeOptions (SolutionTreeModel model) => this.model = model;

		public bool this[string name] {
			get => values.TryGetValue (name, out var value) && value;
			set {
				values[name] = value;
				model.RefreshTree ();
			}
		}

		public void SetSilently (string name, bool value) => values[name] = value;
	}
}
