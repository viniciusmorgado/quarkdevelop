//
// SnapshotTextSource.cs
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
using System.Text;
using Microsoft.VisualStudio.Text;
using MonoDevelop.Core;
using MonoDevelop.Core.Text;

namespace MonoDevelop.Ide.Editor
{
	class SnapshotTextSource : ITextSource
	{
		protected readonly SnapshotSpan Span;

		public SnapshotTextSource (Encoding encoding, SnapshotSpan span)
		{
			Encoding = encoding;
			Span = span;
		}

		public SnapshotTextSource (Encoding encoding, ITextSnapshot snapshot)
			: this (encoding, new SnapshotSpan (snapshot, 0, snapshot.Length))
		{
		}

		public ITextSourceVersion Version => null;

		public Encoding Encoding { get; }

		public int Length => Span.Length;

		[System.Diagnostics.CodeAnalysis.SuppressMessage ("Microsoft.Naming", "CA1721:PropertyNamesShouldNotMatchGetMethods")]
		public string Text => Span.GetText ();

		public char this[int offset] => Span.Snapshot[offset + Span.Start.Position];

		public char GetCharAt (int offset) => Span.Snapshot[offset + Span.Start.Position];

		public string GetTextAt (int offset, int length) => Span.Snapshot.GetText (offset + Span.Start.Position, length);

		public TextReader CreateReader () => new Microsoft.VisualStudio.Platform.NewTextSnapshotToTextReader (Span.Snapshot, Span.Start, Span.Length);

		public TextReader CreateReader (int offset, int length)
		{
			if (offset < 0 || offset > Length)
				throw new ArgumentOutOfRangeException (nameof (offset));
			int end = offset + length;
			if (end < offset || end > Length)
				throw new ArgumentOutOfRangeException (nameof (length));
			return new Microsoft.VisualStudio.Platform.NewTextSnapshotToTextReader (Span.Snapshot, Span.Start + offset, length);
		}

		public void WriteTextTo (TextWriter writer) => WriteTextTo (writer, 0, Span.Length);

		public void WriteTextTo (TextWriter writer, int offset, int length)
		{
			Span.Snapshot.Write (writer, new Microsoft.VisualStudio.Text.Span (Span.Start.Position + offset, length));
		}

		public void CopyTo (int sourceIndex, char[] destination, int destinationIndex, int count)
		{
			Span.Snapshot.CopyTo (Span.Start.Position + sourceIndex, destination, destinationIndex, count);
		}

		public ITextSource CreateSnapshot () => this;

		public ITextSource CreateSnapshot (int offset, int length)
		{
			return new SnapshotTextSource (Encoding, new SnapshotSpan (Span.Snapshot, Span.Start.Position + offset, length));
		}
	}

	sealed class SnapshotTextReader : TextReader
	{
		readonly SnapshotSpan span;
		int currentPosition;

		public SnapshotTextReader (SnapshotSpan span)
		{
			this.span = span;
		}

		public SnapshotTextReader (ITextSnapshot snapshot, int offset, int length)
			: this (new SnapshotSpan (snapshot, offset, length))
		{
		}

		public override int Peek ()
		{
			if (currentPosition >= span.Length)
				return -1;
			return span.Snapshot[span.Start.Position + currentPosition];
		}

		public override int Read ()
		{
			if (currentPosition >= span.Length)
				return -1;
			return span.Snapshot[span.Start.Position + currentPosition++];
		}

		public override int Read (char[] buffer, int index, int count)
		{
			ObjectDisposedException.ThrowIf (currentPosition == -1, this);
			ArgumentNullException.ThrowIfNull (buffer);
			ArgumentOutOfRangeException.ThrowIfNegative (index);
			ArgumentOutOfRangeException.ThrowIfNegative (count);
			if (index + count < 0 || index + count > buffer.Length)
				throw new ArgumentOutOfRangeException (nameof (count));

			int charactersToRead = Math.Min (span.Length - currentPosition, count);
			span.Snapshot.CopyTo (span.Start.Position + currentPosition, buffer, index, charactersToRead);
			currentPosition += charactersToRead;
			return charactersToRead;
		}

