//
// TreeNode.cs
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

using System.Collections.ObjectModel;
using System.ComponentModel;
using MonoDevelop.Ide.Gui.Components;
using MonoDevelop.Projects;

namespace Quark.Modern.Pads.Tree
{
	sealed class TreeNode : INotifyPropertyChanged
	{
		readonly SolutionTreeModel model;
		bool expanded;
		bool selected;
		bool visible = true;

		public TreeNode (SolutionTreeModel model, TreeNode parent, object dataItem, NodeBuilder[] chain)
		{
			this.model = model;
			Parent = parent;
			DataItem = dataItem;
			Chain = chain;
		}

		TreeNode (SolutionTreeModel model, TreeNode parent)
		{
			this.model = model;
			Parent = parent;
			IsPlaceholder = true;
			Filled = true;
		}

		public static TreeNode Placeholder (SolutionTreeModel model, TreeNode parent) => new TreeNode (model, parent);

		public event PropertyChangedEventHandler PropertyChanged;

		public object DataItem { get; }

		public NodeBuilder[] Chain { get; }

		public TreeNode Parent { get; }

		public ObservableCollection<TreeNode> Children { get; } = new ObservableCollection<TreeNode> ();

		public bool IsPlaceholder { get; }

		public bool Filled { get; set; }

		public bool IsRemoved { get; set; }

		public NodeInfo Info { get; private set; } = new NodeInfo ();

		public string Label { get; private set; } = "";

		public string SecondaryLabel { get; private set; } = "";

		public bool Disabled { get; private set; }

		public string Name => model.GetNodeName (this);

		public bool IsFile => DataItem is ProjectFile;

		public bool IsExpanded {
			get => expanded;
			set {
				if (expanded == value)
					return;
				expanded = value;
				if (value)
					model.OnExpanding (this);
				Raise (nameof (IsExpanded));
			}
		}

		public bool IsSelected {
			get => selected;
			set {
				if (selected == value)
					return;
				selected = value;
				Raise (nameof (IsSelected));
			}
		}

		public bool IsVisible {
			get => visible;
			set {
				if (visible == value)
					return;
				visible = value;
				Raise (nameof (IsVisible));
			}
		}

		public void Collapse ()
		{
			if (!expanded)
				return;
			expanded = false;
			Raise (nameof (IsExpanded));
		}

		public void SetInfo (NodeInfo info)
		{
			Info = info;
			Label = NodeText.ToPlain (info.Label);
			SecondaryLabel = NodeText.ToPlain (info.SecondaryLabel);
			Disabled = info.DisabledStyle;
			Raise (nameof (Info));
			Raise (nameof (Label));
			Raise (nameof (SecondaryLabel));
			Raise (nameof (Disabled));
		}

		void Raise (string property) => PropertyChanged?.Invoke (this, new PropertyChangedEventArgs (property));
	}
}
