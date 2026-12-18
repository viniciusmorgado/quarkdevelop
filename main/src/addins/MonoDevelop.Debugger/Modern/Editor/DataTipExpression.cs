//
// DataTipExpression.cs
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

using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MonoDevelop.Core;

namespace MonoDevelop.Debugger.Modern
{
	static class DataTipExpression
	{
		public static string At (string text, int offset, FilePath file)
		{
			if (string.IsNullOrEmpty (text) || offset < 0 || offset >= text.Length)
				return null;
			return file.HasExtension (".cs") ? InCSharp (text, offset) : ExpressionText.At (text, offset);
		}

		static string InCSharp (string text, int offset)
		{
			var root = CSharpSyntaxTree.ParseText (text).GetRoot ();
			var token = root.FindToken (offset);
			if (!token.Span.Contains (offset))
				return null;
			if (token.IsKind (SyntaxKind.ThisKeyword))
				return "this";
			if (!token.IsKind (SyntaxKind.IdentifierToken))
				return null;
			return token.Parent switch {
				IdentifierNameSyntax name => OfName (name),
				VariableDeclaratorSyntax or ParameterSyntax or SingleVariableDesignationSyntax or ForEachStatementSyntax or CatchDeclarationSyntax => token.ValueText,
				PropertyDeclarationSyntax or FieldDeclarationSyntax => token.ValueText,
				_ => null,
			};
		}

		static string OfName (IdentifierNameSyntax name)
		{
			if (SyntaxFacts.IsInTypeOnlyContext (name) || name.Parent is InvocationExpressionSyntax invocation && invocation.Expression == name)
				return null;
			ExpressionSyntax expression = name;
			if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name) {
				if (access.Parent is InvocationExpressionSyntax call && call.Expression == access)
					return null;
				expression = access;
			} else if (name.Parent is MemberBindingExpressionSyntax) {
				return null;
			}
			if (expression.DescendantNodesAndSelf ().Any (n => n is InvocationExpressionSyntax or AssignmentExpressionSyntax or PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax))
				return null;
			return string.Concat (expression.DescendantTokens ().Select (t => t.Text));
		}
	}
}
