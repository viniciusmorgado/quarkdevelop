//
// TreeNavigator.cs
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
using System.Collections;
using System.Collections.Generic;
using MonoDevelop.Ide.Gui.Components;

namespace Quark.Modern.Pads.Tree
{
	sealed class TreeNavigator : ITreeBuilder
	{
		readonly SolutionTreeModel model;
		TreeNode current;

		public TreeNavigator (SolutionTreeModel model, TreeNode current)
		{
			this.model = model;
			this.current = current;
		}

		public TreeNode Current => current;

		public object DataItem => current?.DataItem;

		public string NodeName => current == null ? "" : model.GetNodeName (current);

		public ITreeOptions Options => model.Options;

		public TypeNodeBuilder TypeNodeBuilder => current?.Chain is { Length: > 0 } chain ? chain[0] as TypeNodeBuilder : null;

		public bool Filled => current == null || current.Filled;

		public NodePosition CurrentPosition => new NodePosition { _node = current };

		public bool Selected {
			get => current != null && model.SelectedNode == current;
			set {
				if (current == null)
					return;
				if (value)
					model.Select (current);
				else if (model.SelectedNode == current)
					model.Select (null);
			}
		}

		public bool Expanded {
			get => current != null && current.IsExpanded;
			set {
				if (current == null)
					return;
				if (value)
					current.IsExpanded = true;
				else
					current.Collapse ();
			}
		}

		public object GetParentDataItem (Type type, bool includeCurrent)
		{
			for (var node = includeCurrent ? current : current?.Parent; node != null; node = node.Parent) {
				if (type.IsInstanceOfType (node.DataItem))
					return node.DataItem;
			}
			return null;
		}

		public T GetParentDataItem<T> (bool includeCurrent) => (T)GetParentDataItem (typeof (T), includeCurrent);

		public void ExpandToNode ()
		{
			for (var node = current?.Parent; node != null; node = node.Parent)
				node.IsExpanded = true;
		}

		public NodeState SaveState () => NodeState.SaveState (model, this);

		public void RestoreState (NodeState state) => NodeState.RestoreState (model, this, state);

		public bool MoveToPosition (NodePosition position)
		{
			current = position._node as TreeNode;
			return true;
		}

		public bool MoveToParent ()
		{
			if (current?.Parent == null)
				return false;
			current = current.Parent;
			return true;
		}

		public bool MoveToParent (Type type)
		{
			for (var node = current?.Parent; node != null; node = node.Parent) {
				if (type.IsInstanceOfType (node.DataItem)) {
					current = node;
					return true;
				}
			}
			return false;
		}

		public bool MoveToRoot ()
		{
			if (model.Roots.Count == 0)
				return false;
			current = model.Roots[0];
			return true;
		}

		public bool MoveToFirstChild ()
		{
			var children = Children ();
			if (children == null || children.Count == 0)
				return false;
			current = children[0];
			return true;
		}

		public bool MoveToChild (string name, Type dataType)
		{
			var child = FindNamedChild (name, dataType);
			if (child == null)
				return false;
			current = child;
			return true;
		}

		public bool HasChild (string name, Type dataType) => FindNamedChild (name, dataType) != null;

		public bool HasChildren ()
		{
			var children = Children ();
			return children != null && children.Count > 0;
		}

		public bool MoveNext ()
		{
			if (current == null)
				return false;
			var siblings = model.Siblings (current);
			var index = siblings.IndexOf (current);
			if (index < 0 || index + 1 >= siblings.Count)
				return false;
			current = siblings[index + 1];
			return true;
		}

		public bool MoveToObject (object dataObject)
		{
			var node = model.FindFirst (dataObject);
			if (node == null)
				return false;
			current = node;
			return true;
		}

		public bool MoveToNextObject ()
		{
			if (current == null)
				return false;
			var next = model.FindNext (current);
			if (next == null)
				return false;
			current = next;
			return true;
		}

		public bool FindChild (object dataObject) => FindChild (dataObject, false);

		public bool FindChild (object dataObject, bool recursive)
		{
			foreach (var node in model.FindAll (dataObject)) {
				if (IsDescendant (node, recursive)) {
					current = node;
					return true;
				}
			}
			return false;
		}

		bool IsDescendant (TreeNode node, bool recursive)
		{
			if (current == null)
				return recursive || node.Parent == null;
			for (var parent = node.Parent; parent != null; parent = parent.Parent) {
				if (parent == current)
					return true;
				if (!recursive)
					return false;
			}
			return false;
		}

		public void ScrollToNode () => model.RequestScroll (current);

		public ITreeNavigator Clone () => new TreeNavigator (model, current);

		public void UpdateAll ()
		{
			Update ();
			UpdateChildren ();
		}

		public void Update ()
		{
			if (current != null)
				model.UpdateNode (current);
		}

		public void UpdateChildren ()
		{
			if (current == null)
				return;
			if (!current.Filled) {
				if (!model.HasChildNodes (current))
					model.Fill (current);
				return;
			}
			RestoreState (SaveState ());
		}

		public void Remove ()
		{
			if (current == null)
				return;
			var siblings = model.Siblings (current);
			var index = siblings.IndexOf (current);
			model.RemoveNode (current);
			current = siblings.Count == 0 ? current.Parent : siblings[Math.Clamp (index, 0, siblings.Count - 1)];
		}

		public void Remove (bool moveToParent)
		{
			var parent = current?.Parent;
			Remove ();
			if (moveToParent)
				current = parent;
		}

		public void AddChild (object dataObject) => AddChild (dataObject, false);

		public void AddChild (object dataObject, bool moveToChild)
		{
			ArgumentNullException.ThrowIfNull (dataObject);
			if (!Filled)
				return;
			var node = model.CreateNode (current, dataObject);
			if (node != null && moveToChild)
				current = node;
		}

		public void AddChildren (IEnumerable dataObjects)
		{
			if (!Filled)
				return;
			foreach (var dataObject in dataObjects) {
				if (dataObject != null)
					model.CreateNode (current, dataObject);
			}
		}

		System.Collections.ObjectModel.ObservableCollection<TreeNode> Children ()
		{
			if (current == null)
				return model.Roots;
			model.EnsureFilled (current);
			return current.Children;
		}

		TreeNode FindNamedChild (string name, Type dataType)
		{
			var children = Children ();
			if (children == null)
				return null;
			foreach (var child in children) {
				if (child.IsPlaceholder)
					continue;
				if (dataType != null && !dataType.IsInstanceOfType (child.DataItem))
					continue;
				if (model.GetNodeName (child) == name)
					return child;
			}
			return null;
		}
	}
}
