//
// ModernCaret.cs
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
using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	sealed class ModernCaret : Caret
	{
		readonly ModernTextEditorView owner;
		DocumentLocation lastLocation;
		int lastOffset;

		public ModernCaret (ModernTextEditorView owner)
		{
			this.owner = owner;
			lastLocation = Location;
			lastOffset = Native.Offset;
		}

		AvaloniaEdit.Editing.Caret Native => owner.Surface.TextArea.Caret;

		static bool OnUiThread => Avalonia.Threading.Dispatcher.UIThread.CheckAccess ();

		public override DocumentLocation Location {
			get => OnUiThread ? new DocumentLocation (Native.Line, Native.Column) : lastLocation;
			set {
				var document = owner.Surface.Document;
				var line = Math.Clamp (value.Line, 1, document.LineCount);
				var documentLine = document.GetLineByNumber (line);
				Native.Offset = documentLine.Offset + Math.Clamp (value.Column - 1, 0, documentLine.Length);
			}
		}

		public override int Offset {
			get => OnUiThread ? Native.Offset : lastOffset;
			set => Native.Offset = Math.Clamp (value, 0, owner.Surface.Document.TextLength);
		}

		internal void RaisePositionChanged ()
		{
			var old = lastLocation;
			lastLocation = Location;
			lastOffset = Native.Offset;
			OnPositionChanged (new CaretLocationEventArgs (old, owner.TextBuffer.CurrentSnapshot, CaretChangeReason.Movement));
		}
	}
}
