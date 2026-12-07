//
// WelcomePageColumn.cs
//
// Author:
//       Lluis Sanchez Gual <lluis@xamarin.com>
//
// Copyright (c) 2012 Xamarin Inc. (http://xamarin.com)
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
using Gtk;

using MonoDevelop.Components;
using Quark.Gtk.Components;
using Quark.Gtk.Components.AtkCocoaHelper;

namespace Quark.Gtk.WelcomePage
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide.WelcomePage;
	using MonoDevelop.Ide;

	public class WelcomePageColumn: Gtk.VBox
	{
		public WelcomePageColumn ()
		{
			Accessible.SetShouldIgnore (true);

			Spacing = Styles.WelcomeScreen.Spacing;
			MinWidth = -1;
		}

		public WelcomePageColumn (params Gtk.Widget[] children): this ()
		{
			foreach (var c in children)
				PackStart (c, false, false, 0);
		}

		public int MinWidth { get; set; }

		Gtk.Requisition Gtk3SizeRequest ()
		{
			var requisition = new Gtk.Requisition ();
			requisition = Gtk3BaseSizeRequest ();
			if (MinWidth != -1)
				requisition.Width = Math.Max (requisition.Width, MinWidth);
			return requisition;
		}

		protected override void OnGetPreferredWidth (out int minimum_width, out int natural_width)
		{
			minimum_width = natural_width = Gtk3SizeRequest ().Width;
		}

		protected override void OnGetPreferredHeight (out int minimum_height, out int natural_height)
		{
			minimum_height = natural_height = Gtk3SizeRequest ().Height;
		}

		Gtk.Requisition Gtk3BaseSizeRequest ()
		{
			base.OnGetPreferredWidth (out _, out int width);
			base.OnGetPreferredHeight (out _, out int height);
			return new Gtk.Requisition { Width = width, Height = height };
		}
	}
}

