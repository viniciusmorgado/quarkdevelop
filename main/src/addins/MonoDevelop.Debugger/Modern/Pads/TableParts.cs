//
// TableParts.cs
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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonoDevelop.Debugger.Modern
{
	static class TableParts
	{
		public static Border Header (string columns, params string[] titles)
		{
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions (columns), Height = 28 };
			grid.Classes.Add ("tableHeader");
			for (var i = 0; i < titles.Length; i++) {
				var title = new TextBlock { Text = titles[i], Classes = { "secondary" }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness (10, 0) };
				Grid.SetColumn (title, i);
				grid.Children.Add (title);
			}
			var border = new Border { BorderThickness = new Thickness (0, 1), Child = grid };
			border.Bind (Border.BorderBrushProperty, border.GetResourceObservable ("Brush.Border.Subtle"));
			return border;
		}

		public static Grid Row (string columns) =>
			new Grid { ColumnDefinitions = new ColumnDefinitions (columns), Height = 24, Background = Brushes.Transparent };

		public static TextBlock Text (string text, string textClass = null, string brush = null)
		{
			var block = new TextBlock {
				Text = text ?? "",
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			if (textClass != null)
				block.Classes.Add (textClass);
			if (brush != null)
				block.Bind (TextBlock.ForegroundProperty, block.GetResourceObservable (brush));
			return block;
		}

		public static TextBlock Cell (Grid grid, int column, string text, string textClass = null, string brush = null)
		{
			var block = Text (text, textClass, brush);
			block.Margin = new Thickness (10, 0);
			Grid.SetColumn (block, column);
			grid.Children.Add (block);
			return block;
		}
	}
}
