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
using Avalonia.Controls;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Components;
using Quark.Modern.Hosting;

namespace Quark.Modern.Pads
{
	sealed class SolutionExplorerPad : PadContent, ISolutionPadContent
	{
		readonly Border root = new Border ();
		NodeBuilder[] builders = Array.Empty<NodeBuilder> ();
		TreePadOption[] options = Array.Empty<TreePadOption> ();
		string contextMenuPath;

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
		}
	}
}
