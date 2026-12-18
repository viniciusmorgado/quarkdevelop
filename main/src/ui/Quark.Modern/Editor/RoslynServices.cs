//
// RoslynServices.cs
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
using Microsoft.CodeAnalysis.Classification;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using MonoDevelop.Core;
using MonoDevelop.Ide;

namespace Quark.Modern.Editor
{
	readonly record struct SymbolCrumb (string Text, string Icon);

	static class RoslynServices
	{
		public static Document FindDocument (FilePath file)
		{
			if (file.IsNullOrEmpty || !IdeApp.IsInitialized)
				return null;
			foreach (var solution in IdeApp.Workspace.GetAllSolutions ()) {
				var workspace = IdeServices.TypeSystemService.GetWorkspace (solution);
				var current = workspace?.CurrentSolution;
				var id = current?.GetDocumentIdsWithFilePath (file.FullPath).FirstOrDefault ();
				if (id != null)
					return current.GetDocument (id);
			}
			return null;
		}

		public static async Task<IReadOnlyList<SymbolCrumb>> SymbolPathAsync (Document document, int offset, CancellationToken token)
		{
			var root = await document.GetSyntaxRootAsync (token).ConfigureAwait (false);
			if (root == null || offset > root.FullSpan.End)
				return Array.Empty<SymbolCrumb> ();
			var node = root.FindToken (Math.Max (0, Math.Min (offset, root.FullSpan.End - 1))).Parent;
			var crumbs = new List<SymbolCrumb> ();
			for (; node != null; node = node.Parent) {
				switch (node) {
				case BaseTypeDeclarationSyntax type:
					crumbs.Add (new SymbolCrumb (type.Identifier.Text, "type"));
					break;
				case MethodDeclarationSyntax method:
					crumbs.Add (new SymbolCrumb (method.Identifier.Text, "method"));
					break;
				case ConstructorDeclarationSyntax constructor:
					crumbs.Add (new SymbolCrumb (constructor.Identifier.Text, "method"));
					break;
				case PropertyDeclarationSyntax property:
					crumbs.Add (new SymbolCrumb (property.Identifier.Text, "property"));
					break;
				case EventDeclarationSyntax eventDeclaration:
					crumbs.Add (new SymbolCrumb (eventDeclaration.Identifier.Text, "event"));
					break;
				case FieldDeclarationSyntax field when field.Declaration.Variables.Count > 0:
					crumbs.Add (new SymbolCrumb (field.Declaration.Variables[0].Identifier.Text, "field"));
					break;
				case BaseNamespaceDeclarationSyntax ns:
					crumbs.Add (new SymbolCrumb (ns.Name.ToString (), "namespace"));
					break;
				}
			}
			crumbs.Reverse ();
			return crumbs;
		}

		public static bool IsCSharp (FilePath file) => file.HasExtension (".cs");
	}
}
