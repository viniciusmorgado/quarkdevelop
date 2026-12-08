//
// CursorEnvironmentTests.cs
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
using Quark.Modern.Hosting;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class CursorEnvironmentTests
	{
		[Test]
		public void PlasmaCursorSettingsAreUsed ()
		{
			var settings = "[Keyboard]\ncursorSize=99\n\n[Mouse]\ncursorSize=32\ncursorTheme=Breeze_Light\n";

			Assert.AreEqual (("32", "Breeze_Light"), CursorEnvironment.Resolve ("KDE", settings));
		}

		[Test]
		public void PlasmaWithoutCursorSettingsUsesItsDefaults ()
		{
			Assert.AreEqual (("24", "breeze_cursors"), CursorEnvironment.Resolve ("KDE", null));
			Assert.AreEqual (("24", "breeze_cursors"), CursorEnvironment.Resolve ("KDE", "[Mouse]\ncursorSize=\n"));
		}

		[Test]
		public void OtherDesktopsGetTheStandardSizeAndKeepTheirTheme ()
		{
			Assert.AreEqual (("24", (string)null), CursorEnvironment.Resolve ("GNOME", null));
			Assert.AreEqual (("24", (string)null), CursorEnvironment.Resolve (null, null));
			Assert.AreEqual (("24", "breeze_cursors"), CursorEnvironment.Resolve ("ubuntu:KDE", null));
		}
	}
}
