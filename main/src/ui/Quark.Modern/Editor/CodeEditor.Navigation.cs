//
// CodeEditor.Navigation.cs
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
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.CodeAnalysis;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Ide.Gui;

namespace Quark.Modern.Editor
{
	sealed partial class CodeEditor
	{
		public void Select (int offset, int length)
		{
			offset = Math.Clamp (offset, 0, view.Document.TextLength);
			length = Math.Clamp (length, 0, view.Document.TextLength - offset);
			var location = view.Document.GetLocation (offset);
			view.Select (offset, length);
			view.CaretOffset = offset + length;
			view.ScrollTo (location.Line, location.Column);
			view.TextArea.Focus ();
		}

		public void SelectAfterLoad (int offset, int length) => SelectWhenLoadedAsync (offset, length).Ignore ();

		internal async Task SelectWhenLoadedAsync (int offset, int length)
		{
			for (var i = 0; i < 100 && (buffer == null || view.Document.TextLength < offset + length || !view.IsAttachedToVisualTree ()); i++)
				await Task.Delay (30);
			await Dispatcher.UIThread.InvokeAsync (() => { }, DispatcherPriority.Loaded);
			Select (offset, length);
		}

		bool IsCSharp => RoslynServices.IsCSharp (fileName);

		[CommandUpdateHandler (CodeCommands.GoToDefinition)]
		[CommandUpdateHandler (CodeCommands.FindReferences)]
		[CommandUpdateHandler (EditCommands.Rename)]
		internal void UpdateNavigation (CommandInfo info) => info.Enabled = IsCSharp && RoslynDocument != null;

		[CommandHandler (CodeCommands.GoToDefinition)]
		void GoToDefinition () => GoToDefinitionAsync ().Ignore ();

		[CommandHandler (CodeCommands.FindReferences)]
		void FindReferences () => FindReferencesAsync ().Ignore ();

		[CommandHandler (EditCommands.Rename)]
		void Rename () => RenameAsync ().Ignore ();

		async Task<(Microsoft.CodeAnalysis.Document Document, ISymbol Symbol)> SymbolAtCaretAsync ()
		{
			var document = await CurrentRoslynDocumentAsync ();
			if (document == null)
				return default;
			var symbol = await CodeNavigation.SymbolAtAsync (document, view.CaretOffset, CancellationToken.None);
			if (symbol == null)
				IdeApp.Workbench.StatusBar.ShowWarning (GettextCatalog.GetString ("No symbol at the caret."));
			return (document, symbol);
		}

		public async Task GoToDefinitionAsync ()
		{
			try {
				var (document, symbol) = await SymbolAtCaretAsync ();
				if (symbol == null)
					return;
				var locations = await CodeNavigation.DefinitionsAsync (symbol, document.Project.Solution, CancellationToken.None);
				if (locations.Count == 0) {
					var assembly = symbol.ContainingAssembly?.Name;
					IdeApp.Workbench.StatusBar.ShowMessage (assembly == null
						? GettextCatalog.GetString ("'{0}' has no source definition.", CodeNavigation.Describe (symbol))
						: GettextCatalog.GetString ("'{0}' is defined in the assembly {1}, which has no source.", CodeNavigation.Describe (symbol), assembly));
					return;
				}
				if (locations.Count > 1) {
					ShowLocations (locations, GettextCatalog.GetString ("Definitions of '{0}'", CodeNavigation.Describe (symbol)));
					return;
				}
				await NavigateToAsync (locations[0]);
			} catch (Exception ex) {
				LoggingService.LogError ("Go to definition failed", ex);
			}
		}

		public static Task NavigateToAsync (SourceLocation location)
			=> OpenAndSelectAsync (location.FileName, IdeApp.Workspace.GetProjectsContainingFile (location.FileName).FirstOrDefault (), location.Offset, location.Length);

		public static async Task OpenAndSelectAsync (FilePath fileName, MonoDevelop.Projects.WorkspaceObject owner, int offset, int length)
		{
			var document = await IdeApp.Workbench.OpenDocument (fileName, owner, OpenDocumentOptions.Default);
			if (document == null)
				return;
			for (var i = 0; i < 100; i++) {
				var editor = document.GetContent<CodeEditor> ();
				if (editor != null) {
					await editor.SelectWhenLoadedAsync (offset, length);
					return;
				}
				await Task.Delay (30);
			}
		}

		public async Task FindReferencesAsync ()
		{
			try {
				var (document, symbol) = await SymbolAtCaretAsync ();
				if (symbol == null)
					return;
				var description = CodeNavigation.Describe (symbol);
				using var monitor = IdeApp.Workbench.ProgressMonitors.GetSearchProgressMonitor (true, true);
				monitor.ReportStatus (GettextCatalog.GetString ("Searching for references to '{0}'…", description));
				var locations = await Task.Run (() => CodeNavigation.ReferencesAsync (symbol, document.Project.Solution, monitor.CancellationToken));
				monitor.ReportResults (locations.Select (CodeNavigation.ToSearchResult).ToList ());
				monitor.ReportStatus (GettextCatalog.GetPluralString ("{0} reference to '{1}'", "{0} references to '{1}'", locations.Count, locations.Count, description));
			} catch (OperationCanceledException) {
			} catch (Exception ex) {
				LoggingService.LogError ("Find references failed", ex);
			}
		}

		static void ShowLocations (System.Collections.Generic.IReadOnlyList<SourceLocation> locations, string title)
		{
			using var monitor = IdeApp.Workbench.ProgressMonitors.GetSearchProgressMonitor (true, true);
			monitor.ReportResults (locations.Select (CodeNavigation.ToSearchResult).ToList ());
			monitor.ReportStatus (title);
		}

		public async Task RenameAsync ()
		{
			try {
				var (document, symbol) = await SymbolAtCaretAsync ();
				if (symbol == null)
					return;
				if (!symbol.Locations.Any (l => l.IsInSource)) {
					MessageService.ShowWarning (GettextCatalog.GetString ("'{0}' is not defined in the source of this solution and cannot be renamed.", CodeNavigation.Describe (symbol)));
					return;
				}
				var newName = MessageService.GetTextResponse (
					GettextCatalog.GetString ("New name for '{0}':", CodeNavigation.Describe (symbol)),
					GettextCatalog.GetString ("Rename"),
					symbol.Name);
				if (string.IsNullOrWhiteSpace (newName) || newName.Trim () == symbol.Name)
					return;
				newName = newName.Trim ();
				if (!Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier (newName)) {
					MessageService.ShowError (GettextCatalog.GetString ("'{0}' is not a valid identifier.", newName));
					return;
				}
				var solution = document.Project.Solution;
				var renamed = await Task.Run (() => CodeNavigation.RenameAsync (solution, symbol, newName, CancellationToken.None));
				var files = await CodeNavigation.ApplyAsync (solution, renamed, CancellationToken.None);
				IdeApp.Workbench.StatusBar.ShowMessage (GettextCatalog.GetPluralString ("Renamed '{0}' to '{1}' in {2} file.", "Renamed '{0}' to '{1}' in {2} files.", files, symbol.Name, newName, files));
			} catch (Exception ex) {
				LoggingService.LogError ("Rename failed", ex);
				MessageService.ShowError (GettextCatalog.GetString ("The rename could not be completed."), ex.Message);
			}
		}
	}
}
