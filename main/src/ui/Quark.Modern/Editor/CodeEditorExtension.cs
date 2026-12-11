//
// CodeEditorExtension.cs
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
using Mono.Addins;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;

namespace Quark.Modern.Editor
{
	abstract class CodeEditorExtension : ICommandRouter, IDisposable
	{
		internal CodeEditorExtension Next { get; set; }

		internal ICodeEditorHost Editor { get; private set; }

		internal void Attach (ICodeEditorHost editor)
		{
			Editor = editor;
			Initialize ();
		}

		protected abstract void Initialize ();

		public virtual void Dispose ()
		{
		}

		object ICommandRouter.GetNextCommandTarget () => Next;
	}

	static class CodeEditorExtensions
	{
		public const string ExtensionPath = "/MonoDevelop/Modern/CodeEditor/Extensions";

		public static IReadOnlyList<CodeEditorExtension> Create (ICodeEditorHost editor)
		{
			var created = new List<CodeEditorExtension> ();
			if (!AddinManager.IsInitialized)
				return created;
			foreach (var node in AddinManager.GetExtensionNodes<TypeExtensionNode> (ExtensionPath)) {
				try {
					var extension = (CodeEditorExtension)node.CreateInstance (typeof (CodeEditorExtension));
					extension.Attach (editor);
					created.Add (extension);
				} catch (Exception ex) {
					LoggingService.LogError ("Could not create the code editor extension " + node.Id, ex);
				}
			}
			for (int i = 0; i < created.Count - 1; i++)
				created[i].Next = created[i + 1];
			return created;
		}
	}
}
