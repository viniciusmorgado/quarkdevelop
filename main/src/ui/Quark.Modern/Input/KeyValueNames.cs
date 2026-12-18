//
// KeyValueNames.cs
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
using Avalonia.Input;
using MonoDevelop.Components;
using MonoDevelop.Components.Commands;
using KeyModifiers = MonoDevelop.Components.KeyModifiers;

namespace Quark.Modern.Input
{
	static class KeyValueNames
	{
		static readonly Dictionary<string, uint> valuesByName = new Dictionary<string, uint> (StringComparer.Ordinal);
		static readonly Dictionary<uint, string> namesByValue = new Dictionary<uint, string> ();
		static readonly Dictionary<Key, uint> valuesByKey = new Dictionary<Key, uint> ();

		static KeyValueNames ()
		{
			var punctuation = new (string Name, char Character)[] {
				("space", ' '), ("exclam", '!'), ("quotedbl", '"'), ("numbersign", '#'), ("dollar", '$'), ("percent", '%'),
				("ampersand", '&'), ("apostrophe", '\''), ("parenleft", '('), ("parenright", ')'), ("asterisk", '*'),
				("plus", '+'), ("comma", ','), ("minus", '-'), ("period", '.'), ("slash", '/'), ("colon", ':'),
				("semicolon", ';'), ("less", '<'), ("equal", '='), ("greater", '>'), ("question", '?'), ("at", '@'),
				("bracketleft", '['), ("backslash", '\\'), ("bracketright", ']'), ("asciicircum", '^'),
				("underscore", '_'), ("grave", '`'), ("braceleft", '{'), ("bar", '|'), ("braceright", '}'), ("asciitilde", '~'),
			};
			foreach (var (name, character) in punctuation)
				Add (name, character);
			for (var c = '0'; c <= '9'; c++) {
				Add (c.ToString (), c);
				Add ("Key_" + c, c, false);
			}
			for (var c = 'a'; c <= 'z'; c++) {
				Add (c.ToString (), c);
				Add (char.ToUpperInvariant (c).ToString (), char.ToUpperInvariant (c));
			}
			var special = new (string Name, uint Value)[] {
				("BackSpace", 0xff08), ("Tab", 0xff09), ("ISO_Left_Tab", 0xfe20), ("Clear", 0xff0b), ("Return", 0xff0d),
				("Pause", 0xff13), ("Scroll_Lock", 0xff14), ("Escape", 0xff1b), ("Home", 0xff50), ("Left", 0xff51),
				("Up", 0xff52), ("Right", 0xff53), ("Down", 0xff54), ("Page_Up", 0xff55), ("Page_Down", 0xff56),
				("End", 0xff57), ("Print", 0xff61), ("Insert", 0xff63), ("Menu", 0xff67), ("Num_Lock", 0xff7f),
				("KP_Enter", 0xff8d), ("KP_Multiply", 0xffaa), ("KP_Add", 0xffab), ("KP_Subtract", 0xffad),
				("KP_Decimal", 0xffae), ("KP_Divide", 0xffaf), ("Shift_L", 0xffe1), ("Shift_R", 0xffe2),
				("Control_L", 0xffe3), ("Control_R", 0xffe4), ("Caps_Lock", 0xffe5), ("Meta_L", 0xffe7), ("Meta_R", 0xffe8),
				("Alt_L", 0xffe9), ("Alt_R", 0xffea), ("Super_L", 0xffeb), ("Super_R", 0xffec), ("Delete", 0xffff),
			};
			foreach (var (name, value) in special)
				Add (name, value);
			Add ("Prior", 0xff55, false);
			Add ("Next", 0xff56, false);
			for (uint i = 0; i <= 9; i++)
				Add ("KP_" + i, 0xffb0 + i);
			for (uint i = 1; i <= 35; i++)
				Add ("F" + i, 0xffbe + i - 1);

			for (var key = Key.A; key <= Key.Z; key++)
				valuesByKey[key] = (uint)('a' + (key - Key.A));
			for (var key = Key.D0; key <= Key.D9; key++)
				valuesByKey[key] = (uint)('0' + (key - Key.D0));
			for (var key = Key.NumPad0; key <= Key.NumPad9; key++)
				valuesByKey[key] = 0xffb0 + (uint)(key - Key.NumPad0);
			for (var key = Key.F1; key <= Key.F24; key++)
				valuesByKey[key] = 0xffbe + (uint)(key - Key.F1);
			var keys = new (Key Key, string Name)[] {
				(Key.Back, "BackSpace"), (Key.Tab, "Tab"), (Key.Clear, "Clear"), (Key.Enter, "Return"), (Key.Pause, "Pause"),
				(Key.Scroll, "Scroll_Lock"), (Key.Escape, "Escape"), (Key.Home, "Home"), (Key.Left, "Left"), (Key.Up, "Up"),
				(Key.Right, "Right"), (Key.Down, "Down"), (Key.PageUp, "Page_Up"), (Key.PageDown, "Page_Down"), (Key.End, "End"),
				(Key.PrintScreen, "Print"), (Key.Insert, "Insert"), (Key.Apps, "Menu"), (Key.NumLock, "Num_Lock"),
				(Key.Multiply, "KP_Multiply"), (Key.Add, "KP_Add"), (Key.Subtract, "KP_Subtract"), (Key.Decimal, "KP_Decimal"),
				(Key.Divide, "KP_Divide"), (Key.LeftShift, "Shift_L"), (Key.RightShift, "Shift_R"), (Key.LeftCtrl, "Control_L"),
				(Key.RightCtrl, "Control_R"), (Key.CapsLock, "Caps_Lock"), (Key.LeftAlt, "Alt_L"), (Key.RightAlt, "Alt_R"),
				(Key.LWin, "Super_L"), (Key.RWin, "Super_R"), (Key.Delete, "Delete"), (Key.Space, "space"),
				(Key.OemPlus, "equal"), (Key.OemMinus, "minus"), (Key.OemComma, "comma"), (Key.OemPeriod, "period"),
				(Key.OemQuestion, "slash"), (Key.OemSemicolon, "semicolon"), (Key.OemQuotes, "apostrophe"),
				(Key.OemOpenBrackets, "bracketleft"), (Key.OemCloseBrackets, "bracketright"), (Key.OemPipe, "backslash"),
				(Key.OemTilde, "grave"), (Key.OemBackslash, "backslash"),
			};
			foreach (var (key, name) in keys)
				valuesByKey[key] = valuesByName[name];
		}

