//
// ModernTextEditorView.Extensions.cs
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
using Avalonia.Controls;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	sealed partial class ModernTextEditorView : ICodeEditorHost, ICommandRouter
	{
		IReadOnlyList<CodeEditorExtension> hostExtensions = Array.Empty<CodeEditorExtension> ();

		FilePath ICodeEditorHost.FileName => document.FileName;

		TextArea ICodeEditorHost.TextArea => surface.TextArea;

		TextDocument ICodeEditorHost.Document => surface.Document;

		int ICodeEditorHost.CaretOffset => surface.CaretOffset;

		Controls ICodeEditorHost.Children => root.Children;

		internal IReadOnlyList<CodeEditorExtension> HostExtensions => hostExtensions;

		void InitializeHostExtensions (TextEditorType editorType)
		{
			if (editorType == TextEditorType.Default)
				hostExtensions = CodeEditorExtensions.Create (this);
		}

		void DisposeHostExtensions ()
		{
			foreach (var extension in hostExtensions)
				extension.Dispose ();
			hostExtensions = Array.Empty<CodeEditorExtension> ();
		}

		object ICommandRouter.GetNextCommandTarget () => hostExtensions.Count > 0 ? hostExtensions[0] : null;
	}
}
