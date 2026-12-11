//
// ModernTextEditorView.EditModes.cs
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
using System.Linq;
using Avalonia.Input;
using AvaloniaEdit.Rendering;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.CodeTemplates;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView : ICodeTemplateHandler
	{
		TextLinkMode textLinkMode;
		InsertionMode insertionMode;
		TextLinkRenderer textLinkRenderer;
		InsertionCursorRenderer insertionRenderer;

		internal TextLinkMode CurrentTextLinkMode => textLinkMode;

		internal InsertionMode CurrentInsertionMode => insertionMode;

		public EditMode EditMode => insertionMode != null ? EditMode.CursorInsertion : textLinkMode != null ? EditMode.TextLink : EditMode.Edit;

		void InitializeEditModes ()
		{
			var colors = new MarkerColors (() => colorizer.ColorTheme);
			textLinkRenderer = new TextLinkRenderer (this, colors);
			insertionRenderer = new InsertionCursorRenderer (this, colors);
			surface.TextArea.TextView.BackgroundRenderers.Add (textLinkRenderer);
			surface.TextArea.TextView.BackgroundRenderers.Add (insertionRenderer);
		}

		void DisposeEditModes ()
		{
			insertionMode?.Exit (false, notify: false);
			textLinkMode?.Exit (false, notify: false);
			surface.TextArea.TextView.BackgroundRenderers.Remove (textLinkRenderer);
			surface.TextArea.TextView.BackgroundRenderers.Remove (insertionRenderer);
		}

		public void StartTextLinkMode (TextLinkModeOptions textLinkModeOptions)
		{
			ArgumentNullException.ThrowIfNull (textLinkModeOptions);
			if (textLinkMode != null)
				return;
			textLinkMode = TextLinkMode.Start (this, textLinkModeOptions, ownsUndoGroup: !document.IsInAtomicUndo, restoresCaret: false);
		}

		public void InsertTemplate (CodeTemplate template, TextEditor editor, DocumentContext context)
		{
			ArgumentNullException.ThrowIfNull (template);
			ArgumentNullException.ThrowIfNull (editor);
			CodeTemplate.TemplateResult result;
			using (editor.OpenUndoGroup ())
				result = template.InsertTemplateContents (editor, context);
			if (textLinkMode != null || result.TextLinks.Count == 0)
				return;
			var links = result.TextLinks.Select (link => Shift (link, result.InsertPosition)).ToList ();
			textLinkMode = TextLinkMode.Start (this, new TextLinkModeOptions (links), ownsUndoGroup: !document.IsInAtomicUndo, restoresCaret: true);
		}

		static TextLink Shift (TextLink link, int offset) => new TextLink (link.Name) {
			Links = link.Links.Select (segment => (ISegment)new TextSegment (segment.Offset + offset, segment.Length)).ToList (),
			IsEditable = link.IsEditable,
			IsIdentifier = link.IsIdentifier,
			Tooltip = link.Tooltip,
			Values = link.Values,
			GetStringFunc = link.GetStringFunc,
		};

		public void StartInsertionMode (InsertionModeOptions insertionModeOptions)
		{
			ArgumentNullException.ThrowIfNull (insertionModeOptions);
			insertionMode?.Exit (false);
			insertionMode = InsertionMode.Start (this, insertionModeOptions);
			if (insertionMode == null)
				return;
			surface.TextArea.Caret.Hide ();
			overlays.Children.Add (insertionMode.HelpPanel);
			ShowInsertionPoint (insertionMode.Current);
		}

		internal void OnTextLinkModeExited (TextLinkMode mode)
		{
			if (textLinkMode != mode)
				return;
			textLinkMode = null;
			RedrawTextLinks ();
		}

		internal void OnInsertionModeExited (InsertionMode mode)
		{
			if (insertionMode != mode)
				return;
			insertionMode = null;
			overlays.Children.Remove (mode.HelpPanel);
			surface.TextArea.Caret.Show ();
			surface.TextArea.TextView.InvalidateLayer (KnownLayer.Caret);
		}

		internal void RedrawTextLinks () => surface.TextArea.TextView.InvalidateLayer (KnownLayer.Selection);

		internal void ShowInsertionPoint (InsertionPoint point)
		{
			var line = Math.Clamp (point.Location.Line, 1, surface.Document.LineCount);
			surface.ScrollTo (line, 1);
			surface.TextArea.TextView.InvalidateLayer (KnownLayer.Caret);
		}

		bool HandleInsertionModeKey (KeyEventArgs e)
		{
			if (insertionMode == null)
				return false;
			insertionMode.HandleKey (e.Key);
			e.Handled = true;
			return true;
		}

		bool HandleTextLinkModeKey (SpecialKey special, KeyModifiers modifiers)
			=> textLinkMode != null && textLinkMode.HandleKey (special, modifiers.HasFlag (KeyModifiers.Control), modifiers.HasFlag (KeyModifiers.Shift));

		bool TextLinkModeSwallows (char c) => textLinkMode != null && textLinkMode.SwallowsCharacter (c);

		void LeaveEditModesForUndo () => textLinkMode?.Exit (true, notify: true);
	}
}
