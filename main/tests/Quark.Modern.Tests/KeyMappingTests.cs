//
// KeyMappingTests.cs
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

using Avalonia.Input;
using MonoDevelop.Components;
using NUnit.Framework;
using Quark.Modern.Input;
using KeyModifiers = MonoDevelop.Components.KeyModifiers;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class KeyMappingTests
	{
		[TestCase (Key.A, 'a')]
		[TestCase (Key.Z, 'z')]
		[TestCase (Key.D0, '0')]
		[TestCase (Key.D9, '9')]
		[TestCase (Key.OemPlus, '=')]
		[TestCase (Key.OemPeriod, '.')]
		[TestCase (Key.Space, ' ')]
		public void PrintableKeysMapToTheirCharacters (Key key, char expected)
		{
			Assert.AreEqual ((uint)expected, KeyValueNames.FromKey (key));
		}

		[TestCase (Key.Enter, 0xff0dU)]
		[TestCase (Key.Escape, 0xff1bU)]
		[TestCase (Key.Back, 0xff08U)]
		[TestCase (Key.Delete, 0xffffU)]
		[TestCase (Key.F1, 0xffbeU)]
		[TestCase (Key.F12, 0xffc9U)]
		[TestCase (Key.NumPad3, 0xffb3U)]
		[TestCase (Key.PageUp, 0xff55U)]
		[TestCase (Key.LeftCtrl, 0xffe3U)]
		public void SpecialKeysMapToKeySymbols (Key key, uint expected)
		{
			Assert.AreEqual (expected, KeyValueNames.FromKey (key));
		}

		[Test]
		public void KeySymbolNamesRoundTripThroughTheirCanonicalName ()
		{
			Assert.AreEqual (0xff55U, KeyValueNames.FromName ("Page_Up"));
			Assert.AreEqual (0xff55U, KeyValueNames.FromName ("Prior"));
			Assert.AreEqual ("Page_Up", KeyValueNames.GetName (0xff55));
			Assert.AreEqual ("F5", KeyValueNames.GetName (KeyValueNames.FromName ("F5")));
			Assert.AreEqual ("0x1234", KeyValueNames.GetName (0x1234));
			Assert.AreEqual (0U, KeyValueNames.FromName ("NoSuchKey"));
		}

		[Test]
		public void KeypadKeysProduceTheirCharacters ()
		{
			Assert.AreEqual ((uint)'7', KeyValueNames.ToUnicode (KeyValueNames.FromKey (Key.NumPad7)));
			Assert.AreEqual ((uint)'*', KeyValueNames.ToUnicode (KeyValueNames.FromKey (Key.Multiply)));
			Assert.AreEqual (0U, KeyValueNames.ToUnicode (KeyValueNames.FromKey (Key.Escape)));
		}

		[Test]
		public void ModifiersMapToTheMasksOfTheKeyBindings ()
		{
			Assert.AreEqual (KeyModifiers.ControlMask | KeyModifiers.ShiftMask,
				KeyValueNames.ToModifiers (Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Shift));
			Assert.AreEqual (KeyModifiers.Mod1Mask, KeyValueNames.ToModifiers (Avalonia.Input.KeyModifiers.Alt));
			Assert.AreEqual (KeyModifiers.SuperMask, KeyValueNames.ToModifiers (Avalonia.Input.KeyModifiers.Meta));
			Assert.AreEqual (KeyModifiers.None, KeyValueNames.ToModifiers (Avalonia.Input.KeyModifiers.None));
		}

		[Test]
		public void ControlSIsOneCompleteShortcut ()
		{
			var shortcuts = KeyValueNames.Shortcuts (Key.S, "s", Avalonia.Input.KeyModifiers.Control, out var complete);

			Assert.IsTrue (complete);
			Assert.AreEqual (new[] { new KeyboardShortcut ('s', KeyModifiers.ControlMask) }, shortcuts);
		}

		[Test]
		public void ShiftedPunctuationAlsoMatchesItsSymbolWithoutShift ()
		{
			var shortcuts = KeyValueNames.Shortcuts (Key.OemPlus, "+", Avalonia.Input.KeyModifiers.Control | Avalonia.Input.KeyModifiers.Shift, out var complete);

			Assert.IsTrue (complete);
			Assert.AreEqual (new[] {
				new KeyboardShortcut ('=', KeyModifiers.ControlMask | KeyModifiers.ShiftMask),
				new KeyboardShortcut ('+', KeyModifiers.ControlMask),
			}, shortcuts);
		}

		[Test]
		public void AModifierKeyAloneIsNotACompleteShortcut ()
		{
			KeyValueNames.Shortcuts (Key.LeftCtrl, "", Avalonia.Input.KeyModifiers.Control, out var complete);

			Assert.IsFalse (complete);
		}
	}
}
