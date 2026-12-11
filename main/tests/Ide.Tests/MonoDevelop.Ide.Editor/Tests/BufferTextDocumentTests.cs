//
// BufferTextDocumentTests.cs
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

using System.Collections.Generic;
using System.Text;
using MonoDevelop.Core.Text;
using NUnit.Framework;

namespace MonoDevelop.Ide.Editor
{
	public class BufferTextDocumentTests : TextDocumentTestBase
	{
		protected override ITextDocument CreateTextDocument (string text, Encoding enc = null)
		{
			return new BufferTextDocument (text) { Encoding = enc };
		}

		[Test]
		public void TextChangingSeesTheOldTextAndTextChangedTheNew ()
		{
			using var document = new BufferTextDocument ("hello world");
			var seen = new List<string> ();
			document.TextChanging += (sender, args) => seen.Add ("changing:" + document.Text);
			document.TextChanged += (sender, args) => seen.Add ("changed:" + document.Text + ":" + args.TextChanges[0].InsertedText.Text);

			document.ReplaceText (6, 5, "there");

			Assert.That (seen, Is.EqualTo (new[] { "changing:hello world", "changed:hello there:there" }));
		}

		[Test]
		public void LinesFollowTheBufferDelimiters ()
		{
			using var document = new BufferTextDocument ("a\r\nbb\ncc");

			Assert.That (document.LineCount, Is.EqualTo (3));
			Assert.That (document.GetLine (1).UnicodeNewline, Is.EqualTo (UnicodeNewline.CRLF));
			Assert.That (document.GetLine (2).UnicodeNewline, Is.EqualTo (UnicodeNewline.LF));
			Assert.That (document.GetLine (3).NextLine, Is.Null);
			Assert.That (document.GetLineByOffset (4).LineNumber, Is.EqualTo (2));
			Assert.That (document.OffsetToLocation (4), Is.EqualTo (new DocumentLocation (2, 2)));
		}

		[Test]
		public void VersionTracksOffsetsAcrossEdits ()
		{
			using var document = new BufferTextDocument ("0123456789");
			var before = document.Version;

			document.InsertText (0, "abc");

			Assert.That (before.MoveOffsetTo (document.Version, 5), Is.EqualTo (8));
			Assert.That (document.Version.CompareAge (before), Is.EqualTo (1));
		}

		[Test]
		public void DocumentRegistersItselfOnItsBuffer ()
		{
			using var document = new BufferTextDocument ("x");

			Assert.That (document.TextBuffer.Properties.GetProperty<ITextDocument> (typeof (ITextDocument)), Is.SameAs (document));
		}

		[Test]
		public void UndoGroupsNest ()
		{
			using var document = new BufferTextDocument ("x");

			using (document.OpenUndoGroup ()) {
				using (document.OpenUndoGroup ())
					Assert.That (document.IsInAtomicUndo, Is.True);
				Assert.That (document.IsInAtomicUndo, Is.True);
			}

			Assert.That (document.IsInAtomicUndo, Is.False);
		}
	}

	public class BufferTextDocumentSnapshotTests : ReadonlyTextDocumentTestBase
	{
		protected override IReadonlyTextDocument CreateReadonlyTextDocument (string text, Encoding enc = null)
		{
			return new BufferTextDocument (text) { Encoding = enc }.CreateDocumentSnapshot ();
		}
	}
}
