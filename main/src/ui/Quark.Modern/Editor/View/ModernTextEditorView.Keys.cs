//
// ModernTextEditorView.Keys.cs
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
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using EditorModifierKeys = MonoDevelop.Ide.Editor.Extension.ModifierKeys;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView
	{
		readonly Stack<EditSession> editSessions = new Stack<EditSession> ();
		SelectionSurroundingProvider surroundingProvider;
		TextPasteHandler pasteHandler;
		bool performingTextInput;
		KeyModifiers lastModifiers;

		public EditSession CurrentSession => editSessions.Count > 0 ? editSessions.Peek () : null;

		public void StartSession (EditSession session)
		{
			ArgumentNullException.ThrowIfNull (session);
			editSessions.Push (session);
			session.SessionStarted ();
		}

		public void EndSession ()
		{
			if (editSessions.Count == 0)
				throw new InvalidOperationException ("No edit session was started.");
			editSessions.Pop ().Dispose ();
		}

		public void SetSelectionSurroundingProvider (SelectionSurroundingProvider surroundingProvider) => this.surroundingProvider = surroundingProvider;

		public void SetTextPasteHandler (TextPasteHandler textPasteHandler) => pasteHandler = textPasteHandler;

		void InitializeKeys ()
		{
			surface.TextArea.AddHandler (InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
			surface.TextArea.AddHandler (InputElement.TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
		}

		void DisposeKeys ()
		{
			surface.TextArea.RemoveHandler (InputElement.KeyDownEvent, OnKeyDown);
			surface.TextArea.RemoveHandler (InputElement.TextInputEvent, OnTextInput);
			while (editSessions.Count > 0)
				editSessions.Pop ().Dispose ();
		}

		void OnKeyDown (object sender, KeyEventArgs e)
		{
			lastModifiers = e.KeyModifiers;
			if (HandleInsertionModeKey (e))
				return;
			var special = SpecialKeyFor (e.Key);
			if (special == SpecialKey.None || e.Handled)
				return;
			var descriptor = KeyDescriptor.Create (special, CharFor (special), ModifiersFor (e.KeyModifiers), e.Key);
			var session = CurrentSession;
			if (session != null && BeforeSession (session, special, '\0')) {
				e.Handled = true;
				return;
			}
			var group = OpenKeyGroup ();
			bool runDefault;
			try {
				runDefault = RunExtensionChain (descriptor);
			} catch {
				group?.Dispose ();
				throw;
			}
			if (!runDefault || HandleTextLinkModeKey (special, e.KeyModifiers) || RunEditingDefault (special, e.KeyModifiers)) {
				e.Handled = true;
				group?.Dispose ();
				if (runDefault && session != null && CurrentSession == session)
					AfterSession (session, special, '\0');
				return;
			}
			Dispatcher.UIThread.Post (() => {
				group?.Dispose ();
				if (session != null && CurrentSession == session)
					AfterSession (session, special, '\0');
			}, DispatcherPriority.Input);
		}

		void OnTextInput (object sender, TextInputEventArgs e)
		{
			if (performingTextInput || string.IsNullOrEmpty (e.Text))
				return;
			e.Handled = true;
			if (document.IsReadOnly || insertionMode != null)
				return;
			var modifiers = ModifiersFor (lastModifiers);
			foreach (var c in e.Text)
				TypeCharacter (c, modifiers);
		}

		void TypeCharacter (char c, EditorModifierKeys modifiers)
		{
			if (TextLinkModeSwallows (c) || WrapSelection (c))
				return;
			var descriptor = KeyDescriptor.Create (c == ' ' ? SpecialKey.Space : SpecialKey.None, c, modifiers, c);
			var session = CurrentSession;
			if (session != null && BeforeSession (session, SpecialKey.None, c))
				return;
			using (OpenKeyGroup ()) {
				if (RunExtensionChain (descriptor))
					InsertTyped (c.ToString ());
			}
			if (session != null && CurrentSession == session)
				AfterSession (session, SpecialKey.None, c);
		}

		bool RunEditingDefault (SpecialKey special, KeyModifiers modifiers)
		{
			if (actions == null || document.IsReadOnly || (modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
				return false;
			var shift = modifiers.HasFlag (KeyModifiers.Shift);
			switch (special) {
			case SpecialKey.Return:
				actions.InsertNewLine ();
				return true;
			case SpecialKey.BackSpace when !shift:
				actions.Backspace ();
				return true;
			case SpecialKey.Delete when !shift:
				actions.Delete ();
				return true;
			case SpecialKey.Tab:
				if (shift)
					actions.Unindent ();
				else
					actions.Indent ();
				return true;
			default:
				return false;
			}
		}

		void InsertTyped (string text)
		{
			if (actions != null)
				actions.InsertText (text);
			else
				PerformTextInput (text);
		}

		internal void PerformTextInput (string text)
		{
			performingTextInput = true;
			try {
				surface.TextArea.PerformTextInput (text);
			} finally {
				performingTextInput = false;
			}
		}

		bool WrapSelection (char c)
		{
			if (surroundingProvider == null || !IsSomethingSelected || options?.EnableSelectionWrappingKeys != true)
				return false;
			if (!surroundingProvider.GetSelectionSurroundings (c, out var start, out var end))
				return false;
			var range = SelectionRange;
			using (OpenUndoGroup ()) {
				var selected = document.GetTextAt (range.Offset, range.Length);
				document.ReplaceText (range.Offset, range.Length, start + selected + end);
				SetSelection (range.Offset + start.Length, range.Offset + start.Length + selected.Length);
				surroundingProvider.HandleSpecialSelectionKey (c);
			}
			return true;
		}

		bool RunExtensionChain (KeyDescriptor descriptor)
		{
			if (EditorExtension == null)
				return true;
			try {
				return EditorExtension.KeyPress (descriptor);
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Error in text editor extension chain", ex);
				return false;
			}
		}

		IDisposable OpenKeyGroup () => options?.GenerateFormattingUndoStep == false ? OpenUndoGroup () : null;

		static bool BeforeSession (EditSession session, SpecialKey special, char c)
		{
			var handled = false;
			switch (special) {
			case SpecialKey.Return:
				session.BeforeReturn (out handled);
				break;
			case SpecialKey.BackSpace:
				session.BeforeBackspace (out handled);
				break;
			case SpecialKey.Delete:
				session.BeforeDelete (out handled);
				break;
			case SpecialKey.None:
			case SpecialKey.Space:
				session.BeforeType (c, out handled);
				break;
			}
			return handled;
		}

		static void AfterSession (EditSession session, SpecialKey special, char c)
		{
			switch (special) {
			case SpecialKey.Return:
				session.AfterReturn ();
				break;
			case SpecialKey.BackSpace:
				session.AfterBackspace ();
				break;
			case SpecialKey.Delete:
				session.AfterDelete ();
				break;
			case SpecialKey.None:
			case SpecialKey.Space:
				session.AfterType (c);
				break;
			}
		}

		static SpecialKey SpecialKeyFor (Key key) => key switch {
			Key.Back => SpecialKey.BackSpace,
			Key.Tab => SpecialKey.Tab,
			Key.Return => SpecialKey.Return,
			Key.Escape => SpecialKey.Escape,
			Key.PageUp => SpecialKey.PageUp,
			Key.PageDown => SpecialKey.PageDown,
			Key.End => SpecialKey.End,
			Key.Home => SpecialKey.Home,
			Key.Left => SpecialKey.Left,
			Key.Up => SpecialKey.Up,
			Key.Right => SpecialKey.Right,
			Key.Down => SpecialKey.Down,
			Key.Delete => SpecialKey.Delete,
			_ => SpecialKey.None,
		};

		internal static KeyDescriptor DescriptorFor (KeyEventArgs e)
		{
			var special = SpecialKeyFor (e.Key);
			return KeyDescriptor.Create (special, CharFor (special), ModifiersFor (e.KeyModifiers), e.Key);
		}

		static char CharFor (SpecialKey key) => key switch {
			SpecialKey.Tab => '\t',
			SpecialKey.Return => '\n',
			_ => '\0',
		};

		static EditorModifierKeys ModifiersFor (KeyModifiers modifiers)
		{
			var result = EditorModifierKeys.None;
			if (modifiers.HasFlag (KeyModifiers.Shift))
				result |= EditorModifierKeys.Shift;
			if (modifiers.HasFlag (KeyModifiers.Control))
				result |= EditorModifierKeys.Control;
			if (modifiers.HasFlag (KeyModifiers.Alt))
				result |= EditorModifierKeys.Alt;
			if (modifiers.HasFlag (KeyModifiers.Meta))
				result |= EditorModifierKeys.Command;
			return result;
		}

		async Task PasteAsync ()
		{
			var clipboard = TopLevel.GetTopLevel (surface)?.Clipboard;
			if (clipboard == null || document.IsReadOnly)
				return;
			var text = await clipboard.TryGetTextAsync ();
			if (string.IsNullOrEmpty (text))
				return;
			var offset = IsSomethingSelected ? SelectionRange.Offset : CaretOffset;
			if (pasteHandler != null) {
				try {
					text = pasteHandler.FormatPlainText (offset, text, null) ?? text;
				} catch (Exception ex) {
					LoggingService.LogInternalError ("The paste handler failed", ex);
				}
			}
			using (OpenUndoGroup ()) {
				if (IsSomethingSelected) {
					var range = SelectionRange;
					document.ReplaceText (range.Offset, range.Length, text);
				} else {
					document.InsertText (offset, text);
				}
				ClearSelection ();
				CaretOffset = offset + text.Length;
			}
			if (pasteHandler != null)
				await pasteHandler.PostFomatPastedText (offset, text.Length);
		}
	}
}
