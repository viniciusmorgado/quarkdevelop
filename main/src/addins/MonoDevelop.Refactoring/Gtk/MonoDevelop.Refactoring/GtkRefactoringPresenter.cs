//
// GtkRefactoringPresenter.cs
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
using MonoDevelop.CodeActions;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Refactoring.Rename;
using Quark.Gtk;
using Quark.Gtk.Components;
using Quark.Gtk.Gui.Pads;

namespace MonoDevelop.Refactoring
{
	sealed class GtkRefactoringPresenter : IRefactoringPresenter
	{
		public Task<CodeActionContainer> GetCurrentFixesAsync (TextEditor editor, CancellationToken cancellationToken)
		{
			var extension = editor?.GetContent<CodeActionEditorExtension> ();
			return extension != null ? extension.GetCurrentFixesAsync (cancellationToken) : Task.FromResult<CodeActionContainer> (null);
		}

		public void ShowCodeFixPreview (TextEditor editor, CodeAction fix, Xwt.Rectangle rect) => RefactoringPreviewTooltipWindow.ShowPreviewTooltip (editor, fix, rect);

		public Task<TextChange[]> ShowFixAllPreviewAsync (FixAllState state, string documentName, ImmutableArray<CodeActionOperation> operations, TextEditor editor)
		{
			return Xwt.Toolkit.CurrentEngine.Invoke (async () => {
				using (var dialog = new FixAllPreviewDialog (string.Join (", ", state.DiagnosticIds), documentName, state.Scope, operations, editor)) {
					await dialog.InitializeEditor ();
					var parent = Xwt.Toolkit.CurrentEngine.WrapWindow (IdeApp.Workbench.RootWindow);
					return dialog.Run (parent) == Xwt.Command.Apply ? dialog.GetApplicableChanges ().ToArray () : Array.Empty<TextChange> ();
				}
			});
		}

		public void ShowAllErrors ()
		{
			if (IdeApp.Workbench.GetPad<ErrorListPad> ()?.Content is ErrorListPad errorsPad)
				errorsPad.SetFilter (true, true, true);
		}

		public void ShowRenameDialog (ISymbol symbol, RenameRefactoring rename, List<string> changedDocuments)
		{
			using (var dialog = new RenameItemDialog (symbol, rename)) {
				if (changedDocuments != null)
					dialog.ChangedDocuments = changedDocuments;
				MessageService.ShowCustomDialog (dialog.ToDialog ());
			}
		}
	}
}
