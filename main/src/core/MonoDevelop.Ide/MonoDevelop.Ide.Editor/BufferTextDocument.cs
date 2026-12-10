//
// BufferTextDocument.cs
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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.VisualStudio.Platform;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Operations;
using Microsoft.VisualStudio.Utilities;
using MonoDevelop.Core;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Gui.Documents;
using VsTextDocument = Microsoft.VisualStudio.Text.ITextDocument;

namespace MonoDevelop.Ide.Editor
{
	sealed class BufferTextDocument : ITextDocument, IDisposable
	{
		readonly TextBufferFileModel fileModel;
		VsTextDocument vsDocument;
		bool ownsVsDocument;
		ITextSnapshot currentSnapshot;
		string mimeType;
		int undoGroupDepth;

		public BufferTextDocument (string text = null, string fileName = null, string mimeType = null)
		{
			this.mimeType = mimeType;
			var buffer = PlatformCatalog.Instance.TextBufferFactoryService.CreateTextBuffer (new StringReader (text ?? string.Empty), ContentTypeFor (fileName, mimeType));
			var document = PlatformCatalog.Instance.TextDocumentFactoryService.CreateTextDocument (buffer, fileName ?? string.Empty);
			document.Encoding = TextFileUtility.DefaultEncoding;
			Attach (document, true);
		}

		public BufferTextDocument (TextBufferFileModel fileModel)
		{
			this.fileModel = fileModel;
			Attach (fileModel.TextDocument, false);
			fileModel.TextBufferInstanceChanged += OnTextBufferInstanceChanged;
		}

		public static BufferTextDocument Load (string fileName, string mimeType)
		{
			var text = TextFileUtility.GetText (fileName, out var encoding);
			return new BufferTextDocument (text, fileName, mimeType) { Encoding = encoding };
		}

		public event EventHandler<TextChangeEventArgs> TextChanging;

		public event EventHandler<TextChangeEventArgs> TextChanged;

		public event EventHandler FileNameChanged;

		public event EventHandler MimeTypeChanged;

		public event EventHandler TextBufferChanged;

		public ITextBuffer TextBuffer => vsDocument.TextBuffer;

		ITextSource Source => new SnapshotTextSource (Encoding, currentSnapshot);

		public ITextSourceVersion Version => new SnapshotTextSourceVersion (currentSnapshot.Version);

		public bool IsReadOnly { get; set; }

		public FilePath FileName {
			get => vsDocument.FilePath;
			set {
				if (value != FileName)
					vsDocument.Rename (value);
			}
		}

		public string MimeType {
			get {
				mimeType ??= MimeTypeCatalog.Instance.GetMimeTypeForContentType (TextBuffer.ContentType);
				return mimeType ?? MimeTypeCatalog.TextPlain;
			}
			set {
				if (mimeType == value)
					return;
				mimeType = value;
				var contentType = ContentTypeFor (FileName, value);
				if (TextBuffer.CurrentSnapshot.ContentType != contentType)
					TextBuffer.ChangeContentType (contentType, null);
				MimeTypeChanged?.Invoke (this, EventArgs.Empty);
			}
		}

		public Encoding Encoding {
			get => vsDocument.Encoding;
			set => vsDocument.Encoding = value ?? TextFileUtility.DefaultEncoding;
		}

		public string Text {
			get => currentSnapshot.GetText ();
			set => TextBuffer.Replace (new Span (0, TextBuffer.CurrentSnapshot.Length), value ?? string.Empty);
		}

		public char this[int offset] {
			get => currentSnapshot[offset];
			set => TextBuffer.Replace (new Span (offset, 1), value.ToString ());
		}

		public int Length => currentSnapshot.Length;

		public int LineCount => currentSnapshot.LineCount;

		public bool IsInAtomicUndo => undoGroupDepth > 0;

		static IContentType ContentTypeFor (string fileName, string mimeType)
		{
			return MimeTypeCatalog.Instance.GetContentTypeForMimeType (mimeType, fileName)
				?? PlatformCatalog.Instance.ContentTypeRegistryService.UnknownContentType;
		}

		static EventInfo ChangedImmediateEvent (ITextBuffer buffer)
		{
			return buffer.GetType ().GetEvent ("ChangedImmediate", BindingFlags.NonPublic | BindingFlags.Instance);
		}

		void Attach (VsTextDocument document, bool owned)
		{
			Detach ();
			vsDocument = document;
			ownsVsDocument = owned;
			currentSnapshot = TextBuffer.CurrentSnapshot;
			TextBuffer.Properties[typeof (ITextDocument)] = this;
			TextBuffer.Changed += OnTextBufferChanged;
			ChangedImmediateEvent (TextBuffer)?.AddMethod.Invoke (TextBuffer, new object[] { (EventHandler<TextContentChangedEventArgs>)OnTextBufferChangedImmediate });
			TextBuffer.ContentTypeChanged += OnContentTypeChanged;
			vsDocument.FileActionOccurred += OnFileActionOccurred;
		}

		void Detach ()
		{
			if (vsDocument == null)
				return;
			ChangedImmediateEvent (TextBuffer)?.RemoveMethod.Invoke (TextBuffer, new object[] { (EventHandler<TextContentChangedEventArgs>)OnTextBufferChangedImmediate });
			TextBuffer.Changed -= OnTextBufferChanged;
			TextBuffer.ContentTypeChanged -= OnContentTypeChanged;
			if (TextBuffer.Properties.TryGetProperty (typeof (ITextDocument), out object owner) && owner == this)
				TextBuffer.Properties.RemoveProperty (typeof (ITextDocument));
			vsDocument.FileActionOccurred -= OnFileActionOccurred;
			if (ownsVsDocument)
				vsDocument.Dispose ();
			vsDocument = null;
		}

