//
// KeyBindingEquivalenceTests.cs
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
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.Commands;
using Quark.Gtk.Components.Commands;
using MonoDevelop.Ide.Presentation;
using NUnit.Framework;

namespace Quark.Gtk.Tests
{
	[TestFixture]
	public class KeyBindingEquivalenceTests
	{
		[OneTimeSetUp]
		public void RegisterKeyboardHost ()
		{
			NativeKeyboard.Initialize (GtkKeyboardHost.Instance);
		}

		[Test]
		public void KeyModifiersMatchGdkModifierType ()
		{
			var gdk = Enum.GetValues<Gdk.ModifierType> ().Select (m => ((int)m, m.ToString ()));
			var neutral = Enum.GetValues<KeyModifiers> ().Select (m => ((int)m, m.ToString ()));
			Assert.That (neutral, Is.EqualTo (gdk));
			Assert.That (typeof (KeyModifiers).IsDefined (typeof (FlagsAttribute), false), Is.True);
		}

		static readonly Dictionary<string, Gdk.Key> keyValueNames = new Dictionary<string, Gdk.Key> {
			{ "Space", Gdk.Key.space },
			{ "BackSpace", Gdk.Key.BackSpace },
			{ "Tab", Gdk.Key.Tab },
			{ "Clear", Gdk.Key.Clear },
			{ "Return", Gdk.Key.Return },
			{ "Escape", Gdk.Key.Escape },
			{ "Home", Gdk.Key.Home },
			{ "Left", Gdk.Key.Left },
			{ "Up", Gdk.Key.Up },
			{ "Right", Gdk.Key.Right },
			{ "Down", Gdk.Key.Down },
			{ "PageUp", Gdk.Key.Page_Up },
			{ "PageDown", Gdk.Key.Page_Down },
			{ "End", Gdk.Key.End },
			{ "NumLock", Gdk.Key.Num_Lock },
			{ "L1", Gdk.Key.L1 },
			{ "L2", Gdk.Key.L2 },
			{ "ShiftLeft", Gdk.Key.Shift_L },
			{ "ShiftRight", Gdk.Key.Shift_R },
			{ "ControlLeft", Gdk.Key.Control_L },
			{ "ControlRight", Gdk.Key.Control_R },
			{ "CapsLock", Gdk.Key.Caps_Lock },
			{ "MetaLeft", Gdk.Key.Meta_L },
			{ "MetaRight", Gdk.Key.Meta_R },
			{ "AltLeft", Gdk.Key.Alt_L },
			{ "AltRight", Gdk.Key.Alt_R },
			{ "SuperLeft", Gdk.Key.Super_L },
			{ "SuperRight", Gdk.Key.Super_R },
			{ "Delete", Gdk.Key.Delete },
		};

