//
// NodeIcons.cs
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
using Avalonia.Layout;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui.Pads.ProjectPad;
using MonoDevelop.Projects;
using Quark.Modern.Drawing;
using Quark.Modern.Shell;

namespace Quark.Modern.Pads.Tree
{
	static class NodeIcons
	{
		const double Size = 16;
		const string Neutral = "Text.Secondary";

		public static Control For (TreeNode node)
		{
			switch (node.DataItem) {
			case Solution:
			case Workspace:
				return Icons.Create ("solution", Size, Neutral);
			case Project:
			case SolutionFolder:
			case ProjectFolder:
				return Icons.Create (node.IsExpanded ? "folder-open" : "folder", Size, Neutral);
			case IFileItem file:
				return Icons.ForFile (file.FileName);
			}
			var typeName = node.DataItem?.GetType ().Name ?? "";
			if (typeName.Contains ("Dependencies", StringComparison.Ordinal) || typeName.Contains ("ReferenceCollection", StringComparison.Ordinal) || typeName.EndsWith ("ReferencesNode", StringComparison.Ordinal))
				return Icons.Create ("dependencies", Size, Neutral);
			if (typeName.Contains ("Dependency", StringComparison.Ordinal) || typeName.Contains ("Reference", StringComparison.Ordinal) || typeName.Contains ("Package", StringComparison.Ordinal))
				return Icons.Create ("reference", Size, "Accent.Base");
			return FromXwt (node.IsExpanded ? node.Info.Icon : node.Info.ClosedIcon) ?? Icons.Create ("file-text", Size, Neutral);
		}

		static Image FromXwt (Xwt.Drawing.Image image)
		{
			if (image == null)
				return null;
			try {
				var bitmap = XwtImages.ToAvalonia (image, Size);
				return bitmap == null ? null : new Image { Source = bitmap, Width = Size, Height = Size, VerticalAlignment = VerticalAlignment.Center };
			} catch (Exception ex) {
				LoggingService.LogError ("Tree icon could not be rendered", ex);
				return null;
			}
		}
	}
}
