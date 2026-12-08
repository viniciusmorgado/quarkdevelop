//
// ClassificationTests.cs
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
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;
using Quark.Modern.Editor;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ClassificationTests
	{
		static async Task<(string Text, string Token)[]> ClassifyAsync (string code)
		{
			using var workspace = new AdhocWorkspace (MefHostServices.DefaultHost);
			var references = ((string)AppContext.GetData ("TRUSTED_PLATFORM_ASSEMBLIES")).Split (Path.PathSeparator)
				.Where (path => Path.GetFileName (path) is "System.Runtime.dll" or "System.Private.CoreLib.dll" or "System.Console.dll")
				.Select (path => MetadataReference.CreateFromFile (path));
			var project = workspace.AddProject (ProjectInfo.Create (ProjectId.CreateNewId (), VersionStamp.Create (), "Sample", "Sample",
				LanguageNames.CSharp, metadataReferences: references));
			var document = workspace.AddDocument (project.Id, "Program.cs", SourceText.From (code));
			var spans = await RoslynServices.ClassifyAsync (document, CancellationToken.None);
			return spans.Select (span => (code[span.Start..span.End], span.Token)).ToArray ();
		}

		[Test]
		public async Task CodeIsColoredWithTheSyntaxTokensAsync ()
		{
			var spans = await ClassifyAsync ("class Greeter\n{\n\t// says hello\n\tstring Hello () => \"Hello\" + 42;\n}\n");

			Assert.That (spans, Does.Contain (("class", "Syntax.Keyword")));
			Assert.That (spans, Does.Contain (("Greeter", "Syntax.Type")));
			Assert.That (spans, Does.Contain (("// says hello", "Syntax.Comment")));
			Assert.That (spans, Does.Contain (("string", "Syntax.Keyword")));
			Assert.That (spans, Does.Contain (("Hello", "Syntax.Method")));
			Assert.That (spans, Does.Contain (("\"Hello\"", "Syntax.String")));
			Assert.That (spans, Does.Contain (("42", "Syntax.Number")));
			Assert.That (spans, Does.Contain (("+", "Syntax.Punctuation")));
		}

		[Test]
		public async Task SpansAreSortedAndDoNotCoverPlainIdentifiersAsync ()
		{
			var spans = await ClassifyAsync ("class C { void M () { int local = 1; local++; } }");

			var texts = spans.Select (span => span.Text).ToList ();
			Assert.That (texts, Does.Not.Contain ("local"));
			Assert.That (texts.IndexOf ("class"), Is.LessThan (texts.IndexOf ("void")));
		}

		[Test]
		public void OnlyCSharpFilesAreClassifiedByRoslyn ()
		{
			Assert.IsTrue (RoslynServices.IsCSharp (new MonoDevelop.Core.FilePath ("/src/Program.cs")));
			Assert.IsFalse (RoslynServices.IsCSharp (new MonoDevelop.Core.FilePath ("/src/App.axaml")));
		}
	}
}
