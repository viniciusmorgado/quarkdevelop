//
// StructurePad.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Editor;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Pads
{
	sealed class StructurePad : PadContent
	{
		readonly DockPanel root = new DockPanel ();
		readonly TreeView tree = new TreeView ();
		readonly TextBlock placeholder = new TextBlock {
			Classes = { "tertiary" },
			Margin = new Thickness (12),
			TextWrapping = Avalonia.Media.TextWrapping.Wrap,
		};
		IModernCodeDocument editor;
		CancellationTokenSource pending;

		public StructurePad ()
		{
			tree.DoubleTapped += (sender, args) => JumpToSelected ();
			tree.KeyDown += (sender, args) => {
				if (args.Key == Key.Enter) {
					JumpToSelected ();
					args.Handled = true;
				}
			};
			root.Children.Add (placeholder);
			root.Children.Add (tree);
			IdeApp.Workbench.ActiveDocumentChanged += (sender, args) => Track (IdeApp.Workbench.ActiveDocument?.GetContent<IModernCodeDocument> ());
			Track (IdeApp.Workbench.ActiveDocument?.GetContent<IModernCodeDocument> ());
		}

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public IReadOnlyList<OutlineItem> Items { get; private set; } = Array.Empty<OutlineItem> ();

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			window.Title = GettextCatalog.GetString ("Structure");
		}

		public override void Dispose ()
		{
			Track (null);
			pending?.Dispose ();
			base.Dispose ();
		}

		void Track (IModernCodeDocument value)
		{
			if (editor == value)
				return;
			if (editor != null)
				editor.Analyzed -= OnAnalyzed;
			editor = value;
			if (editor != null)
				editor.Analyzed += OnAnalyzed;
			RefreshAsync ().Ignore ();
		}

		void OnAnalyzed (object sender, EventArgs e) => RefreshAsync ().Ignore ();

		async Task RefreshAsync ()
		{
			if (pending != null) {
				await pending.CancelAsync ();
				pending.Dispose ();
			}
			pending = new CancellationTokenSource ();
			var token = pending.Token;
			var document = editor?.RoslynDocument;
			IReadOnlyList<OutlineItem> items = Array.Empty<OutlineItem> ();
			if (document != null) {
				try {
					var syntax = await document.GetSyntaxRootAsync (token).ConfigureAwait (false);
					var text = await document.GetTextAsync (token).ConfigureAwait (false);
					items = syntax == null ? Array.Empty<OutlineItem> () : Outline.Build (syntax, text);
				} catch (OperationCanceledException) {
					return;
				} catch (Exception ex) {
					LoggingService.LogError ("Structure outline failed", ex);
				}
			}
			await Dispatcher.UIThread.InvokeAsync (() => {
				if (token.IsCancellationRequested)
					return;
				Show (items, document != null);
			});
		}

		void Show (IReadOnlyList<OutlineItem> items, bool isCSharp)
		{
			Items = items;
			tree.Items.Clear ();
			foreach (var item in items)
				tree.Items.Add (CreateItem (item));
			placeholder.IsVisible = items.Count == 0;
			tree.IsVisible = items.Count > 0;
			placeholder.Text = editor == null
				? GettextCatalog.GetString ("Open a C# file to see its structure.")
				: isCSharp
					? GettextCatalog.GetString ("This file has no types or members.")
					: GettextCatalog.GetString ("Structure is available for C# files.");
		}

		static TreeViewItem CreateItem (OutlineItem item)
		{
			var glyph = Icons.Create (item.Icon, 14, item.Color);
			glyph.VerticalAlignment = VerticalAlignment.Center;
			var label = new TextBlock { Text = item.Text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
			if (item.IsGroup || item.Depth == 0)
				label.Classes.Add ("strong");
			var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { glyph, label } };
			ToolTip.SetTip (header, item.Text);
			var node = new TreeViewItem { Header = header, Tag = item, IsExpanded = true };
			foreach (var child in item.Children)
				node.Items.Add (CreateItem (child));
			return node;
		}

		void JumpToSelected ()
		{
			if (tree.SelectedItem is TreeViewItem { Tag: OutlineItem { Line: > 0 } item })
				editor?.GoTo (item.Line, item.Column);
		}
	}

	sealed record OutlineItem (string Text, string Icon, string Color, int Line, int Column, int Depth, bool IsGroup, IReadOnlyList<OutlineItem> Children);

	static class Outline
	{
		public static IReadOnlyList<OutlineItem> Build (Microsoft.CodeAnalysis.SyntaxNode root, Microsoft.CodeAnalysis.Text.SourceText text)
		{
			var types = TypesIn (root).Select (t => TypeItem (t, text, 0)).ToList ();
			var topLevel = root.ChildNodes ().OfType<GlobalStatementSyntax> ().ToList ();
			if (topLevel.Count > 0) {
				var (line, column) = Position (topLevel[0], text);
				var functions = topLevel.Select (s => s.Statement).OfType<LocalFunctionStatementSyntax> ()
					.Select (f => Member (f.Identifier.Text + Parameters (f.ParameterList), "method", "Syntax.Method", f, text, 2))
					.ToList ();
				var children = functions.Count > 0 ? new[] { Group (GettextCatalog.GetString ("Methods"), functions) } : Array.Empty<OutlineItem> ();
				types.Insert (0, new OutlineItem (GettextCatalog.GetString ("Top-level statements"), "type", "Syntax.Type", line, column, 0, false, children));
			}
			return types;
		}

		static IEnumerable<BaseTypeDeclarationSyntax> TypesIn (Microsoft.CodeAnalysis.SyntaxNode node)
		{
			foreach (var child in node.ChildNodes ()) {
				if (child is BaseTypeDeclarationSyntax type)
					yield return type;
				else if (child is BaseNamespaceDeclarationSyntax) {
					foreach (var nested in TypesIn (child))
						yield return nested;
				}
			}
		}

		static OutlineItem TypeItem (BaseTypeDeclarationSyntax type, Microsoft.CodeAnalysis.Text.SourceText text, int depth)
		{
			var properties = new List<OutlineItem> ();
			var commands = new List<OutlineItem> ();
			var methods = new List<OutlineItem> ();
			var fields = new List<OutlineItem> ();
			var events = new List<OutlineItem> ();
			var nestedTypes = new List<OutlineItem> ();
			if (type is TypeDeclarationSyntax declaration) {
				foreach (var member in declaration.Members) {
					switch (member) {
					case PropertyDeclarationSyntax property when IsCommand (property.Type):
						commands.Add (Member (property.Identifier.Text + " : " + property.Type, "event", "State.Warning", property, text, depth + 2));
						break;
					case PropertyDeclarationSyntax property:
						properties.Add (Member (property.Identifier.Text + " : " + property.Type, "property", "Syntax.Type", property, text, depth + 2));
						break;
					case MethodDeclarationSyntax method:
						methods.Add (Member (method.Identifier.Text + Parameters (method.ParameterList), "method", "Syntax.Method", method, text, depth + 2));
						break;
					case ConstructorDeclarationSyntax constructor:
						methods.Add (Member (constructor.Identifier.Text + Parameters (constructor.ParameterList), "method", "Syntax.Method", constructor, text, depth + 2));
						break;
					case FieldDeclarationSyntax field:
						foreach (var variable in field.Declaration.Variables)
							fields.Add (Member (variable.Identifier.Text + " : " + field.Declaration.Type, "field", "Accent.Base", variable, text, depth + 2));
						break;
					case EventFieldDeclarationSyntax eventField:
						foreach (var variable in eventField.Declaration.Variables)
							events.Add (Member (variable.Identifier.Text + " : " + eventField.Declaration.Type, "event", "State.Warning", variable, text, depth + 2));
						break;
					case EventDeclarationSyntax eventDeclaration:
						events.Add (Member (eventDeclaration.Identifier.Text + " : " + eventDeclaration.Type, "event", "State.Warning", eventDeclaration, text, depth + 2));
						break;
					case BaseTypeDeclarationSyntax nested:
						nestedTypes.Add (TypeItem (nested, text, depth + 2));
						break;
					}
				}
			} else if (type is EnumDeclarationSyntax enumeration) {
				foreach (var value in enumeration.Members)
					fields.Add (Member (value.Identifier.Text, "enum", "Syntax.Type", value, text, depth + 2));
			}
			var children = new List<OutlineItem> ();
			AddGroup (children, GettextCatalog.GetString ("Types"), nestedTypes);
			AddGroup (children, GettextCatalog.GetString ("Properties"), properties);
			AddGroup (children, GettextCatalog.GetString ("Commands"), commands);
			AddGroup (children, GettextCatalog.GetString ("Methods"), methods);
			AddGroup (children, GettextCatalog.GetString ("Events"), events);
			AddGroup (children, type is EnumDeclarationSyntax ? GettextCatalog.GetString ("Values") : GettextCatalog.GetString ("Fields"), fields);
			var (line, column) = Position (type, text);
			var icon = type switch {
				EnumDeclarationSyntax => "enum",
				StructDeclarationSyntax => "struct",
				_ => "type",
			};
			return new OutlineItem (type.Identifier.Text, icon, "Syntax.Type", line, column, depth, false, children);
		}

		static void AddGroup (List<OutlineItem> target, string title, List<OutlineItem> members)
		{
			if (members.Count > 0)
				target.Add (Group (title, members));
		}

		static OutlineItem Group (string title, IReadOnlyList<OutlineItem> members)
			=> new OutlineItem (title, "folder", "Text.Secondary", 0, 0, 1, true, members);

		static OutlineItem Member (string label, string icon, string color, Microsoft.CodeAnalysis.SyntaxNode node, Microsoft.CodeAnalysis.Text.SourceText text, int depth)
		{
			var (line, column) = Position (node, text);
			return new OutlineItem (label, icon, color, line, column, depth, false, Array.Empty<OutlineItem> ());
		}

		static (int Line, int Column) Position (Microsoft.CodeAnalysis.SyntaxNode node, Microsoft.CodeAnalysis.Text.SourceText text)
		{
			var position = text.Lines.GetLinePosition (node.SpanStart);
			return (position.Line + 1, position.Character + 1);
		}

		static string Parameters (ParameterListSyntax list)
			=> "(" + string.Join (", ", list.Parameters.Select (p => p.Type?.ToString () ?? p.Identifier.Text)) + ")";

		static bool IsCommand (TypeSyntax type) => type.ToString ().Contains ("Command", StringComparison.Ordinal);
	}
}
