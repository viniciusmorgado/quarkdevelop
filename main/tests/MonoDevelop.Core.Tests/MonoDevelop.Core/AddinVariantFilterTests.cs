//
// AddinVariantFilterTests.cs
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

using System.Collections.Generic;
using NUnit.Framework;

namespace MonoDevelop.Core
{
	[TestFixture]
	public class AddinVariantFilterTests
	{
		static AddinVariantEntry Entry (string name, string variant, params string[] dependencies) => new AddinVariantEntry (name, variant, dependencies);

		static readonly IReadOnlyList<AddinVariantEntry> addins = new[] {
			Entry ("MonoDevelop.Core", null),
			Entry ("MonoDevelop.Ide", null, "MonoDevelop.Core"),
			Entry ("MonoDevelop.Quark.Gtk", "Gtk", "MonoDevelop.Ide"),
			Entry ("MonoDevelop.Quark.Modern", "Modern", "MonoDevelop.Ide"),
			Entry ("MonoDevelop.SourceEditor2", null, "MonoDevelop.Quark.Gtk"),
			Entry ("MonoDevelop.Refactoring", null, "MonoDevelop.SourceEditor2"),
			Entry ("MonoDevelop.CSharpBinding.Core", null, "MonoDevelop.Ide"),
		};

		[Test]
		public void ModernExcludesTheGtkRootAndEverythingThatDependsOnIt ()
		{
			var excluded = AddinVariantFilter.GetExcluded (addins, "Modern");

			Assert.That (excluded, Is.EquivalentTo (new[] { "MonoDevelop.Quark.Gtk", "MonoDevelop.SourceEditor2", "MonoDevelop.Refactoring" }));
		}

		[Test]
		public void GtkExcludesOnlyTheModernRoot ()
		{
			var excluded = AddinVariantFilter.GetExcluded (addins, "Gtk");

			Assert.That (excluded, Is.EquivalentTo (new[] { "MonoDevelop.Quark.Modern" }));
		}
	}
}
