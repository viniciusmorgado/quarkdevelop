//
// ModernOptionsDialog.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Options
{
	sealed class ModernOptionsDialog : ModernDialog
	{
		public const int Accepted = 1;

		readonly OptionsDialogModel model;
		readonly ListBox sections = new ListBox { Width = 220 };
		readonly TextBlock pageTitle = new TextBlock { Classes = { "strong" }, Margin = new Thickness (0, 0, 0, 12) };
		readonly ContentControl page = new ContentControl ();
		readonly Dictionary<OptionsPage, ListBoxItem> items = new Dictionary<OptionsPage, ListBoxItem> ();

		public ModernOptionsDialog (string title, OptionsDialogModel model) : base (title)
		{
			this.model = model;
			SizeToContent = SizeToContent.Manual;
			CanResize = true;
			MaxWidth = double.PositiveInfinity;
			Width = 880;
			Height = 600;

			foreach (var root in model.Roots)
				AddItems (root, 0);
			sections.SelectionChanged += (sender, args) => {
				if (sections.SelectedItem is ListBoxItem { Tag: OptionsPage selected })
					model.Select (selected);
			};
			model.PageSelected += (sender, selected) => Show (selected);

			var pageArea = new DockPanel { Margin = new Thickness (20, 0, 0, 0) };
			DockPanel.SetDock (pageTitle, Dock.Top);
			pageArea.Children.Add (pageTitle);
			pageArea.Children.Add (new ScrollViewer { Content = page, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });

			var layout = new DockPanel ();
			DockPanel.SetDock (sections, Dock.Left);
			layout.Children.Add (sections);
			layout.Children.Add (pageArea);
			Body = layout;

			AddButton (GettextCatalog.GetString ("Cancel"), false, Cancel);
			AddButton (GettextCatalog.GetString ("OK"), true, Accept);
			model.Select (model.DefaultPage ());
		}

		void AddItems (OptionsPage optionsPage, int depth)
		{
			var selectable = optionsPage.Panels.Count > 0;
			var label = new TextBlock { Text = optionsPage.Label, Margin = new Thickness (depth * 14, 0, 0, 0) };
			if (depth == 0)
				label.Classes.Add ("strong");
			else if (!selectable)
				label.Classes.Add ("secondary");
			var item = new ListBoxItem { Content = label, Tag = selectable ? optionsPage : null, Focusable = selectable, IsHitTestVisible = selectable };
			items[optionsPage] = item;
			sections.Items.Add (item);
			foreach (var child in optionsPage.Children)
				AddItems (child, depth + 1);
		}

		void Show (OptionsPage selected)
		{
			if (items.TryGetValue (selected, out var item) && sections.SelectedItem != item)
				sections.SelectedItem = item;
			pageTitle.Text = selected.Label;
			var stack = new StackPanel { Spacing = 16 };
			foreach (var instance in selected.Panels) {
				if (model.GetWidget (instance)?.ToAvalonia () is not Control widget)
					continue;
				if (widget.Parent is Panel oldParent)
					oldParent.Children.Remove (widget);
				if (stack.Children.Count > 0)
					stack.Children.Add (Separator ());
				widget.HorizontalAlignment = HorizontalAlignment.Stretch;
				stack.Children.Add (widget);
			}
			page.Content = stack;
		}

		static Border Separator ()
		{
			var line = new Border { Height = 1, Background = Brushes.Transparent };
			line.Bind (Border.BackgroundProperty, line.GetResourceObservable ("Brush.Border.Subtle"));
			return line;
		}

		void Accept ()
		{
			if (model.Accept ())
				Finish (Accepted);
		}

		protected override void Cancel () => Finish (0);
	}
}