		public override int ReadBlock (char[] buffer, int index, int count) => Read (buffer, index, count);

		public override string ReadLine ()
		{
			ObjectDisposedException.ThrowIf (currentPosition == -1, this);
			if (currentPosition >= span.Length)
				return null;

			int position = span.Start.Position + currentPosition;
			var line = span.Snapshot.GetLineFromPosition (position);
			int end = Math.Min (line.End.Position, span.End.Position);
			string text = end > position ? span.Snapshot.GetText (position, end - position) : string.Empty;
			currentPosition = Math.Min (line.EndIncludingLineBreak.Position, span.End.Position) - span.Start.Position;
			return text;
		}

		public override string ReadToEnd ()
		{
			ObjectDisposedException.ThrowIf (currentPosition == -1, this);
			string text = span.Snapshot.GetText (span.Start.Position + currentPosition, span.Length - currentPosition);
			currentPosition = span.Length;
			return text;
		}

		public override void Close ()
		{
			currentPosition = -1;
			base.Close ();
		}

		protected override void Dispose (bool disposing)
		{
			currentPosition = -1;
			base.Dispose (disposing);
		}
	}

	sealed class SnapshotTextSourceVersion : ITextSourceVersion
	{
		readonly ITextVersion version;

		public SnapshotTextSourceVersion (ITextVersion version)
		{
			this.version = version;
		}

		public bool BelongsToSameDocumentAs (ITextSourceVersion other)
		{
			return (other as SnapshotTextSourceVersion)?.version.TextBuffer == version.TextBuffer;
		}

		SnapshotTextSourceVersion SameDocument (ITextSourceVersion other)
		{
			var otherVersion = other as SnapshotTextSourceVersion;
			if (otherVersion?.version.TextBuffer != version.TextBuffer)
				throw new ArgumentException (nameof (other) + " is from a different document");
			return otherVersion;
		}

		public int CompareAge (ITextSourceVersion other)
		{
			return Math.Sign (version.VersionNumber - SameDocument (other).version.VersionNumber);
		}

		public IEnumerable<TextChangeEventArgs> GetChangesTo (ITextSourceVersion other)
		{
			var otherVersion = SameDocument (other);
			int cmp = version.VersionNumber - otherVersion.version.VersionNumber;
			if (cmp == 0)
				yield break;
			if (cmp > 0) {
				var v = otherVersion.version;
				while (v != version) {
					if (v.Changes != null) {
						for (int i = v.Changes.Count - 1; i >= 0; --i) {
							var change = v.Changes[i];
							yield return new TextChangeEventArgs (change.OldPosition, change.NewPosition, change.OldText, change.NewText);
						}
					}
					v = v.Next;
				}
			} else {
				var changes = new List<TextChangeEventArgs> (other.GetChangesTo (this));
				for (int i = changes.Count - 1; i >= 0; --i)
					yield return changes[i];
			}
		}

		public int MoveOffsetTo (ITextSourceVersion other, int oldOffset)
		{
			var otherVersion = SameDocument (other);
			int cmp = version.VersionNumber - otherVersion.version.VersionNumber;
			if (cmp == 0)
				return oldOffset;
			return cmp > 0
				? Tracking.TrackPositionBackwardInTime (PointTrackingMode.Positive, oldOffset, version, otherVersion.version)
				: Tracking.TrackPositionForwardInTime (PointTrackingMode.Positive, oldOffset, version, otherVersion.version);
		}
	}

	sealed class SnapshotDocumentLine : IDocumentLine, ISnapshotDocumentLine
	{
		public SnapshotDocumentLine (ITextSnapshotLine line)
		{
			Line = line;
		}

		public ITextSnapshotLine Line { get; }

		public int Offset => Line.Start.Position;

		public int Length => Line.Length;

		public int EndOffset => Line.End.Position;

		public int LengthIncludingDelimiter => Line.LengthIncludingLineBreak;

		public int EndOffsetIncludingDelimiter => Line.EndIncludingLineBreak.Position;

