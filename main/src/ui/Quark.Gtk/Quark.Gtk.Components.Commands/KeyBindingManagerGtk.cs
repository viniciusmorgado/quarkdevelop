//
// KeyBindingManagerGtk.cs
//
// Author: Jeffrey Stedfast <fejj@novell.com>
//
// Copyright (C) 2007 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
// 
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

namespace Quark.Gtk.Components.Commands
{
	using MonoDevelop.Components.Commands;
	using MonoDevelop.Components;

	public static class KeyBindingManagerGtkExtensions
	{
		extension(KeyBindingManager)
		{
			// This version is used by the CommandManager to track the keystrokes the user has hit for binding lookups.
			public static KeyboardShortcut[] AccelsFromKey (Gdk.EventKey raw, out bool complete)
			{
				KeyboardShortcut[] shortcuts;
				Gdk.ModifierType modifier;
				Gdk.Key key;

				GtkWorkarounds.MapKeys (raw, out key, out modifier, out shortcuts);
				complete = !KeyBindingManager.KeyIsModifier ((uint)key);

				return shortcuts;
			}

			// This version is used by the KeyBindingsPanel to display the keystrokes that the user has hit.
			public static string AccelLabelFromKey (Gdk.EventKey raw, out bool complete)
			{
				KeyboardShortcut[] shortcuts;
				Gdk.ModifierType modifier;
				Gdk.Key key;

				GtkWorkarounds.MapKeys (raw, out key, out modifier, out shortcuts);
				bool keyIsModifier = KeyBindingManager.KeyIsModifier ((uint)key);
				complete = !keyIsModifier;

				// The first shortcut is the fully decomposed version
				string accel = KeyBindingManager.ModifierToString (shortcuts[0].Modifier);
				if (keyIsModifier)
					return accel + KeyBindingManager.ModifierKeyToString (shortcuts[0].Key);

				return accel + KeyBindingManager.KeyToString (shortcuts[0].Key);
			}

			public static string AccelLabelFromKey (Gdk.EventKey raw)
			{
				bool complete;

				return KeyBindingManager.AccelLabelFromKey (raw, out complete);
			}
		}
	}
}
