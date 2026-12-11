//
// DebugPads.cs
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

using System.Linq;
using MonoDevelop.Ide;

namespace MonoDevelop.Debugger.Modern
{
	static class DebugPads
	{
		public static T Find<T> () where T : class =>
			IdeApp.Workbench?.Pads.Select (pad => pad.Content).OfType<T> ().FirstOrDefault ();

		static void BringToFront<T> () where T : class =>
			IdeApp.Workbench?.Pads.FirstOrDefault (pad => pad.Content is T)?.BringToFront (true);

		public static void AddWatch (string expression)
		{
			var watch = Find<WatchPad> ();
			if (watch == null)
				return;
			BringToFront<WatchPad> ();
			watch.AddWatch (expression);
		}

		public static void Immediate (string expression)
		{
			var immediate = Find<ImmediatePad> ();
			if (immediate == null)
				return;
			BringToFront<ImmediatePad> ();
			immediate.Focus (expression);
		}
	}
}
