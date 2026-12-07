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
	readonly record struct ColoredSpan (int Start, int End, string Token);

	readonly record struct EditorDiagnostic (int Start, int End, DiagnosticSeverity Severity, string Id, string Message);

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

		public static async Task<IReadOnlyList<ColoredSpan>> ClassifyAsync (Document document, CancellationToken token)
		{
			var text = await document.GetTextAsync (token).ConfigureAwait (false);
			var spans = await Classifier.GetClassifiedSpansAsync (document, new TextSpan (0, text.Length), token).ConfigureAwait (false);
			var result = new List<ColoredSpan> (spans.Count ());
			foreach (var span in spans) {
				var tokenName = TokenFor (span.ClassificationType);
				if (tokenName != null)
					result.Add (new ColoredSpan (span.TextSpan.Start, span.TextSpan.End, tokenName));
			}
			result.Sort ((a, b) => a.Start.CompareTo (b.Start));
			return result;
		}

		static string TokenFor (string classification)
		{
			switch (classification) {
			case ClassificationTypeNames.Keyword:
			case ClassificationTypeNames.ControlKeyword:
			case ClassificationTypeNames.PreprocessorKeyword:
				return "Syntax.Keyword";
			case ClassificationTypeNames.ClassName:
			case ClassificationTypeNames.RecordClassName:
			case ClassificationTypeNames.RecordStructName:
			case ClassificationTypeNames.StructName:
			case ClassificationTypeNames.InterfaceName:
			case ClassificationTypeNames.EnumName:
			case ClassificationTypeNames.DelegateName:
			case ClassificationTypeNames.TypeParameterName:
			case ClassificationTypeNames.ModuleName:
				return "Syntax.Type";
			case ClassificationTypeNames.MethodName:
			case ClassificationTypeNames.ExtensionMethodName:
				return "Syntax.Method";
			case ClassificationTypeNames.StringLiteral:
			case ClassificationTypeNames.VerbatimStringLiteral:
			case ClassificationTypeNames.StringEscapeCharacter:
				return "Syntax.String";
			case ClassificationTypeNames.NumericLiteral:
				return "Syntax.Number";
			case ClassificationTypeNames.Comment:
			case ClassificationTypeNames.ExcludedCode:
				return "Syntax.Comment";
			case ClassificationTypeNames.Punctuation:
			case ClassificationTypeNames.Operator:
			case ClassificationTypeNames.OperatorOverloaded:
				return "Syntax.Punctuation";
			}
			return classification.StartsWith ("xml doc comment", StringComparison.Ordinal) ? "Syntax.Comment" : null;
		}

		public static async Task<IReadOnlyList<EditorDiagnostic>> DiagnoseAsync (Document document, CancellationToken token)
		{
			var model = await document.GetSemanticModelAsync (token).ConfigureAwait (false);
			if (model == null)
				return Array.Empty<EditorDiagnostic> ();
			return model.GetDiagnostics (cancellationToken: token)
				.Where (d => d.Severity >= DiagnosticSeverity.Warning && d.Location.IsInSource)
				.Select (d => new EditorDiagnostic (d.Location.SourceSpan.Start, d.Location.SourceSpan.End, d.Severity, d.Id, d.GetMessage (System.Globalization.CultureInfo.CurrentCulture)))
				.ToList ();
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
