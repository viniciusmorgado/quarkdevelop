//
// ModernOptionsLayout.cs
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
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace Quark.Modern.Options.Panels
{
	static class ModernOptionsLayout
	{
		public static StackPanel Page () => new StackPanel { Spacing = 8 };

		public static TextBlock Heading (string text) => new TextBlock { Text = text, Classes = { "strong" }, Margin = new Thickness (0, 8, 0, 0) };

		public static TextBlock Note (string text) => new TextBlock { Text = text, Classes = { "secondary" }, TextWrapping = Avalonia.Media.TextWrapping.Wrap };

		public static CheckBox Check (string label, bool value) => new CheckBox { Content = label, IsChecked = value };

		public static RadioButton Radio (string group, string label, bool value) => new RadioButton { GroupName = group, Content = label, IsChecked = value };

		public static ComboBox Combo (int selected, params string[] labels)
		{
			var combo = new ComboBox { MinWidth = 220 };
			foreach (var label in labels)
				combo.Items.Add (new ComboBoxItem { Content = label });
			combo.SelectedIndex = selected;
			return combo;
		}

		public static Grid Field (string label, Control editor)
		{
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("180,*"), ColumnSpacing = 12 };
			var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
			grid.Children.Add (text);
			Grid.SetColumn (editor, 1);
			grid.Children.Add (editor);
			return grid;
		}

		public static bool IsOn (this ToggleButton button) => button.IsChecked == true;
	}
}