		[Test]
		public void KeyValuesMatchGdkKeys ()
		{
			var fields = typeof (KeyValues).GetFields (System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
			Assert.That (fields.Select (f => f.Name), Is.EquivalentTo (keyValueNames.Keys));
			foreach (var field in fields)
				Assert.That ((uint)field.GetValue (null), Is.EqualTo ((uint)keyValueNames[field.Name]), field.Name);
		}

		static readonly string[] modifierPrefixes = {
			"", "Control+", "Ctrl+", "Alt+", "Shift+", "Meta+", "Super+", "Control+Shift+",
			"Alt+Shift+", "Shift+Control+", "Control+Alt+Shift+Meta+Super+", "Hyper+"
		};

		static IEnumerable<string> KeyTokens ()
		{
			foreach (var name in Enum.GetNames<Gdk.Key> ())
				yield return name;
			for (char c = ' '; c < 0x7f; c++)
				yield return c.ToString ();
			yield return "Space";
			yield return "Page_Down";
			yield return "Page_Up";
			yield return "Foo";
			yield return "0x41";
			yield return "0xffbe";
			yield return "é";
			yield return "";
		}

		static IEnumerable<string> Bindings ()
		{
			var tokens = KeyTokens ().ToList ();
			foreach (var prefix in modifierPrefixes)
				foreach (var token in tokens)
					yield return prefix + token;
			foreach (var token in tokens.Where ((t, i) => i % 7 == 0)) {
				yield return "Control+X|" + token;
				yield return "Control+X|Shift+" + token;
				yield return "Alt+Shift+M|Control+" + token;
				yield return "Control|" + token;
				yield return "Alt|Shift|" + token;
				yield return token + "|" + token;
			}
			yield return null;
			yield return "|";
			yield return "+";
			yield return "Control+";
			yield return "Control||";
			yield return "Alt|+";
			yield return "Control+X|";
			yield return "|A";
			yield return "Control|";
			yield return "Shift|Control";
			yield return "Control+X|Control+Y|Control+Z";
		}

		[Test]
		public void BindingStringsMatchGdkImplementation ()
		{
			foreach (var binding in Bindings ()) {
				Assert.That (KeyBindingManager.CanonicalizeBinding (binding), Is.EqualTo (GdkKeyBindingOracle.CanonicalizeBinding (binding)), binding);
				foreach (var concise in new[] { false, true }) {
					Assert.That (KeyBindingManager.BindingToDisplayLabel (binding, concise), Is.EqualTo (GdkKeyBindingOracle.BindingToDisplayLabel (binding, concise)), binding);
					Assert.That (KeyBindingManager.BindingToDisplayLabel (binding, concise, true), Is.EqualTo (GdkKeyBindingOracle.BindingToDisplayLabel (binding, concise, true)), binding);
				}

				var parsed = KeyBindingManager.BindingToKeys (binding, out uint chordKey, out KeyModifiers chordModifier, out uint key, out KeyModifiers modifier);
				var expectedParsed = GdkKeyBindingOracle.BindingToKeys (binding, out uint expectedChordKey, out Gdk.ModifierType expectedChordModifier, out uint expectedKey, out Gdk.ModifierType expectedModifier);
				Assert.That ((parsed, chordKey, (int)chordModifier, key, (int)modifier), Is.EqualTo ((expectedParsed, expectedChordKey, (int)expectedChordModifier, expectedKey, (int)expectedModifier)), binding);

				var accelParsed = KeyBindingManager.AccelToKey (binding, out uint accelKey, out KeyModifiers accelModifier);
				var expectedAccelParsed = GdkKeyBindingOracle.AccelToKey (binding, out uint expectedAccelKey, out Gdk.ModifierType expectedAccelModifier);
				Assert.That ((accelParsed, accelKey, (int)accelModifier), Is.EqualTo ((expectedAccelParsed, expectedAccelKey, (int)expectedAccelModifier)), binding);

				if (KeyBinding.TryParse (binding, out var keyBinding)) {
					Assert.That (keyBinding.ToString (), Is.EqualTo (OracleBindingLabel (expectedChordKey, expectedChordModifier, expectedKey, expectedModifier)), binding);
					foreach (var concise in new[] { false, true })
						Assert.That (KeyBindingManager.BindingToDisplayLabel (keyBinding, concise), Is.EqualTo (OracleDisplayLabel (expectedChordKey, expectedChordModifier, expectedKey, expectedModifier, concise)), binding);
				}
			}
		}

		static readonly Gdk.ModifierType[] modifierSets = {
			Gdk.ModifierType.None,
			Gdk.ModifierType.ControlMask,
			Gdk.ModifierType.ShiftMask | Gdk.ModifierType.Mod1Mask,
			Gdk.ModifierType.SuperMask | Gdk.ModifierType.MetaMask,
			Gdk.ModifierType.ControlMask | Gdk.ModifierType.ShiftMask | Gdk.ModifierType.Mod1Mask | Gdk.ModifierType.SuperMask | Gdk.ModifierType.MetaMask,
			Gdk.ModifierType.LockMask | Gdk.ModifierType.HyperMask,
		};

		static IEnumerable<uint> KeyValuesToLabel ()
		{
			for (uint key = 0; key < 0x180; key++)
				yield return key;
			foreach (var key in Enum.GetValues<Gdk.Key> ())
				yield return (uint)key;
			yield return 0x1000041;
			yield return 0xffffff;
		}

		[Test]
		public void ShortcutLabelsMatchGdkImplementation ()
		{
			foreach (var key in KeyValuesToLabel ()) {
				foreach (var modifier in modifierSets) {
					var shortcut = new KeyboardShortcut (key, (KeyModifiers)modifier);
					var binding = new KeyBinding (shortcut);
					var message = key + " " + modifier;
					Assert.That (binding.ToString (), Is.EqualTo (OracleBindingLabel (0, 0, key, modifier)), message);
					Assert.That (KeyBindingManager.BindingToDisplayLabel (binding, false), Is.EqualTo (OracleDisplayLabel (0, 0, key, modifier, false)), message);
					Assert.That (KeyBindingManager.BindingToDisplayLabel (binding, true), Is.EqualTo (OracleDisplayLabel (0, 0, key, modifier, true)), message);
					var chorded = new KeyBinding (new KeyboardShortcut (key, (KeyModifiers)modifier), shortcut);
					Assert.That (chorded.ToString (), Is.EqualTo (OracleBindingLabel (key, modifier, key, modifier)), message);
				}
			}
		}

		static string OracleBindingLabel (uint chordKey, Gdk.ModifierType chordModifier, uint key, Gdk.ModifierType modifier)
		{
			var chord = chordKey != 0 ? GdkKeyBindingOracle.AccelLabelFromKey ((Gdk.Key)chordKey, chordModifier) + "|" : string.Empty;
			return chord + GdkKeyBindingOracle.AccelLabelFromKey ((Gdk.Key)key, modifier);
		}

		static string OracleDisplayLabel (uint chordKey, Gdk.ModifierType chordModifier, uint key, Gdk.ModifierType modifier, bool concise)
		{
			var label = chordKey != 0 ? GdkKeyBindingOracle.ModifierToDisplayLabel (chordModifier, concise) + GdkKeyBindingOracle.KeyToDisplayLabel ((Gdk.Key)chordKey) + "|" : string.Empty;
			return label + GdkKeyBindingOracle.ModifierToDisplayLabel (modifier, concise) + GdkKeyBindingOracle.KeyToDisplayLabel ((Gdk.Key)key);
		}
	}

#pragma warning disable CA1304
	static class GdkKeyBindingOracle
	{
		static bool isMac {
			get { return MonoDevelop.Core.Platform.IsMac; }
		}