		public ISegment SegmentIncludingDelimiter => new TextSegment (Offset, LengthIncludingDelimiter);

		public int DelimiterLength => Line.LineBreakLength;

		public UnicodeNewline UnicodeNewline => NewlineOf (Line);

		public int LineNumber => Line.LineNumber + 1;

		public IDocumentLine PreviousLine => Line.LineNumber > 0 ? new SnapshotDocumentLine (Line.Snapshot.GetLineFromLineNumber (Line.LineNumber - 1)) : null;

		public IDocumentLine NextLine => Line.LineNumber + 1 < Line.Snapshot.LineCount ? new SnapshotDocumentLine (Line.Snapshot.GetLineFromLineNumber (Line.LineNumber + 1)) : null;

		static UnicodeNewline NewlineOf (ITextSnapshotLine line)
		{
			if (line.LineBreakLength == 2)
				return UnicodeNewline.CRLF;
			if (line.LineBreakLength == 0)
				return UnicodeNewline.Unknown;
			return line.Snapshot[line.End] switch {
				'\u000A' => UnicodeNewline.LF,
				'\u000D' => UnicodeNewline.CR,
				'\u0085' => UnicodeNewline.NEL,
				'\u2028' => UnicodeNewline.LS,
				'\u2029' => UnicodeNewline.PS,
				_ => UnicodeNewline.Unknown,
			};
		}

		public override int GetHashCode () => Line.Snapshot.GetHashCode () ^ Line.LineNumber;

		public override bool Equals (object obj)
		{
			return obj is SnapshotDocumentLine other && other.Line.Snapshot == Line.Snapshot && other.Line.LineNumber == Line.LineNumber;
		}

		public override string ToString () => $"[SnapshotDocumentLine: LineNumber={LineNumber}, Offset={Offset}]";
	}

	static class SnapshotLines
	{
		public static IDocumentLine GetLine (ITextSnapshot snapshot, int lineNumber)
		{
			int index = lineNumber - 1;
			if (index < 0 || index >= snapshot.LineCount)
				return null;
			return new SnapshotDocumentLine (snapshot.GetLineFromLineNumber (index));
		}

		public static IDocumentLine GetLineByOffset (ITextSnapshot snapshot, int offset)
		{
			if (offset < 0 || offset > snapshot.Length)
				return null;
			return new SnapshotDocumentLine (snapshot.GetLineFromPosition (offset));
		}

		public static int LocationToOffset (IReadonlyTextDocument document, int line, int column)
		{
			if (line > document.LineCount || line < DocumentLocation.MinLine)
				return -1;
			var documentLine = document.GetLine (line);
			return Math.Min (document.Length, documentLine.Offset + Math.Max (0, Math.Min (documentLine.Length, column - 1)));
		}

		public static DocumentLocation OffsetToLocation (IReadonlyTextDocument document, int offset)
		{
			var line = document.GetLineByOffset (offset);
			if (line == null)
				return DocumentLocation.Empty;
			var column = Math.Max (1, Math.Min (line.LengthIncludingDelimiter, offset - line.Offset) + 1);
			return new DocumentLocation (line.LineNumber, column);
		}
	}

	sealed class SnapshotReadonlyDocument : SnapshotTextSource, IReadonlyTextDocument
	{
		public SnapshotReadonlyDocument (string fileName, string mimeType, Encoding encoding, ITextSnapshot snapshot)
			: base (encoding, snapshot)
		{
			FileName = fileName;
			MimeType = mimeType;
		}

		public bool IsReadOnly => true;

		public FilePath FileName { get; }

		public string MimeType { get; }

		public int LineCount => Span.Snapshot.LineCount;

		public int LocationToOffset (int line, int column) => SnapshotLines.LocationToOffset (this, line, column);

		public DocumentLocation OffsetToLocation (int offset) => SnapshotLines.OffsetToLocation (this, offset);

		public IDocumentLine GetLine (int lineNumber) => SnapshotLines.GetLine (Span.Snapshot, lineNumber);

		public IDocumentLine GetLineByOffset (int offset) => SnapshotLines.GetLineByOffset (Span.Snapshot, offset);
	}
}
