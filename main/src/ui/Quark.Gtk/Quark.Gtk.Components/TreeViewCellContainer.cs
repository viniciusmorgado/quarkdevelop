//
// TreeViewCellContainer.cs
//
// Author:
//   Lluis Sanchez Gual
//
// Copyright (C) 2006 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
// 
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//
using System;
using Gtk;
using Gdk;

namespace Quark.Gtk.Components
{
	using Gtk = global::Gtk;
	using MonoDevelop.Components;

	public class TreeViewCellContainer: Entry
	{
		EventBox box;
		
		public new event EventHandler EditingDone;
		
		public TreeViewCellContainer (Gtk.Widget child)
		{
			box = new EventBox ();
			box.ButtonPressEvent += new ButtonPressEventHandler (OnClickBox);
			box.Add (child);
			child.Show ();
			Show ();
		}
		
		[GLib.ConnectBefore]
		void OnClickBox (object s, ButtonPressEventArgs args)
		{
			// Avoid forwarding the button press event to the
			// tree, since it would hide the cell editor.
			args.RetVal = true;
		}
		
		protected override void OnParentSet (Gtk.Widget parent)
		{
			base.OnParentSet (parent);
			
			if (Parent != null) {
				if (ParentWindow != null)
					box.ParentWindow = ParentWindow;
				box.Parent = Parent;
				box.Show ();
			}
			else {
				box.Unparent ();
				if (EditingDone != null)
					EditingDone (this, EventArgs.Empty);
			}
		}
		
		protected override void OnShown ()
		{
			// Do nothing.
		}

		Gtk.Requisition Gtk3SizeRequest ()
		{
			var requisition = new Gtk.Requisition ();
			requisition = Gtk3BaseSizeRequest ();
			if (box.Child != null) {
				requisition = box.Child.SizeRequest ();
				requisition.Height += 2 * box.Child.StyleContext.GetPadding (box.Child.StateFlags).Top; // GTK3 GtkStyle ythickness = padding top
			}
			else
				requisition = box.SizeRequest ();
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
		
		protected override void OnSizeAllocated (Gdk.Rectangle allocation)
		{
			base.OnSizeAllocated (allocation);
			box.SizeRequest ();
			box.SizeAllocate (allocation);
		}
	}
}
