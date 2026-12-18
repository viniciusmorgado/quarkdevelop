//
// TreeHoverTests.cs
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
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using NUnit.Framework;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class TreeHoverTests
	{
		static Window CreateWindow (TreeViewItem root)
		{
			var window = new Window { Width = 400, Height = 300, Content = new TreeView { ItemsSource = new[] { root } } };
			window.Resources.MergedDictionaries.Add (new ResourceInclude (new Uri ("avares://Quark.Modern.Tests")) {
				Source = new Uri ("avares://Quark.Modern/Theme/Tokens.axaml"),
			});
			window.Styles.Add (new StyleInclude (new Uri ("avares://Quark.Modern.Tests")) {
				Source = new Uri ("avares://Quark.Modern/Theme/Controls.axaml"),
			});
			return window;
		}

		static Border Row (TreeViewItem item) => item.GetVisualDescendants ().OfType<Border> ().First (b => b.Name == "PART_LayoutRoot");

		static IBrush Background (TreeViewItem item) => Row (item).Background;

		[Test]
		public async Task OnlyTheRowUnderThePointerIsHighlightedAsync ()
		{
			var backgrounds = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var file = new TreeViewItem { Header = "Program.cs" };
				var folder = new TreeViewItem { Header = "src", IsExpanded = true, ItemsSource = new[] { file } };
				var solution = new TreeViewItem { Header = "warden", IsExpanded = true, ItemsSource = new[] { folder } };
				var window = CreateWindow (solution);
				window.Show ();
				try {
					window.UpdateLayout ();
					await Task.Delay (20);
					var idle = Background (solution);
					var row = Row (file);
					var center = row.TranslatePoint (new Point (row.Bounds.Width / 2, row.Bounds.Height / 2), window).Value;
					window.MouseMove (center, RawInputModifiers.None);
					window.UpdateLayout ();
					return (Idle: idle, Solution: Background (solution), Folder: Background (folder), File: Background (file));
				} finally {
					window.Close ();
				}
			});

			Assert.AreEqual (backgrounds.Idle, backgrounds.Solution, "the solution row is highlighted with the pointer on a file");
			Assert.AreEqual (backgrounds.Idle, backgrounds.Folder, "the folder row is highlighted with the pointer on a file");
			Assert.AreNotEqual (backgrounds.Idle, backgrounds.File, "the row under the pointer is not highlighted");
		}
	}
}
