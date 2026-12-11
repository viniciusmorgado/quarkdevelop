//
// MarkupText.cs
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

#pragma warning disable CS0612, CS0618

using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using MonoDevelop.Core;
using MonoDevelop.Ide.CodeCompletion;

namespace Quark.Modern.Editor
{
	static class MarkupText
	{
		public static TextBlock Create (string markup, double maxWidth = 560, bool code = false)
		{
			var block = new TextBlock {
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = maxWidth,
			};
			if (code)
				block.Bind (TextBlock.FontFamilyProperty, block.GetResourceObservable ("Font.Code"));
			block.Bind (TextBlock.ForegroundProperty, block.GetResourceObservable ("Brush.Text.Primary"));
			Fill (block, markup);
			return block;
		}

		public static void Fill (TextBlock block, string markup)
		{
			block.Inlines ??= new InlineCollection ();
			block.Inlines.Clear ();
			foreach (var run in TooltipMarkup.Parse (markup ?? ""))
				block.Inlines.Add (ToInline (block, run));
		}

		static Run ToInline (TextBlock owner, MarkupRun markup)
		{
			var run = new Run (markup.Text);
			if (markup.Foreground is { } color)
				run.Foreground = new SolidColorBrush (MarkerColors.ToColor (color));
			if (markup.Bold)
				run.FontWeight = FontWeight.SemiBold;
			if (markup.Italic)
				run.FontStyle = FontStyle.Italic;
			if (markup.Underline)
				run.TextDecorations = TextDecorations.Underline;
			if (markup.Monospace)
				run.Bind (TextElement.FontFamilyProperty, owner.GetResourceObservable ("Font.Code"));
			if (Math.Abs (markup.Scale - 1) > 0.01)
				run.FontSize = Math.Max (6, owner.FontSize * markup.Scale);
			return run;
		}
	}

	sealed class TooltipInformationView : Border
	{
		readonly StackPanel content = new StackPanel { Spacing = 6 };
		readonly TextBlock pager = new TextBlock { FontSize = 11, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right };

		public TooltipInformationView ()
		{
			Padding = new Avalonia.Thickness (10, 8);
			BorderThickness = new Avalonia.Thickness (1);
			CornerRadius = new Avalonia.CornerRadius (4);
			MaxWidth = 600;
			this.Bind (BackgroundProperty, this.GetResourceObservable ("Brush.Surface.Popup"));
			this.Bind (BorderBrushProperty, this.GetResourceObservable ("Brush.Border.Default"));
			pager.Bind (TextBlock.ForegroundProperty, pager.GetResourceObservable ("Brush.Text.Secondary"));
			var root = new DockPanel ();
			DockPanel.SetDock (pager, Avalonia.Controls.Dock.Top);
			root.Children.Add (pager);
			root.Children.Add (content);
			Child = root;
			pager.IsVisible = false;
		}

		internal IReadOnlyList<Control> Sections => content.Children;

		public void Show (TooltipInformation information, int page = 0, int pages = 1)
		{
			content.Children.Clear ();
			pager.IsVisible = pages > 1;
			pager.Text = pages > 1 ? GettextCatalog.GetString ("{0} of {1}", page + 1, pages) : "";
			if (information == null)
				return;
			if (!string.IsNullOrEmpty (information.SignatureMarkup))
				content.Children.Add (MarkupText.Create (information.SignatureMarkup, code: true));
			foreach (var category in information.Categories)
				content.Children.Add (Section (category.Item1, category.Item2));
			if (!string.IsNullOrEmpty (information.SummaryMarkup))
				content.Children.Add (Section (GettextCatalog.GetString ("Summary"), information.SummaryMarkup));
			if (!string.IsNullOrEmpty (information.FooterMarkup))
				content.Children.Add (MarkupText.Create (information.FooterMarkup));
		}

		public void ShowText (string text)
		{
			content.Children.Clear ();
			pager.IsVisible = false;
			content.Children.Add (new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 560 });
		}

		static StackPanel Section (string header, string markup)
		{
			var panel = new StackPanel { Spacing = 2 };
			if (!string.IsNullOrEmpty (header)) {
				var title = new TextBlock { Text = header, FontWeight = FontWeight.SemiBold, FontSize = 11 };
				title.Bind (TextBlock.ForegroundProperty, title.GetResourceObservable ("Brush.Text.Secondary"));
				panel.Children.Add (title);
			}
			panel.Children.Add (MarkupText.Create (markup));
			return panel;
		}
	}
}
