//
// EditorNavigation.cs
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

#pragma warning disable CS0618

using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Projects;

namespace Quark.Modern.Editor
{
	static class EditorNavigation
	{
		public static async Task OpenAndSelectAsync (FilePath fileName, WorkspaceObject owner, int offset, int length)
		{
			var document = await IdeApp.Workbench.OpenDocument (fileName, owner, OpenDocumentOptions.Default);
			if (document == null)
				return;
			for (var i = 0; i < 100; i++) {
				var editor = document.GetContent<TextEditor> ();
				if (editor != null && editor.Length >= offset + length) {
					await Dispatcher.UIThread.InvokeAsync (() => { }, DispatcherPriority.Loaded);
					Select (editor, offset, length);
					return;
				}
				await Task.Delay (30);
			}
		}

		public static void Select (TextEditor editor, int offset, int length)
		{
			offset = Math.Clamp (offset, 0, editor.Length);
			length = Math.Clamp (length, 0, editor.Length - offset);
			editor.CaretOffset = offset + length;
			editor.SetSelection (offset, offset + length);
			editor.CenterToCaret ();
			editor.GrabFocus ();
		}
	}
}
