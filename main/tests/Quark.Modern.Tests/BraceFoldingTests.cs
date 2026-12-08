//
// BraceFoldingTests.cs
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
using System.Linq;
using AvaloniaEdit.Document;
using NUnit.Framework;
using Quark.Modern.Editor;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class BraceFoldingTests
	{
		static (int Start, int End)[] Fold (string text)
			=> BraceFolding.Create (new TextDocument (text)).Select (folding => (folding.StartOffset, folding.EndOffset)).ToArray ();

		[Test]
		public void NestedBlocksFoldFromTheirOpeningToTheirClosingBrace ()
		{
			var text = "class C\n{\n\tvoid M ()\n\t{\n\t}\n}\n";

			Assert.AreEqual (new[] { (text.IndexOf ('{'), text.LastIndexOf ('}') + 1), (text.IndexOf ("\t{", StringComparison.Ordinal) + 1, text.IndexOf ("\t}", StringComparison.Ordinal) + 2) }, Fold (text));
		}

		[Test]
		public void BlocksOnOneLineDoNotFold ()
		{
			Assert.IsEmpty (Fold ("int P { get; set; }\n"));
		}

		[Test]
		public void BracesInStringsAndCommentsAreIgnored ()
		{
			var text = "void M ()\n{\n\tvar s = \"{\\\"\";\n\t// }\n\t/* } { */\n}\n";

			Assert.AreEqual (new[] { (text.IndexOf ('{'), text.LastIndexOf ('}') + 1) }, Fold (text));
		}

		[Test]
		public void AnUnclosedBraceDoesNotFold ()
		{
			Assert.IsEmpty (Fold ("void M ()\n{\n"));
		}
	}
}
