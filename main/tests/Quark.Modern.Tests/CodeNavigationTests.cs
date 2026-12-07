//
// CodeNavigationTests.cs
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
	public class CodeNavigationTests
	{
		const string Library = "namespace Lib;\n\npublic static class Greetings\n{\n\tpublic static string Hello (string name) => name;\n}\n";
		const string Caller = "class Program\n{\n\tstatic void Main () => System.Console.WriteLine (Lib.Greetings.Hello (\"x\"));\n}\n";
		static readonly string[] ReferenceFiles = { "/src/Greetings.cs", "/src/Program.cs" };

		static (AdhocWorkspace Workspace, Document Library, Document Caller) CreateSolution ()
		{
			var workspace = new AdhocWorkspace (MefHostServices.DefaultHost);
			var references = new[] {
				MetadataReference.CreateFromFile (typeof (object).Assembly.Location),
				MetadataReference.CreateFromFile (typeof (Console).Assembly.Location),
				MetadataReference.CreateFromFile (Path.Combine (Path.GetDirectoryName (typeof (object).Assembly.Location), "System.Runtime.dll")),
			};
			var project = workspace.AddProject (ProjectInfo.Create (ProjectId.CreateNewId (), VersionStamp.Default, "App", "App", LanguageNames.CSharp, metadataReferences: references));
			var library = workspace.AddDocument (DocumentInfo.Create (DocumentId.CreateNewId (project.Id), "Greetings.cs",
				loader: TextLoader.From (TextAndVersion.Create (SourceText.From (Library), VersionStamp.Default)), filePath: "/src/Greetings.cs"));
			var caller = workspace.AddDocument (DocumentInfo.Create (DocumentId.CreateNewId (project.Id), "Program.cs",
				loader: TextLoader.From (TextAndVersion.Create (SourceText.From (Caller), VersionStamp.Default)), filePath: "/src/Program.cs"));
			return (workspace, workspace.CurrentSolution.GetDocument (library.Id), workspace.CurrentSolution.GetDocument (caller.Id));
		}

		static int CallOffset => Caller.IndexOf ("Hello (", StringComparison.Ordinal);

		[Test]
		public async Task TheSymbolAtTheCaretIsFoundInsideAndRightAfterTheNameAsync ()
		{
			var (workspace, _, caller) = CreateSolution ();
			using (workspace) {
				var inside = await CodeNavigation.SymbolAtAsync (caller, CallOffset + 2, CancellationToken.None);
				var after = await CodeNavigation.SymbolAtAsync (caller, CallOffset + "Hello".Length, CancellationToken.None);
				var nothing = await CodeNavigation.SymbolAtAsync (caller, Caller.IndexOf ("static", StringComparison.Ordinal) + 2, CancellationToken.None);

				Assert.AreEqual ("Hello", inside?.Name);
				Assert.AreEqual ("Hello", after?.Name);
				Assert.IsNull (nothing);
				Assert.AreEqual ("Greetings.Hello(string)", CodeNavigation.Describe (inside));
			}
		}

		[Test]
		public async Task TheDefinitionIsTheDeclarationInTheOtherFileAsync ()
		{
			var (workspace, _, caller) = CreateSolution ();
			using (workspace) {
				var symbol = await CodeNavigation.SymbolAtAsync (caller, CallOffset, CancellationToken.None);
				var definitions = await CodeNavigation.DefinitionsAsync (symbol, caller.Project.Solution, CancellationToken.None);

				Assert.AreEqual (1, definitions.Count);
				Assert.AreEqual ("/src/Greetings.cs", definitions[0].FileName);
				Assert.AreEqual (Library.IndexOf ("Hello", StringComparison.Ordinal), definitions[0].Offset);
				Assert.AreEqual (5, definitions[0].Length);
			}
		}

		[Test]
		public async Task AMetadataSymbolHasNoSourceDefinitionAsync ()
		{
			var (workspace, _, caller) = CreateSolution ();
			using (workspace) {
				var symbol = await CodeNavigation.SymbolAtAsync (caller, Caller.IndexOf ("WriteLine", StringComparison.Ordinal), CancellationToken.None);
				var definitions = await CodeNavigation.DefinitionsAsync (symbol, caller.Project.Solution, CancellationToken.None);

				Assert.AreEqual ("WriteLine", symbol?.Name);
				Assert.AreEqual (0, definitions.Count);
			}
		}

		[Test]
		public async Task TheReferencesIncludeTheDeclarationAndTheCallAsync ()
		{
			var (workspace, _, caller) = CreateSolution ();
			using (workspace) {
				var symbol = await CodeNavigation.SymbolAtAsync (caller, CallOffset, CancellationToken.None);
				var references = await CodeNavigation.ReferencesAsync (symbol, caller.Project.Solution, CancellationToken.None);

				Assert.AreEqual (ReferenceFiles, references.Select (r => r.FileName).ToArray ());
				Assert.AreEqual (CallOffset, references[1].Offset);
			}
		}

		[Test]
		public async Task RenameChangesTheDeclarationAndEveryCallAsync ()
		{
			var (workspace, library, caller) = CreateSolution ();
			using (workspace) {
				var symbol = await CodeNavigation.SymbolAtAsync (caller, CallOffset, CancellationToken.None);
				var renamed = await CodeNavigation.RenameAsync (caller.Project.Solution, symbol, "Greet", CancellationToken.None);

				var libraryText = (await renamed.GetDocument (library.Id).GetTextAsync ()).ToString ();
				var callerText = (await renamed.GetDocument (caller.Id).GetTextAsync ()).ToString ();
				Assert.AreEqual (Library.Replace ("Hello", "Greet", StringComparison.Ordinal), libraryText);
				Assert.AreEqual (Caller.Replace ("Hello", "Greet", StringComparison.Ordinal), callerText);
			}
		}

		[Test]
		public async Task RenameWritesTheFilesThatAreNotOpenAsync ()
		{
			var directory = Directory.CreateTempSubdirectory ("quark-rename.");
			try {
				var libraryFile = Path.Combine (directory.FullName, "Greetings.cs");
				var callerFile = Path.Combine (directory.FullName, "Program.cs");
				await File.WriteAllTextAsync (libraryFile, Library);
				await File.WriteAllTextAsync (callerFile, Caller);
				using var workspace = new AdhocWorkspace (MefHostServices.DefaultHost);
				var project = workspace.AddProject (ProjectInfo.Create (ProjectId.CreateNewId (), VersionStamp.Default, "App", "App", LanguageNames.CSharp,
					metadataReferences: new[] { MetadataReference.CreateFromFile (typeof (object).Assembly.Location) }));
				workspace.AddDocument (DocumentInfo.Create (DocumentId.CreateNewId (project.Id), "Greetings.cs",
					loader: TextLoader.From (TextAndVersion.Create (SourceText.From (Library), VersionStamp.Default)), filePath: libraryFile));
				var callerId = workspace.AddDocument (DocumentInfo.Create (DocumentId.CreateNewId (project.Id), "Program.cs",
					loader: TextLoader.From (TextAndVersion.Create (SourceText.From (Caller), VersionStamp.Default)), filePath: callerFile)).Id;
				var solution = workspace.CurrentSolution;
				var symbol = await CodeNavigation.SymbolAtAsync (solution.GetDocument (callerId), CallOffset, CancellationToken.None);
				var renamed = await CodeNavigation.RenameAsync (solution, symbol, "Greet", CancellationToken.None);

				var count = await ModernTestSession.AwaitOnUiThreadAsync (() => CodeNavigation.ApplyAsync (solution, renamed, CancellationToken.None));

				Assert.AreEqual (2, count);
				Assert.AreEqual (Library.Replace ("Hello", "Greet", StringComparison.Ordinal), await File.ReadAllTextAsync (libraryFile));
				Assert.AreEqual (Caller.Replace ("Hello", "Greet", StringComparison.Ordinal), await File.ReadAllTextAsync (callerFile));
			} finally {
				directory.Delete (true);
			}
		}

		[Test]
		public void ALocationBecomesASearchResultOfItsFile ()
		{
			var result = CodeNavigation.ToSearchResult (new SourceLocation ("/src/Missing.cs", 12, 5));

			Assert.AreEqual ("/src/Missing.cs", result.FileName);
			Assert.AreEqual ((12, 5), (result.Offset, result.Length));
		}
	}
}