		static bool KeyIsModifier (Gdk.Key key)
		{
			if (key == Gdk.Key.Control_L || key == Gdk.Key.Control_R)
				return true;
			else if (key == Gdk.Key.Alt_L || key == Gdk.Key.Alt_R)
				return true;
			else if (key == Gdk.Key.Shift_L || key == Gdk.Key.Shift_R)
				return true;
			else if (key == Gdk.Key.Meta_L || key == Gdk.Key.Meta_R)
				return true;
			else if (key == Gdk.Key.Super_L || key == Gdk.Key.Super_R)
				return true;

			return false;
		}

		static string ModifierToString (Gdk.ModifierType mod)
		{
			string label = string.Empty;

			if ((mod & Gdk.ModifierType.ControlMask) != 0)
				label += "Control+";
			if ((mod & Gdk.ModifierType.Mod1Mask) != 0)
				label += "Alt+";
			if ((mod & Gdk.ModifierType.ShiftMask) != 0)
				label += "Shift+";
			if ((mod & Gdk.ModifierType.MetaMask) != 0)
				label += "Meta+";
			if ((mod & Gdk.ModifierType.SuperMask) != 0)
				label += "Super+";

			return label;
		}

		static string ModifierKeyToString (Gdk.Key key)
		{
			string label = string.Empty;

			if (key == Gdk.Key.Control_L || key == Gdk.Key.Control_R)
				label += "Control+";
			else if (key == Gdk.Key.Alt_L || key == Gdk.Key.Alt_R)
				label += "Alt+";
			else if (key == Gdk.Key.Shift_L || key == Gdk.Key.Shift_R)
				label += "Shift+";
			else if (key == Gdk.Key.Meta_L || key == Gdk.Key.Meta_R)
				label += "Meta+";
			else if (key == Gdk.Key.Super_L || key == Gdk.Key.Super_R)
				label += "Super+";

			return label;
		}

