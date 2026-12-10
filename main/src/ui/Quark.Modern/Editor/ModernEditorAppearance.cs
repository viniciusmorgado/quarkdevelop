//
// ModernEditorAppearance.cs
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

using Avalonia.Media;
using Quark.Modern.Styling;

namespace Quark.Modern.Editor
{
	static class ModernEditorAppearance
	{
		public static void Apply (AvaloniaEdit.TextEditor view)
		{
			view.Background = ModernTheme.Brush ("Surface.Editor");
			view.Foreground = ModernTheme.Brush ("Syntax.Plain");
			view.LineNumbersForeground = ModernTheme.Brush ("Text.Tertiary");
			view.TextArea.TextView.CurrentLineBackground = ModernTheme.Brush ("Surface.CurrentLine");
			view.TextArea.TextView.CurrentLineBorder = new Pen (Brushes.Transparent, 0);
			view.TextArea.SelectionBrush = new SolidColorBrush (ModernTheme.Color ("Accent.Selection"));
			view.TextArea.SelectionForeground = null;
			view.TextArea.SelectionBorder = null;
			view.TextArea.Caret.CaretBrush = ModernTheme.Brush ("Accent.Base");
		}
	}
}
