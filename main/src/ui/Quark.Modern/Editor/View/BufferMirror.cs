//
// BufferMirror.cs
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
using System.Linq;
using AvaloniaEdit.Document;
using Microsoft.VisualStudio.Text;

namespace Quark.Modern.Editor
{
	sealed class BufferMirror : IDisposable
	{
		readonly TextDocument document;
		bool applyingBufferChange;
		bool applyingDocumentChange;

		public BufferMirror (TextDocument document)
		{
			this.document = document;
			document.UndoStack.SizeLimit = 0;
			document.Changed += OnDocumentChanged;
		}

		public ITextBuffer Buffer { get; private set; }

		public bool IsApplyingBufferChange => applyingBufferChange;

		public event EventHandler BufferChangeApplied;

		public void Attach (ITextBuffer buffer)
		{
			if (Buffer != null)
				Buffer.Changed -= OnBufferChanged;
			Buffer = buffer;
			applyingBufferChange = true;
			try {
				document.Text = buffer?.CurrentSnapshot.GetText () ?? "";
			} finally {
				applyingBufferChange = false;
			}
			if (buffer != null)
				buffer.Changed += OnBufferChanged;
			BufferChangeApplied?.Invoke (this, EventArgs.Empty);
		}

		void OnDocumentChanged (object sender, DocumentChangeEventArgs e)
		{
			if (applyingBufferChange || Buffer == null)
				return;
			applyingDocumentChange = true;
			try {
				Buffer.Replace (new Span (e.Offset, e.RemovalLength), e.InsertedText.Text);
			} finally {
				applyingDocumentChange = false;
			}
		}

		void OnBufferChanged (object sender, TextContentChangedEventArgs e)
		{
			if (applyingDocumentChange)
				return;
			applyingBufferChange = true;
			try {
				document.BeginUpdate ();
				foreach (var change in e.Changes.OrderByDescending (c => c.OldPosition))
					document.Replace (change.OldPosition, change.OldLength, change.NewText);
			} finally {
				document.EndUpdate ();
				applyingBufferChange = false;
			}
			BufferChangeApplied?.Invoke (this, EventArgs.Empty);
		}

		public void Dispose ()
		{
			document.Changed -= OnDocumentChanged;
			if (Buffer != null)
				Buffer.Changed -= OnBufferChanged;
			Buffer = null;
		}
	}
}