		static string KeyToString (Gdk.Key key)
		{
			char c = (char)Gdk.Keyval.ToUnicode ((uint)key);

			if (c != 0) {
				if (c == ' ')
					return "Space";

				return Char.ToUpper (c).ToString ();
			}

			//HACK: Page_Down and Next are synonyms for the same enum value, but alphabetically, Next gets returned 
			// first by enum ToString(). Similarly, Page_Up and Prior are synonyms, but Page_Up is returned. Hence the 
			// default pairing is Next and Page_Up, which is confusingly inconsistent, so we fix this here.
			//
			//The same problem applies to some other common keys, so we ensure certain values are mapped
			// to the most common name.
			switch (key) {
			case Gdk.Key.Next:
				return "Page_Down";
			case Gdk.Key.L1:
				return "F11";
			case Gdk.Key.L2:
				return "F12";
			}

			return key.ToString ();
		}

		static string AccelLabelFromKey (Gdk.Key key, Gdk.ModifierType modifier, out bool complete)
		{
			string accel = ModifierToString (modifier);

			if ((complete = !KeyIsModifier (key)))
				return accel + KeyToString (key);

			return accel + ModifierKeyToString (key);
		}

		/// <summary>
		/// Used for canonicalizing bindings after parsing them
		/// </summary>
		internal static string AccelLabelFromKey (Gdk.Key key, Gdk.ModifierType modifier)
		{
			bool complete;

			return AccelLabelFromKey (key, modifier, out complete);
		}

		static bool AccelToKeyPartial (string accel, ref int i, out uint key, out Gdk.ModifierType modifier)
		{
			Gdk.ModifierType mod, mask = 0;
			string str;
			uint k = 0;
			int j = i;

			modifier = Gdk.ModifierType.None;
			key = 0;

			if (accel == null || i >= accel.Length)
				return false;

			while (i < accel.Length) {
				for (j = i + 1; j < accel.Length; j++) {
					if (accel[j] == '+' || accel[j] == '|')
						break;
				}

				str = accel.Substring (i, j - i);
				if ((mod = ModifierMask (str)) == Gdk.ModifierType.None) {
					if (str == "Space")
						k = (uint)Gdk.Key.space;
					else if (str.Length > 1)
						k = Gdk.Keyval.FromName (str);
					else if (str[0] >= 'A' && str[0] <= 'Z')
						k = (uint)str[0] + 32;
					else
						k = (uint)str[0];

					break;
				}

				mask |= mod;
				i = j + 1;
			}

			i = j;

			modifier = mask;
			key = k;

			return k != 0;
		}

		static bool AccelToKeyPartial (string accel, out uint key, out Gdk.ModifierType modifier)
		{
			int i = 0;

			modifier = Gdk.ModifierType.None;
			key = 0;

			if (string.IsNullOrEmpty (accel))
				return false;

			if (AccelToKeyPartial (accel, ref i, out key, out modifier) && i == accel.Length)
				return true;

			return false;
		}

		public static bool AccelToKey (string accel, out uint key, out Gdk.ModifierType modifier)
		{
			if (AccelToKeyPartial (accel, out key, out modifier))
				return true;

			modifier = Gdk.ModifierType.None;
			key = 0;

			return false;
		}

		static bool BindingToKeysPartial (string binding, out uint chordKey, out Gdk.ModifierType chordModifier, out uint key, out Gdk.ModifierType modifier)
		{
			int i = 0;

			chordModifier = Gdk.ModifierType.None;
			chordKey = 0;
			modifier = Gdk.ModifierType.None;
			key = 0;

			if (string.IsNullOrEmpty (binding))
				return false;

			if (!AccelToKeyPartial (binding, ref i, out key, out modifier))
				return false;

			if (i == binding.Length) {
				// no mode in this binding, we're done
				return true;
			}

			if (binding[i] != '|') {
				// bad format
				return false;
			}

			chordModifier = modifier;
			chordKey = key;
			i++;

			return AccelToKeyPartial (binding, ref i, out key, out modifier) && i == binding.Length;
		}

		public static bool BindingToKeys (string binding, out uint chordKey, out Gdk.ModifierType chordModifier, out uint key, out Gdk.ModifierType modifier)
		{
			if (BindingToKeysPartial (binding, out chordKey, out chordModifier, out key, out modifier))
				return true;

			chordModifier = modifier = Gdk.ModifierType.None;
			chordKey = key = 0;
			return false;
		}

