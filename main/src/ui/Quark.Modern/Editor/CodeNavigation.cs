//
// CodeNavigation.cs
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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Rename;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.Text;
using MonoDevelop.Core;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide;
using MonoDevelop.Ide.FindInFiles;

namespace Quark.Modern.Editor
{
	public enum CodeCommands
	{
		GoToDefinition,
		FindReferences,
	}

	readonly record struct SourceLocation (string FileName, int Offset, int Length);

	static class CodeNavigation
	{
		public static async Task<ISymbol> SymbolAtAsync (Microsoft.CodeAnalysis.Document document, int offset, CancellationToken token)
		{
			var symbol = await SymbolFinder.FindSymbolAtPositionAsync (document, offset, token).ConfigureAwait (false);
			if (symbol == null && offset > 0)
				symbol = await SymbolFinder.FindSymbolAtPositionAsync (document, offset - 1, token).ConfigureAwait (false);
			if (symbol == null)
				return null;
			if (symbol is IAliasSymbol alias)
				symbol = alias.Target;
			return symbol;
		}

		public static async Task<IReadOnlyList<SourceLocation>> DefinitionsAsync (ISymbol symbol, Solution solution, CancellationToken token)
		{
			var definition = await SymbolFinder.FindSourceDefinitionAsync (symbol, solution, token).ConfigureAwait (false) ?? symbol;
			if (definition is IMethodSymbol { PartialImplementationPart: { } implementation })
				definition = implementation;
			return definition.Locations
				.Where (l => l.IsInSource && !string.IsNullOrEmpty (l.SourceTree?.FilePath))
				.Select (l => new SourceLocation (l.SourceTree.FilePath, l.SourceSpan.Start, l.SourceSpan.Length))
				.ToList ();
		}

		public static async Task<IReadOnlyList<SourceLocation>> ReferencesAsync (ISymbol symbol, Solution solution, CancellationToken token)
		{
			var references = await SymbolFinder.FindReferencesAsync (symbol, solution, token).ConfigureAwait (false);
			var result = new HashSet<SourceLocation> ();
			foreach (var reference in references) {
				foreach (var location in reference.Definition.Locations.Where (l => l.IsInSource && !string.IsNullOrEmpty (l.SourceTree?.FilePath)))
					result.Add (new SourceLocation (location.SourceTree.FilePath, location.SourceSpan.Start, location.SourceSpan.Length));
				foreach (var location in reference.Locations) {
					var path = location.Document.FilePath;
					if (!string.IsNullOrEmpty (path) && location.Location.IsInSource)
						result.Add (new SourceLocation (path, location.Location.SourceSpan.Start, location.Location.SourceSpan.Length));
				}
			}
			return result.OrderBy (l => l.FileName, StringComparer.Ordinal).ThenBy (l => l.Offset).ToList ();
		}

		public static string Describe (ISymbol symbol) => symbol.ToDisplayString (SymbolDisplayFormat.CSharpShortErrorMessageFormat);

		public static async Task<Solution> RenameAsync (Solution solution, ISymbol symbol, string newName, CancellationToken token)
			=> await Renamer.RenameSymbolAsync (solution, symbol, new SymbolRenameOptions (), newName, token).ConfigureAwait (false);

		public static async Task<int> ApplyAsync (Solution original, Solution changed, CancellationToken token)
		{
			var count = 0;
			foreach (var projectChanges in changed.GetChanges (original).GetProjectChanges ()) {
				foreach (var id in projectChanges.GetChangedDocuments (true)) {
					var before = original.GetDocument (id);
					var after = changed.GetDocument (id);
					if (before?.FilePath == null || after == null)
						continue;
					var changes = (await after.GetTextChangesAsync (before, token).ConfigureAwait (false)).ToList ();
					if (changes.Count == 0)
						continue;
					var newText = (await after.GetTextAsync (token).ConfigureAwait (false)).ToString ();
					await Runtime.RunInMainThread (() => ApplyToFile (before.FilePath, changes, newText));
					count++;
				}
			}
			return count;
		}

		static void ApplyToFile (string fileName, IReadOnlyList<Microsoft.CodeAnalysis.Text.TextChange> changes, string newText)
		{
			var buffer = !IdeApp.IsInitialized ? null : IdeServices.DocumentManager.Documents
				.FirstOrDefault (d => !d.FileName.IsNullOrEmpty && d.FileName.FullPath == ((FilePath)fileName).FullPath)
				?.GetContent<ITextBuffer> ();
			if (buffer != null) {
				using var edit = buffer.CreateEdit ();
				foreach (var change in changes)
					edit.Replace (new Span (change.Span.Start, change.Span.Length), change.NewText ?? "");
				edit.Apply ();
				return;
			}
			TextFileUtility.ReadAllText (fileName, out var encoding);
			var attributes = IdeApp.IsInitialized ? IdeServices.DesktopService.GetFileAttributes (fileName) : null;
			TextFileUtility.WriteText (fileName, newText, encoding ?? System.Text.Encoding.UTF8);
			if (attributes != null)
				IdeServices.DesktopService.SetFileAttributes (fileName, attributes);
			FileService.NotifyFileChanged (fileName);
		}

		public static SearchResult ToSearchResult (SourceLocation location)
		{
			var project = IdeApp.IsInitialized ? IdeApp.Workspace.GetProjectsContainingFile (location.FileName).FirstOrDefault () : null;
			return new SearchResult (new FileProvider (location.FileName, project), location.Offset, location.Length);
		}
	}
}
