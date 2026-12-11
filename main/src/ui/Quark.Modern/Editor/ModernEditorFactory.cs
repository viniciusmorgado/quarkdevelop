//
// ModernEditorFactory.cs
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

#pragma warning disable CS0612, CS0618

using System;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Gui.Documents;

namespace Quark.Modern.Editor
{
	sealed class ModernEditorFactory : ITextEditorFactory
	{
		public ITextDocument CreateNewDocument () => new BufferTextDocument ();

		public ITextDocument CreateNewDocument (string fileName, string mimeType) => BufferTextDocument.Load (fileName, mimeType);

		public ITextDocument CreateNewDocument (ITextSource textSource, string fileName, string mimeType)
		{
			return new BufferTextDocument (textSource.Text, fileName, mimeType) { Encoding = textSource.Encoding };
		}

		public IReadonlyTextDocument CreateNewReadonlyDocument (ITextSource textSource, string fileName, string mimeType)
		{
			return new BufferTextDocument (textSource.Text, fileName, mimeType) { Encoding = textSource.Encoding, IsReadOnly = true };
		}

		public ITextEditorImpl CreateNewEditor () => new ModernTextEditorView (new BufferTextDocument (), true);

		public ITextEditorImpl CreateNewEditor (string fileName, string mimeType) => new ModernTextEditorView (BufferTextDocument.Load (fileName, mimeType), true);

		public ITextEditorImpl CreateNewEditor (TextBufferFileModel textBufferFileModel) => new ModernTextEditorView (new BufferTextDocument (textBufferFileModel), true);

		public ITextEditorImpl CreateNewEditor (IReadonlyTextDocument document) => CreateNewEditor (document, TextEditorType.Default);

		public ITextEditorImpl CreateNewEditor (TextEditorType textEditorType) => new ModernTextEditorView (new BufferTextDocument (), true, textEditorType);

		public ITextEditorImpl CreateNewEditor (string fileName, string mimeType, TextEditorType textEditorType) => new ModernTextEditorView (BufferTextDocument.Load (fileName, mimeType), true, textEditorType);

		public ITextEditorImpl CreateNewEditor (IReadonlyTextDocument document, TextEditorType textEditorType)
		{
			if (document is BufferTextDocument shared)
				return new ModernTextEditorView (shared, false, textEditorType);
			var copy = new BufferTextDocument (document.Text, document.FileName, document.MimeType) {
				Encoding = document.Encoding,
				IsReadOnly = document is not ITextDocument,
			};
			return new ModernTextEditorView (copy, true, textEditorType);
		}

		public string[] GetSyntaxProperties (string mimeType, string name) => null;
	}
}