		public static string Binding (string chord, string accel)
		{
			if (string.IsNullOrEmpty (chord)) {
				if (string.IsNullOrEmpty (accel))
					return null;

				return accel;
			}

			if (string.IsNullOrEmpty (accel))
				return chord;

			return chord + "|" + accel;
		}


		public static string BindingToDisplayLabel (string binding, bool concise)
		{
			return BindingToDisplayLabel (binding, concise, false);
		}

		public static string BindingToDisplayLabel (string binding, bool concise, bool includeIncomplete)
		{
			Gdk.ModifierType chordMod, mod;
			string label = string.Empty;
			uint chordKey, key;

			if (includeIncomplete) {
				BindingToKeysPartial (binding, out chordKey, out chordMod, out key, out mod);
			} else if (!BindingToKeys (binding, out chordKey, out chordMod, out key, out mod)) {
				return null;
			}

			if (chordKey != 0)
				label += ModifierToDisplayLabel (chordMod, concise) + KeyToDisplayLabel ((Gdk.Key)chordKey) + (isMac ? " " : "|");

			label += ModifierToDisplayLabel (mod, concise);
			if (key != 0)
				label += KeyToDisplayLabel ((Gdk.Key)key);

			return label;
		}


		internal static string KeyToDisplayLabel (Gdk.Key key)
		{
			if (isMac) {
				char appl = AppleMapKeyToSymbol (key);
				if (appl != '\0') {
					return new string (appl, 1);
				}
			}

			switch (key) {
			case Gdk.Key.Page_Down:
				//Gdk.Key.Next:
				return "Page Down";
			case Gdk.Key.Page_Up:
				//case Gdk.Key.Prior:
				return "Page Up";
			}

			return KeyToString (key);
		}

		internal static string ModifierToDisplayLabel (Gdk.ModifierType mod, bool concise)
		{
			if (isMac)
				return AppleMapModifierToSymbols (mod);

			string label = string.Empty;

			if ((mod & Gdk.ModifierType.ControlMask) != 0)
				label += concise ? "Ctrl+" : "Control+";
			if ((mod & Gdk.ModifierType.Mod1Mask) != 0)
				label += "Alt+";
			if ((mod & Gdk.ModifierType.ShiftMask) != 0)
				label += "Shift+";
			if ((mod & Gdk.ModifierType.MetaMask) != 0)
				label += "Meta+";
			if ((mod & Gdk.ModifierType.SuperMask) != 0)
				label += "Super+";

			return label;
		}

		static Gdk.ModifierType ModifierMask (string name)
		{
			switch (name) {
			case "Alt":
				return Gdk.ModifierType.Mod1Mask;
			case "Shift":
				return Gdk.ModifierType.ShiftMask;
			case "Control":
			case "Ctrl":
				return Gdk.ModifierType.ControlMask;
			case "Meta":
				return Gdk.ModifierType.MetaMask;
			case "Super":
				return Gdk.ModifierType.SuperMask;
			default:
				return Gdk.ModifierType.None;
			}
		}

		///
		/// Converts the old shortcut format into the new "key binding" format
		///
		static string ShortcutToBinding (string shortcut)
		{
			Gdk.ModifierType mod, mask = 0;
			int i = 0, j;
			Gdk.Key key;
			string str;

			if (string.IsNullOrEmpty (shortcut))
				return null;

			while (i < shortcut.Length) {
				if ((j = shortcut.IndexOf ('|', i + 1)) == -1) {
					// we are at the last part of the shortcut, the Gdk.Key
					j = shortcut.Length;
				}

				str = shortcut.Substring (i, j - i);
				if ((mod = ModifierMask (str)) == Gdk.ModifierType.None) {
					if (str.Length > 1) {
						if (!Gdk.Key.TryParse (str, out key)) {
							Console.WriteLine ("WARNING: invalid Gdk.Key portion of shortcut {0}", shortcut);
							return null;
						}
					} else if (str[0] >= 'a' && str[0] <= 'z')
						key = (Gdk.Key)str[0] - 32;
					else
						key = (Gdk.Key)str[0];

					if (j < shortcut.Length)
						Console.WriteLine ("WARNING: trailing data after Gdk.Key portion of shortcut {0}", shortcut);

					return AccelLabelFromKey (key, mask);
				}

				mask |= mod;
				i = j + 1;
			}

			Console.WriteLine ("WARNING: Incomplete shortcut '{0}'?", shortcut);

			return null;
		}