		void OnTextBufferInstanceChanged (object sender, EventArgs e)
		{
			Attach (fileModel.TextDocument, false);
			TextBufferChanged?.Invoke (this, EventArgs.Empty);
		}

		static TextChangeEventArgs ToChangeArgs (TextContentChangedEventArgs args)
		{
			return new TextChangeEventArgs (args.Changes.Select (change => new TextChange (change.OldPosition, change.NewPosition, change.OldText, change.NewText)).ToList ());
		}

		void OnTextBufferChangedImmediate (object sender, TextContentChangedEventArgs args)
		{
			if (args.Changes == null)
				return;
			TextChanging?.Invoke (this, ToChangeArgs (args));
			currentSnapshot = args.After;
		}

		void OnTextBufferChanged (object sender, TextContentChangedEventArgs args)
		{
			currentSnapshot = args.After;
			if (args.Changes == null || args.Changes.Count == 0)
				return;
			TextChanged?.Invoke (this, ToChangeArgs (args));
		}

		void OnContentTypeChanged (object sender, ContentTypeChangedEventArgs args)
		{
			currentSnapshot = TextBuffer.CurrentSnapshot;
			mimeType = null;
			MimeTypeChanged?.Invoke (this, EventArgs.Empty);
		}

		void OnFileActionOccurred (object sender, TextDocumentFileActionEventArgs args)
		{
			if (args.FileActionType == FileActionTypes.DocumentRenamed)
				FileNameChanged?.Invoke (this, EventArgs.Empty);
		}

		public void InsertText (int offset, string text) => TextBuffer.Insert (offset, text ?? string.Empty);

		public void InsertText (int offset, ITextSource text) => InsertText (offset, text?.Text);

		public void RemoveText (int offset, int length) => TextBuffer.Delete (new Span (offset, length));

		public void ReplaceText (int offset, int length, string value) => TextBuffer.Replace (new Span (offset, length), value ?? string.Empty);

		public void ReplaceText (int offset, int length, ITextSource value) => ReplaceText (offset, length, value?.Text);

		public void ApplyTextChanges (IEnumerable<Microsoft.CodeAnalysis.Text.TextChange> changes)
		{
			ArgumentNullException.ThrowIfNull (changes);
			using var edit = TextBuffer.CreateEdit ();
			foreach (var change in changes)
				edit.Replace (change.Span.Start, change.Span.Length, change.NewText);
			edit.Apply ();
		}

		public IDisposable OpenUndoGroup ()
		{
			undoGroupDepth++;
			return new UndoGroup (this, BeginUndoTransaction ());
		}

		public IReadonlyTextDocument CreateDocumentSnapshot () => new SnapshotReadonlyDocument (FileName, MimeType, Encoding, currentSnapshot);

		public int LocationToOffset (int line, int column) => SnapshotLines.LocationToOffset (this, line, column);

		public DocumentLocation OffsetToLocation (int offset) => SnapshotLines.OffsetToLocation (this, offset);

		public IDocumentLine GetLine (int lineNumber) => SnapshotLines.GetLine (currentSnapshot, lineNumber);

		public IDocumentLine GetLineByOffset (int offset) => SnapshotLines.GetLineByOffset (currentSnapshot, offset);

		public char GetCharAt (int offset) => currentSnapshot[offset];

		public string GetTextAt (int offset, int length) => currentSnapshot.GetText (offset, length);

		public TextReader CreateReader () => Source.CreateReader ();

		public TextReader CreateReader (int offset, int length) => Source.CreateReader (offset, length);

		public void WriteTextTo (TextWriter writer) => Source.WriteTextTo (writer);

		public void WriteTextTo (TextWriter writer, int offset, int length) => Source.WriteTextTo (writer, offset, length);

		public void CopyTo (int sourceIndex, char[] destination, int destinationIndex, int count) => currentSnapshot.CopyTo (sourceIndex, destination, destinationIndex, count);

		public ITextSource CreateSnapshot () => Source;

		public ITextSource CreateSnapshot (int offset, int length) => Source.CreateSnapshot (offset, length);

		public void Dispose ()
		{
			if (fileModel != null)
				fileModel.TextBufferInstanceChanged -= OnTextBufferInstanceChanged;
			Detach ();
		}

		const string UndoGroupDescription = "Edit";

		ITextUndoTransaction BeginUndoTransaction ()
		{
			var registry = PlatformCatalog.Instance?.TextUndoHistoryRegistry;
			if (registry == null || !registry.TryGetHistory (TextBuffer, out var history))
				return null;
			return history.CreateTransaction (UndoGroupDescription);
		}

		sealed class UndoGroup : IDisposable
		{
			BufferTextDocument document;
			readonly ITextUndoTransaction transaction;

			public UndoGroup (BufferTextDocument document, ITextUndoTransaction transaction)
			{
				this.document = document;
				this.transaction = transaction;
			}

			public void Dispose ()
			{
				if (document == null)
					return;
				document.undoGroupDepth--;
				document = null;
				if (transaction == null)
					return;
				transaction.Complete ();
				transaction.Dispose ();
			}
		}
	}
}