		static void Add (string name, uint value, bool canonical = true)
		{
			valuesByName[name] = value;
			if (canonical || !namesByValue.ContainsKey (value))
				namesByValue.TryAdd (value, name);
		}

		public static uint FromName (string name) => name != null && valuesByName.TryGetValue (name, out var value) ? value : 0;

		public static bool TryParse (string name, out uint value) => valuesByName.TryGetValue (name ?? "", out value);

		public static string GetName (uint value) => namesByValue.TryGetValue (value, out var name) ? name : "0x" + value.ToString ("x", System.Globalization.CultureInfo.InvariantCulture);

		public static uint ToUnicode (uint value)
		{
			if (value >= 0x20 && value <= 0x7e)
				return value;
			if (value >= 0xffb0 && value <= 0xffb9)
				return '0' + (value - 0xffb0);
			return value switch {
				0xffaa => '*',
				0xffab => '+',
				0xffad => '-',
				0xffae => '.',
				0xffaf => '/',
				_ => 0,
			};
		}

		public static uint FromKey (Key key) => valuesByKey.TryGetValue (key, out var value) ? value : 0;

		public static uint FromSymbol (string symbol)
		{
			if (string.IsNullOrEmpty (symbol) || symbol.Length != 1)
				return 0;
			var c = symbol[0];
			return c >= 0x20 && c <= 0x7e ? c : 0u;
		}

		public static KeyModifiers ToModifiers (Avalonia.Input.KeyModifiers modifiers)
		{
			var result = KeyModifiers.None;
			if (modifiers.HasFlag (Avalonia.Input.KeyModifiers.Shift))
				result |= KeyModifiers.ShiftMask;
			if (modifiers.HasFlag (Avalonia.Input.KeyModifiers.Control))
				result |= KeyModifiers.ControlMask;
			if (modifiers.HasFlag (Avalonia.Input.KeyModifiers.Alt))
				result |= KeyModifiers.Mod1Mask;
			if (modifiers.HasFlag (Avalonia.Input.KeyModifiers.Meta))
				result |= KeyModifiers.SuperMask;
			return result;
		}

		public static KeyboardShortcut[] Shortcuts (Key key, string symbol, Avalonia.Input.KeyModifiers modifiers, out bool complete)
		{
			var value = FromKey (key);
			var mask = ToModifiers (modifiers);
			complete = !KeyBindingManager.KeyIsModifier (value);
			var shortcuts = new List<KeyboardShortcut> { new KeyboardShortcut (value, mask) };
			var symbolValue = FromSymbol (symbol);
			if (complete && symbolValue != 0 && symbolValue != value && !char.IsLetter ((char)symbolValue))
				shortcuts.Add (new KeyboardShortcut (symbolValue, mask & ~KeyModifiers.ShiftMask));
			return shortcuts.ToArray ();
		}
	}
}
