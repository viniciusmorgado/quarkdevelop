//
// RefactoringPresenter.cs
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
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using Mono.Addins;
using MonoDevelop.CodeActions;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Refactoring.Rename;

namespace MonoDevelop.Refactoring
{
	interface IRefactoringPresenter
	{
		Task<CodeActionContainer> GetCurrentFixesAsync (TextEditor editor, CancellationToken cancellationToken);

		void ShowCodeFixPreview (TextEditor editor, CodeAction fix, Xwt.Rectangle rect);

		Task<TextChange[]> ShowFixAllPreviewAsync (FixAllState state, string documentName, ImmutableArray<CodeActionOperation> operations, TextEditor editor);

		void ShowAllErrors ();

		void ShowRenameDialog (ISymbol symbol, RenameRefactoring rename, List<string> changedDocuments);
	}

	static class RefactoringPresenter
	{
		const string PresentersPath = "/MonoDevelop/Refactoring/Presenters";

		static IRefactoringPresenter current;

		public static IRefactoringPresenter Current => current ??= Load ();

		static IRefactoringPresenter Load ()
		{
			AddinManager.AddExtensionNodeHandler (PresentersPath, (sender, args) => current = null);
			return AddinManager.GetExtensionObjects<IRefactoringPresenter> (PresentersPath, true).FirstOrDefault () ?? new DefaultRefactoringPresenter ();
		}
	}

	sealed class DefaultRefactoringPresenter : IRefactoringPresenter
	{
		public Task<CodeActionContainer> GetCurrentFixesAsync (TextEditor editor, CancellationToken cancellationToken) => Task.FromResult<CodeActionContainer> (null);

		public void ShowCodeFixPreview (TextEditor editor, CodeAction fix, Xwt.Rectangle rect)
		{
		}

		public Task<TextChange[]> ShowFixAllPreviewAsync (FixAllState state, string documentName, ImmutableArray<CodeActionOperation> operations, TextEditor editor)
		{
			LoggingService.LogInfo ("Refactoring: no preview of Fix All in this presentation");
			return Task.FromResult (Array.Empty<TextChange> ());
		}

		public void ShowAllErrors ()
		{
		}

		public void ShowRenameDialog (ISymbol symbol, RenameRefactoring rename, List<string> changedDocuments)
		{
			if (symbol == null)
				return;
			var newName = MessageService.GetTextResponse (
				GettextCatalog.GetString ("New name for '{0}':", symbol.Name),
				GettextCatalog.GetString ("Rename"),
				symbol.Name)?.Trim ();
			if (string.IsNullOrEmpty (newName) || newName == symbol.Name)
				return;
			RenameAsync (symbol, rename, newName).Ignore ();
		}

		static async Task RenameAsync (ISymbol symbol, RenameRefactoring rename, string newName)
		{
			try {
				var changes = await rename.PerformChangesAsync (symbol, new RenameRefactoring.RenameProperties { NewName = newName });
				using var monitor = IdeApp.Workbench.ProgressMonitors.GetBackgroundProgressMonitor (GettextCatalog.GetString ("Rename"), null);
				RefactoringService.AcceptChanges (monitor, changes);
			} catch (Exception ex) {
				LoggingService.LogError ("Error while renaming symbol " + symbol.Name, ex);
				MessageService.ShowError (GettextCatalog.GetString ("Error while renaming symbol {0}", symbol.Name), ex);
			}
		}
	}
}