		///
		/// Returns true if @shortcut is in the old string format or false if it is the newer string format.
		///
		static bool IsShortcutFormat (string shortcut)
		{
			int i = 0;

			if (string.IsNullOrEmpty (shortcut))
				return false;

			if (shortcut.Length == 1 && (shortcut[0] == '|' || shortcut[0] == '+')) {
				// single-key binding
				return false;
			}

			while (i < shortcut.Length && (shortcut[i] != '|' && shortcut[i] != '+'))
				i++;

			return i < shortcut.Length && shortcut[i] == '|' && ModifierMask (shortcut.Substring (0, i)) != Gdk.ModifierType.None;
		}

		public static string CanonicalizeBinding (string binding)
		{
			Gdk.ModifierType chordMod, mod;
			string accel, chord = null;
			uint chordKey, key;

			if (string.IsNullOrEmpty (binding))
				return null;

			if (IsShortcutFormat (binding))
				return ShortcutToBinding (binding);

			if (!BindingToKeys (binding, out chordKey, out chordMod, out key, out mod)) {
				Console.WriteLine ("WARNING: failed to canonicalize binding {0}", binding);
				return null;
			}

			if (chordKey != 0)
				chord = AccelLabelFromKey ((Gdk.Key)chordKey, chordMod);

			accel = AccelLabelFromKey ((Gdk.Key)key, mod);

			return Binding (chord, accel);
		}

		static string AppleMapModifierToSymbols (Gdk.ModifierType mod)
		{
			string ret = "";

			if ((mod & Gdk.ModifierType.ControlMask) != 0) {
				ret += "⌃";
				mod ^= Gdk.ModifierType.ControlMask;
			}
			if ((mod & Gdk.ModifierType.Mod1Mask) != 0) {
				ret += "⌥";
				mod ^= Gdk.ModifierType.Mod1Mask;
			}
			if ((mod & Gdk.ModifierType.ShiftMask) != 0) {
				ret += "⇧";
				mod ^= Gdk.ModifierType.ShiftMask;
			}
			if ((mod & Gdk.ModifierType.MetaMask) != 0) {
				ret += "⌘";
				mod ^= Gdk.ModifierType.MetaMask;
			}
			if (mod != 0)
				throw new InvalidOperationException ("Unexpected modifiers: " + mod.ToString ());
			return ret;
		}

		static char AppleMapKeyToSymbol (Gdk.Key key)
		{
			// unicode codes from http://macbiblioblog.blogspot.com/2005/05/special-key-symbols.html
			// unmapped:
			// ⇤ tab back
			// ⌤ enter

			switch (key) {
			case Gdk.Key.Escape:
				return '⎋';
			case Gdk.Key.Tab:
				return '⇥';
			case Gdk.Key.Caps_Lock:
				return '⇪';
			case Gdk.Key.Shift_L:
			case Gdk.Key.Shift_R:
				return '⇧';
			case Gdk.Key.Control_L:
			case Gdk.Key.Control_R:
				return '⌃';
			case Gdk.Key.BackSpace:
				return '⌫';
			case Gdk.Key.Delete:
				return '⌦';
			case Gdk.Key.Home:
				return '\u2196';    // ↖
									//return '\u21F1';  // ⇱
									//return '⇱';
			case Gdk.Key.End:
				return '\u2198';    // ↘
									//return '\u21F2';  // ⇲
									//return '⇲';
			case Gdk.Key.Page_Up:
				return '⇞';
			case Gdk.Key.Page_Down:
				return '⇟';
			case Gdk.Key.Up:
				return '↑';
			case Gdk.Key.Down:
				return '↓';
			case Gdk.Key.Left:
				return '←';
			case Gdk.Key.Right:
				return '→';
			case Gdk.Key.Clear:
				return '⌧';
			case Gdk.Key.Num_Lock:
				return '⇭';
			case Gdk.Key.Return:
				return '⏎';
			case Gdk.Key.space:
				return '␣';
			case Gdk.Key.Meta_L:
			case Gdk.Key.Meta_R:
				return '⌘';
			case Gdk.Key.Alt_L:
			case Gdk.Key.Alt_R:
				return '⌥';
			}
			return (char)0;
		}

	}
}
