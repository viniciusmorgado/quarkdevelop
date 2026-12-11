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

#pragma warning disable CS0618

using System;
using System.Linq;
using System.Threading.Tasks;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.CodeFormatting;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.Editor;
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
		const string FindReferencesCommand = "MonoDevelop.Refactoring.RefactoryCommands.FindReferences";

		static async Task<string> CheckNavigationAsync (Solution sln)
		{
			var caller = IdeApp.Workbench.ActiveDocument?.GetContent<TextEditor> ();
			if (caller?.Implementation is not ModernTextEditorView callerView)
				return "the active document has no Modern text editor view";
			var callerFile = caller.FileName;
			var call = caller.Text.IndexOf (CalledMethod, StringComparison.Ordinal);
			if (call < 0)
				return callerFile.FileName + " does not call " + CalledMethod;
			if (!await WaitForAnalysisAsync (caller))
				return "the Roslyn document of " + callerFile.FileName + " is missing";

			if (!callerView.GoToDeclarationAt (call + 1))
				return "Ctrl+click on Hello did not run Go to Declaration";
			var definition = await WaitForActiveEditorAsync (e => e.FileName != callerFile && WordAtCaret (e) == "Hello");
			if (definition == null)
				return "Ctrl+click on Hello did not open its declaration in another file (active: " + IdeApp.Workbench.ActiveDocument?.FileName + ")";
			LoggingService.LogInfo ("Smoke test: Ctrl+click on Hello opened {0} at line {1}", definition.FileName.FileName, definition.CaretLine);
			if (!await WaitForAnalysisAsync (definition))
				return "the Roslyn document of " + definition.FileName.FileName + " is missing";

			if (!IdeApp.CommandService.DispatchCommand (FindReferencesCommand, null, definition, CommandSource.Keybinding))
				return "the Find References command did not run in " + definition.FileName.FileName;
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

		static string WordAtCaret (TextEditor editor)
		{
			var text = editor.Text;
			int start = Math.Min (editor.CaretOffset, text.Length), end = start;
			while (start > 0 && (char.IsLetterOrDigit (text[start - 1]) || text[start - 1] == '_'))
				start--;
			while (end < text.Length && (char.IsLetterOrDigit (text[end]) || text[end] == '_'))
				end++;
			return text[start..end];
		}

		static async Task<string> CheckRenameAsync (TextEditor definition, TextEditor caller)
		{
			var definitionText = definition.Text;
			var callerText = caller.Text;
			definition.GrabFocus ();
			TextQuestionHandler.ScriptedAnswer = "Greet";
			try {
				IdeApp.CommandService.DispatchCommand (EditCommands.Rename, null, definition, CommandSource.Keybinding);
				for (var i = 0; i < 100 && !(caller.Text.Contains ("Greet (", StringComparison.Ordinal) && definition.Text.Contains ("string Greet (", StringComparison.Ordinal)); i++)
					await Task.Delay (100);
			} finally {
				TextQuestionHandler.ScriptedAnswer = null;
			}
			var renamed = caller.Text.Contains ("Greet (", StringComparison.Ordinal) && definition.Text.Contains ("string Greet (", StringComparison.Ordinal);
			LoggingService.LogInfo ("Smoke test: rename of Hello to Greet changed the declaration and the call: {0}", renamed);
			definition.Text = definitionText;
			caller.Text = callerText;
			foreach (var document in IdeApp.Workbench.Documents.Where (d => d.IsDirty && (d.FileName == definition.FileName || d.FileName == caller.FileName)).ToList ())
				await document.Save ();
			return renamed ? null : "rename did not change the declaration and the call";
		}

		static async Task<string> CheckCommentAndFormatAsync (TextEditor editor)
		{
			var original = editor.Text;
			editor.CaretOffset = original.IndexOf ("public static string", StringComparison.Ordinal);
			IdeApp.CommandService.DispatchCommand (EditCommands.ToggleCodeComment, null, editor, CommandSource.Keybinding);
			var commented = editor.GetLineText (editor.CaretLine).TrimStart ().StartsWith ("//", StringComparison.Ordinal);
			IdeApp.CommandService.DispatchCommand (EditCommands.ToggleCodeComment, null, editor, CommandSource.Keybinding);
			var restored = editor.Text == original;
			LoggingService.LogInfo ("Smoke test: toggle comment comments the line: {0}, and restores it: {1}", commented, restored);
			if (!commented || !restored)
				return "toggle comment did not comment and uncomment the line";

			var messy = original.Replace ("public static string", "public  static   string", StringComparison.Ordinal);
			editor.Text = messy;
			IdeApp.CommandService.DispatchCommand (CodeFormattingCommands.FormatBuffer, null, editor, CommandSource.Keybinding);
			for (var i = 0; i < 50 && editor.Text == messy; i++)
				await Task.Delay (100);
			var formatted = editor.Text.Contains ("public static string", StringComparison.Ordinal);
			LoggingService.LogInfo ("Smoke test: format document fixes the spacing: {0}", formatted);
			editor.Text = original;
			return formatted ? null : "format document did not fix the spacing";
		}

		static async Task<TextEditor> WaitForActiveEditorAsync (Func<TextEditor, bool> predicate)
		{
			for (var i = 0; i < 100; i++) {
				var editor = IdeApp.Workbench.ActiveDocument?.GetContent<TextEditor> ();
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
