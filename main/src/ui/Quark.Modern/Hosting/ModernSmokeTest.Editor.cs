//
// ModernSmokeTest.Editor.cs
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

#pragma warning disable CS0612, CS0618

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Commands;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using Quark.Modern.Editor;

namespace Quark.Modern.Hosting
{
	sealed partial class ModernSmokeTest
	{
		static async Task<string> CheckEditorAsync ()
		{
			var editor = IdeApp.Workbench.ActiveDocument?.GetContent<TextEditor> ();
			if (editor?.Implementation is not ModernTextEditorView view)
				return "the active document has no Modern text editor view";
			if (!await WaitForAnalysisAsync (editor))
				return "the Roslyn document of " + editor.FileName.FileName + " is missing";
			LoggingService.LogInfo ("Smoke test: editor has {0} characters, highlighting {1}", editor.Length, view.SyntaxHighlighting?.GetType ().Name ?? "none");
			var original = editor.Text;
			try {
				return await CheckLiveDiagnosticsAsync (editor, view, original)
					?? await CheckCompletionAsync (editor)
					?? await CheckImportCompletionAsync (editor, original)
					?? await CheckSignatureHelpAsync (editor, original)
					?? await CheckQuickInfoAsync (editor, view, original)
					?? await CheckRegionFoldingAsync (editor, original)
					?? await CheckReturnIndentationAsync (editor, view, original)
					?? CheckMoveLine (editor, original);
			} finally {
				CompletionWindowManager.HideWindow ();
				editor.Text = original;
			}
		}

		static async Task<string> CheckLiveDiagnosticsAsync (TextEditor editor, ModernTextEditorView view, string original)
		{
			const string Broken = "\nSystem.Console.WriteLinee ();\n";
			var start = editor.Length;
			editor.InsertText (start, Broken);
			try {
				var underlined = false;
				for (var i = 0; i < 300 && !underlined; i++) {
					await Task.Delay (100);
					underlined = editor.GetTextSegmentMarkersAt (start, Broken.Length).OfType<IGenericTextSegmentMarker> ().Any (marker => marker.Effect == TextSegmentMarkerEffect.WavedLine);
				}
				LoggingService.LogInfo ("Smoke test: a misspelled call is underlined without a build: {0}", underlined);
				if (!underlined)
					return "a misspelled call got no error marker while typing";
				var item = await view.ShowQuickInfoAsync (start + Broken.IndexOf ("WriteLinee", StringComparison.Ordinal) + 2);
				var message = item?.Item as string;
				view.HideQuickInfo ();
				LoggingService.LogInfo ("Smoke test: hovering the misspelled call shows \"{0}\"", message);
				return message?.Contains ("WriteLinee", StringComparison.Ordinal) == true ? null : "hovering an error marker does not show its message";
			} finally {
				editor.Text = original;
			}
		}

		static async Task<IReadOnlyList<string>> ShowCompletionAsync (TextEditor editor, string typed)
		{
			editor.InsertText (editor.Length, typed);
			editor.CaretOffset = editor.Length;
			await Task.Delay (300);
			IdeApp.CommandService.DispatchCommand (TextEditorCommands.ShowCompletionWindow, null, editor, CommandSource.Keybinding);
			IReadOnlyList<string> items = Array.Empty<string> ();
			for (var i = 0; i < 100; i++) {
				var list = ModernCompletionHost.Instance.LastCompletionView;
				if (CompletionWindowManager.IsVisible && list != null && (items = list.ItemTexts).Count > 0)
					break;
				await Task.Delay (100);
			}
			return items;
		}

		static async Task<string> CheckCompletionAsync (TextEditor editor)
		{
			var items = await ShowCompletionAsync (editor, "\nSystem.Console.");
			LoggingService.LogInfo ("Smoke test: completion shows {0} items", items.Count);
			CompletionWindowManager.HideWindow ();
			return items.Contains ("WriteLine") ? null : "completion after Console. does not offer WriteLine";
		}

		static async Task<string> CheckImportCompletionAsync (TextEditor editor, string original)
		{
			editor.Text = original;
			var imports = IdeApp.Preferences.AddImportedItemsToCompletionList;
			var wasOn = imports.Value;
			imports.Value = true;
			try {
				var items = await ShowCompletionAsync (editor, "\nvar builder = new StringBuild");
				var offered = items.Contains ("StringBuilder");
				if (offered)
					CompletionWindowManager.PreProcessKeyEvent (KeyDescriptor.Create (SpecialKey.Return, '\n', ModifierKeys.None, null));
				for (var i = 0; i < 50 && offered && !editor.Text.Contains ("using System.Text;", StringComparison.Ordinal); i++)
					await Task.Delay (100);
				var imported = editor.Text.Contains ("using System.Text;", StringComparison.Ordinal);
				LoggingService.LogInfo ("Smoke test: completion of an unimported type offers StringBuilder: {0}, adds the using: {1}", offered, imported);
				return offered && imported ? null : "completion of StringBuilder did not add using System.Text";
			} finally {
				CompletionWindowManager.HideWindow ();
				imports.Value = wasOn;
			}
		}

