//
// ModernSmokeTest.Navigation.cs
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
using System.Threading;
using System.Threading.Tasks;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.CodeFormatting;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Projects;
using Quark.Modern.Editor;
using Quark.Modern.Pads;
using Quark.Modern.Shell;

namespace Quark.Modern.Hosting
{
	sealed partial class ModernSmokeTest
	{
		const string CalledMethod = "Hello (";

		static async Task<string> CheckNavigationAsync (Solution sln)
		{
			var caller = IdeApp.Workbench.ActiveDocument?.GetContent<CodeEditor> ();
			if (caller == null)
				return "the active document has no Modern editor";
			var callerFile = caller.FileName;
			var call = caller.Document.Text.IndexOf (CalledMethod, StringComparison.Ordinal);
			if (call < 0)
				return callerFile.FileName + " does not call " + CalledMethod;
			if (!await WaitForRoslynAsync (caller))
				return "the Roslyn document of " + callerFile.FileName + " is missing";

			caller.TextArea.Caret.Offset = call + 1;
			await caller.GoToDefinitionAsync ();
			var definition = await WaitForActiveEditorAsync (e => e.FileName != callerFile);
			if (definition == null)
				return "go to definition did not open another file";
			for (var i = 0; i < 50 && definition.TextArea.Selection.IsEmpty; i++)
				await Task.Delay (100);
			var selected = definition.TextArea.Selection.GetText ();
			LoggingService.LogInfo ("Smoke test: go to definition of Hello opened {0} at line {1}, selection \"{2}\"", definition.FileName.FileName, definition.TextArea.Caret.Line, selected);
			if (selected != "Hello")
				return "go to definition selected \"" + selected + "\"";

			await definition.FindReferencesAsync ();
			var pad = await WaitForSearchRowsAsync (2);
			var references = pad?.Rows.OfType<SearchMatchRow> ().ToList ();
			LoggingService.LogInfo ("Smoke test: find references shows {0} results in {1} files: {2}", references?.Count ?? 0, pad?.Rows.OfType<SearchFileRow> ().Count () ?? 0, pad?.StatusText);
			if (references == null || references.Count < 2 || !references.Any (r => r.FileName == callerFile))
				return "find references did not find the call in " + callerFile.FileName;

			await FindInFilesRunner.RunAsync (new FindInFilesRequest {
				Pattern = "Greetings",
				Scope = SearchScopeKind.Solution,
				Options = new FilterOptions { FileMask = "*.cs", CaseSensitive = true },
			});
			pad = await WaitForSearchRowsAsync (2);
			var found = pad?.Rows.OfType<SearchMatchRow> ().Select (r => ((FilePath)r.FileName).FileName).Distinct ().OrderBy (n => n).ToList ();
			LoggingService.LogInfo ("Smoke test: find in files of Greetings shows {0} in {1}", pad?.Rows.OfType<SearchMatchRow> ().Count () ?? 0, found == null ? "" : string.Join (", ", found));
			if (found == null || !found.Contains ("Greetings.cs") || !found.Contains (callerFile.FileName))
				return "find in files did not find Greetings in both files";

			var renameFailure = await CheckRenameAsync (definition, caller);
			if (renameFailure != null)
				return renameFailure;
			return await CheckCommentAndFormatAsync (definition);
		}

		static async Task<string> CheckRenameAsync (CodeEditor definition, CodeEditor caller)
		{
			var document = await definition.CurrentRoslynDocumentAsync ();
			var symbol = await CodeNavigation.SymbolAtAsync (document, definition.CaretOffset - 1, CancellationToken.None);
			if (symbol?.Name != "Hello")
				return "no Hello symbol at the definition";
			var solution = document.Project.Solution;
			var renamed = await CodeNavigation.RenameAsync (solution, symbol, "Greet", CancellationToken.None);
			var files = await CodeNavigation.ApplyAsync (solution, renamed, CancellationToken.None);
			await Task.Delay (300);
			var callerText = caller.Document.Text;
			LoggingService.LogInfo ("Smoke test: rename of Hello to Greet changed {0} files; the caller calls Greet: {1}", files, callerText.Contains ("Greet (", StringComparison.Ordinal));
			if (files < 2 || !callerText.Contains ("Greet (", StringComparison.Ordinal) || !definition.Document.Text.Contains ("string Greet (", StringComparison.Ordinal))
				return "rename did not change the definition and the call";
			definition.TextArea.Document.UndoStack.Undo ();
			caller.TextArea.Document.UndoStack.Undo ();
			await Task.Delay (300);
			return caller.Document.Text.Contains (CalledMethod, StringComparison.Ordinal) ? null : "undo did not restore the call";
		}

		static async Task<string> CheckCommentAndFormatAsync (CodeEditor editor)
		{
			var original = editor.Document.Text;
			editor.TextArea.Caret.Offset = editor.Document.Text.IndexOf ("public static string", StringComparison.Ordinal);
			IdeApp.CommandService.DispatchCommand (EditCommands.ToggleCodeComment, null, editor, CommandSource.Keybinding);
			var commented = editor.Document.GetText (editor.Document.GetLineByOffset (editor.CaretOffset)).TrimStart ().StartsWith ("// ", StringComparison.Ordinal);
			IdeApp.CommandService.DispatchCommand (EditCommands.ToggleCodeComment, null, editor, CommandSource.Keybinding);
			var restored = editor.Document.Text == original;
			LoggingService.LogInfo ("Smoke test: toggle comment comments the line: {0}, and restores it: {1}", commented, restored);
			if (!commented || !restored)
				return "toggle comment did not comment and uncomment the line";

			var messy = original.Replace ("public static string", "public  static   string", StringComparison.Ordinal);
			editor.Document.Text = messy;
			IdeApp.CommandService.DispatchCommand (CodeFormattingCommands.FormatBuffer, null, editor, CommandSource.Keybinding);
			for (var i = 0; i < 50 && editor.Document.Text == messy; i++)
				await Task.Delay (100);
			var formatted = editor.Document.Text.Contains ("public static string", StringComparison.Ordinal);
			LoggingService.LogInfo ("Smoke test: format document fixes the spacing: {0}", formatted);
			editor.Document.Text = original;
			return formatted ? null : "format document did not fix the spacing";
		}

		static async Task<bool> WaitForRoslynAsync (CodeEditor editor)
		{
			for (var i = 0; i < 150; i++) {
				if (editor.RoslynDocument != null)
					return true;
				await Task.Delay (100);
			}
			return false;
		}

		static async Task<CodeEditor> WaitForActiveEditorAsync (Func<CodeEditor, bool> predicate)
		{
			for (var i = 0; i < 100; i++) {
				var editor = IdeApp.Workbench.ActiveDocument?.GetContent<CodeEditor> ();
				if (editor != null && predicate (editor))
					return editor;
				await Task.Delay (100);
			}
			return null;
		}

		static async Task<SearchResultsPad> WaitForSearchRowsAsync (int minimum)
		{
			for (var i = 0; i < 150; i++) {
				var pad = IdeApp.Workbench.Pads.Select (p => p.Content).OfType<SearchResultsPad> ().FirstOrDefault ();
				if (pad != null && !pad.IsSearching && pad.Rows.OfType<SearchMatchRow> ().Count () >= minimum)
					return pad;
				await Task.Delay (100);
			}
			return IdeApp.Workbench.Pads.Select (p => p.Content).OfType<SearchResultsPad> ().FirstOrDefault ();
		}
	}
}
