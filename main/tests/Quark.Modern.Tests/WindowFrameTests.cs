//
// WindowFrameTests.cs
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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using NUnit.Framework;
using Quark.Modern.Shell;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class WindowFrameTests
	{
		static readonly CornerRadius Rounded = new CornerRadius (10);

		static MainWindow CreateWindow ()
		{
			var window = new MainWindow ();
			window.Resources.MergedDictionaries.Add (new ResourceInclude (new Uri ("avares://Quark.Modern.Tests")) {
				Source = new Uri ("avares://Quark.Modern/Theme/Tokens.axaml"),
			});
			window.Styles.Add (new StyleInclude (new Uri ("avares://Quark.Modern.Tests")) {
				Source = new Uri ("avares://Quark.Modern/Theme/Controls.axaml"),
			});
			return window;
		}

		static CornerRadius CornersIn (MainWindow window, WindowState state)
		{
			window.WindowState = state;
			window.UpdateLayout ();
			return window.Frame.CornerRadius;
		}

		[Test]
		public async Task TheWindowCarriesTheApplicationIconAsync ()
		{
			var hasIcon = await ModernTestSession.AwaitOnUiThreadAsync (() => Task.FromResult (new MainWindow ().Icon != null));

			Assert.IsTrue (hasIcon);
		}

		[Test]
		public async Task OnlyTheOuterCornersOfAFloatingWindowAreRoundedAsync ()
		{
			var frame = await ModernTestSession.AwaitOnUiThreadAsync (() => {
				var window = CreateWindow ();
				window.Show ();
				try {
					window.UpdateLayout ();
					return Task.FromResult ((
						WindowBackground: window.Background,
						FrameBackground: window.Frame.Background,
						window.Frame.ClipToBounds,
						Normal: CornersIn (window, WindowState.Normal),
						Maximized: CornersIn (window, WindowState.Maximized),
						FullScreen: CornersIn (window, WindowState.FullScreen),
						Restored: CornersIn (window, WindowState.Normal)));
				} finally {
					window.Close ();
				}
			});

			Assert.AreEqual (Colors.Transparent, ((ISolidColorBrush)frame.WindowBackground).Color);
			Assert.AreNotEqual (Colors.Transparent, ((ISolidColorBrush)frame.FrameBackground).Color);
			Assert.IsTrue (frame.ClipToBounds);
			Assert.AreEqual (Rounded, frame.Normal);
			Assert.AreEqual (default (CornerRadius), frame.Maximized);
			Assert.AreEqual (default (CornerRadius), frame.FullScreen);
			Assert.AreEqual (Rounded, frame.Restored);
		}
	}
}