		static async Task<string> CheckSignatureHelpAsync (TextEditor editor, string original)
		{
			editor.Text = original;
			editor.InsertText (editor.Length, "\nSystem.Console.WriteLine (");
			editor.CaretOffset = editor.Length;
			await Task.Delay (300);
			IdeApp.CommandService.DispatchCommand (TextEditorCommands.ShowParameterCompletionWindow, null, editor, CommandSource.Keybinding);
			var shown = false;
			for (var i = 0; i < 100 && !(shown = ModernCompletionHost.Instance.LastParameterView?.Visible == true); i++)
				await Task.Delay (100);
			LoggingService.LogInfo ("Smoke test: signature help after WriteLine ( is shown: {0}", shown);
			editor.Text = original;
			return shown ? null : "signature help did not open after WriteLine (";
		}

		static async Task<string> CheckQuickInfoAsync (TextEditor editor, ModernTextEditorView view, string original)
		{
			editor.Text = original;
			var offset = original.IndexOf ("WriteLine", StringComparison.Ordinal);
			if (offset < 0)
				return "the file does not call WriteLine";
			var item = await view.ShowQuickInfoAsync (offset + 2);
			var sections = view.QuickInfoContent?.Sections.Count ?? 0;
			LoggingService.LogInfo ("Smoke test: quick info of WriteLine shows {0} sections", sections);
			view.HideQuickInfo ();
			return item != null && sections > 0 ? null : "quick info of WriteLine shows nothing";
		}

		static async Task<string> CheckRegionFoldingAsync (TextEditor editor, string original)
		{
			editor.Text = original + "\n#region Smoke region\nSystem.Console.WriteLine (1);\n#endregion\n";
			IFoldSegment region = null;
			for (var i = 0; i < 100 && (region = RegionFolding (editor)) == null; i++)
				await Task.Delay (100);
			LoggingService.LogInfo ("Smoke test: #region folds as \"{0}\"", region?.CollapsedText);
			if (region == null)
				return "#region did not fold";
			region.IsCollapsed = true;
			var collapsed = RegionFolding (editor)?.IsCollapsed == true;
			region.IsCollapsed = false;
			editor.Text = original;
			return collapsed ? null : "#region did not collapse";
		}

		static IFoldSegment RegionFolding (TextEditor editor)
			=> editor.GetFoldingsIn (new MonoDevelop.Core.Text.TextSegment (0, editor.Length)).FirstOrDefault (f => f.CollapsedText?.Contains ("Smoke region", StringComparison.Ordinal) == true);

		static async Task<string> CheckReturnIndentationAsync (TextEditor editor, ModernTextEditorView view, string original)
		{
			editor.Text = original + "\nclass SmokeIndent\n{\n\tvoid M ()\n\t{";
			for (var i = 0; i < 100 && view.IndentationTracker == null; i++)
				await Task.Delay (100);
			editor.CaretOffset = editor.Length;
			view.Surface.TextArea.RaiseEvent (new Avalonia.Input.KeyEventArgs {
				RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent,
				Route = Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble,
				Key = Avalonia.Input.Key.Return,
				Source = view.Surface.TextArea,
			});
			await Task.Delay (300);
			var line = editor.GetLine (editor.CaretLine);
			var indentation = editor.GetLineIndent (line);
			var deeper = editor.CaretLine == editor.LineCount && indentation.Length > 1 && editor.CaretOffset == line.EndOffset;
			LoggingService.LogInfo ("Smoke test: Return after a C# block opener indents to \"{0}\": {1}", indentation.Replace ("\t", "\\t", StringComparison.Ordinal), deeper);
			editor.Text = original;
			return deeper ? null : "Return after a C# block opener did not indent the new line";
		}

		static string CheckMoveLine (TextEditor editor, string original)
		{
			editor.Text = "first ();\nsecond ();\n" + original;
			editor.SetCaretLocation (1, 1);
			IdeApp.CommandService.DispatchCommand (TextEditorCommands.MoveBlockDown, null, editor, CommandSource.Keybinding);
			var moved = editor.Text.StartsWith ("second ();\nfirst ();\n", StringComparison.Ordinal);
			LoggingService.LogInfo ("Smoke test: move line down swaps the first two lines: {0}", moved);
			editor.Text = original;
			return moved ? null : "move line down did not move the line";
		}

		static async Task<bool> WaitForAnalysisAsync (TextEditor editor)
		{
			for (var i = 0; i < 150; i++) {
				if (editor.DocumentContext?.AnalysisDocument != null && editor.DocumentContext.ParsedDocument != null)
					return true;
				await Task.Delay (100);
			}
			return false;
		}
	}
}
