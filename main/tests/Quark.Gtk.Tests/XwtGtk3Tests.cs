//
// XwtGtk3Tests.cs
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

using NUnit.Framework;

namespace Quark.Gtk.Tests
{
	using Gtk = global::Gtk;

	/// <summary>Xwt widgets on the GTK 3 backend (main/vendor/xwt).</summary>
	[TestFixture]
	public class XwtGtk3Tests
	{
		/// <summary>
		/// The close button of the IDE's info bars (XwtInfoBar, shown e.g. by the .NET Core add-in when no SDK is found)
		/// is a borderless button styled before it has content: the GTK 3 backend dereferenced its missing child (T099).
		/// </summary>
		[Test]
		public void BorderlessButtonWithoutContent ()
		{
			GtkFixture.Require ();
			EditorTestEnvironment.EnsureInitialized ();

			var button = new Xwt.Button { Style = Xwt.ButtonStyle.Borderless };
			button.Label = "Close";

			Assert.AreEqual (Xwt.ButtonStyle.Borderless, button.Style);
			button.Dispose ();
		}
	}
}
