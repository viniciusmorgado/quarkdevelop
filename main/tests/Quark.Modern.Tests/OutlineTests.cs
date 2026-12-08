//
// OutlineTests.cs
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
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;
using Quark.Modern.Pads;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class OutlineTests
	{
		static IReadOnlyList<OutlineItem> Build (string code)
		{
			var text = SourceText.From (code);
			return Outline.Build (CSharpSyntaxTree.ParseText (text).GetRoot (), text);
		}

		static string Texts (IEnumerable<OutlineItem> items) => string.Join (" | ", items.Select (item => item.Text));

		[Test]
		public void TypesGroupTheirMembersByKind ()
		{
			var items = Build (@"namespace Shop
{
	public class Cart
	{
		int count;
		public event System.EventHandler Changed;
		public Cart () { }
		public string Name { get; set; }
		public ICommand AddCommand { get; }
		public void Add (string item, int quantity) { }
		class Line { }
	}
}");

			var cart = items.Single ();
			Assert.AreEqual ("Cart", cart.Text);
			Assert.AreEqual ((3, 2), (cart.Line, cart.Column));
			Assert.AreEqual ("Types | Properties | Commands | Methods | Events | Fields", Texts (cart.Children));
			var groups = cart.Children.ToDictionary (group => group.Text);
			Assert.IsTrue (cart.Children.All (group => group.IsGroup));
			Assert.AreEqual ("Line", Texts (groups["Types"].Children));
			Assert.AreEqual ("Name : string", Texts (groups["Properties"].Children));
			Assert.AreEqual ("AddCommand : ICommand", Texts (groups["Commands"].Children));
			Assert.AreEqual ("Cart() | Add(string, int)", Texts (groups["Methods"].Children));
			Assert.AreEqual ("Changed : System.EventHandler", Texts (groups["Events"].Children));
			Assert.AreEqual ("count : int", Texts (groups["Fields"].Children));
			Assert.AreEqual (10, groups["Methods"].Children[1].Line);
		}

		[Test]
		public void EnumsListTheirValues ()
		{
			var items = Build ("enum Color { Red, Green }");

			var color = items.Single ();
			Assert.AreEqual ("enum", color.Icon);
			Assert.AreEqual ("Values", Texts (color.Children));
			Assert.AreEqual ("Red | Green", Texts (color.Children[0].Children));
		}

		[Test]
		public void TopLevelStatementsComeFirstWithTheirLocalFunctions ()
		{
			var items = Build (@"System.Console.WriteLine (Greet (""World""));
static string Greet (string name) => ""Hello, "" + name;
record Person (string Name);");

			Assert.AreEqual ("Top-level statements | Person", Texts (items));
			Assert.AreEqual ((1, 1), (items[0].Line, items[0].Column));
			Assert.AreEqual ("Greet(string)", Texts (items[0].Children.Single ().Children));
		}

		[Test]
		public void AFileWithoutTypesHasAnEmptyOutline ()
		{
			Assert.IsEmpty (Build ("// nothing here\n"));
		}
	}
}
