//
// PadWindow.cs
//
// Author:
//   Lluis Sanchez Gual
//
// Copyright (C) 2005 Novell, Inc (http://www.novell.com)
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
using System.Drawing;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using MonoDevelop.Ide.Codons;
using Quark.Gtk.Codons;
using MonoDevelop.Core;
using MonoDevelop.Components.Docking;
using Quark.Gtk.Components.Docking;
using MonoDevelop.Components.Commands;
using Quark.Gtk.Components.Commands;
using MonoDevelop.Ide.Gui.Shell;
using Quark.Gtk.Gui.Shell;

namespace Quark.Gtk.Gui
{
	using MonoDevelop.Ide;

	internal class PadWindow : IPadWindow
	{
		string title;
		IconId icon;
		bool isWorking;
		bool hasErrors;
		bool hasNewData;
		PadContent content;
		PadCodon codon;

		internal DefaultWorkbench Workbench { get; }
		internal DockItem Item { get; set; }

		internal PadWindow (DefaultWorkbench workbench, PadCodon codon)
		{
			this.Workbench = workbench;
			this.codon = codon;
			this.title = codon.Label;
			this.icon = codon.Icon;
		}

		public PadContent Content {
			get {
				CreateContent ();
				return content;
			}
		}

		public string Title {
			get { return title; }
			set {
				if (title != value) {
					title = value;
					if (StatusChanged != null)
						StatusChanged (this, EventArgs.Empty);
				}
			}
		}

		public IconId Icon {
			get { return icon; }
			set {
				if (icon != value) {
					icon = value;
					if (StatusChanged != null)
						StatusChanged (this, EventArgs.Empty);
				}
			}
		}

		public bool IsWorking {
			get { return isWorking; }
			set {
				isWorking = value;
				if (value) {
					hasErrors = false;
					hasNewData = false;
				}
				if (StatusChanged != null)
					StatusChanged (this, EventArgs.Empty);
			}
		}

		public bool HasErrors {
			get { return hasErrors; }
			set {
				hasErrors = value;
				if (value)
					isWorking = false;
				if (StatusChanged != null)
					StatusChanged (this, EventArgs.Empty);
			}
		}

		public bool HasNewData {
			get { return hasNewData; }
			set {
				hasNewData = value;
				if (value)
					isWorking = false;
				if (StatusChanged != null)
					StatusChanged (this, EventArgs.Empty);
			}
		}

		public string Id {
			get { return codon.PadId; }
		}

		public bool Visible {
			get {
				return Item.Visible;
			}
			set {
				Item.Visible = value;
			}
		}

		public bool HasFocus {
			get { return Item.HasFocus; }
		}

		public bool AutoHide {
			get {
				return Item.Status == DockItemStatus.AutoHide;
			}
			set {
				if (value)
					Item.Status = DockItemStatus.AutoHide;
				else
					Item.Status = DockItemStatus.Dockable;
			}
		}

		public bool ContentVisible {
			get { return Workbench.IsContentVisible (codon); }
		}

		public bool Sticky {
			get {
				return Workbench.IsSticky (codon);
			}
			set {
				Workbench.SetSticky (codon, value);
			}
		}

		public DockItemToolbar GetToolbar (DockPositionType position)
		{
			return Item.GetToolbar (position);
		}

		public void Activate (bool giveFocus)
		{
			CreateContent ();
			Workbench.ActivatePad (codon, giveFocus);
		}

		void CreateContent ()
		{
			if (this.content == null) {
				this.content = codon.InitializePadContent (this);
			}
		}

		internal void NotifyShown (VisibilityChangeEventArgs args)
		{
			PadShown?.Invoke (this, args);
		}

		internal void NotifyHidden (VisibilityChangeEventArgs args)
		{
			PadHidden?.Invoke (this, args);
		}

		internal void NotifyContentShown ()
		{
			if (HasNewData)
				HasNewData = false;
			if (HasErrors)
				HasErrors = false;
			PadContentShown?.Invoke (this, EventArgs.Empty);
		}

		internal void NotifyContentHidden ()
		{
			PadContentHidden?.Invoke (this, EventArgs.Empty);
		}

		internal void NotifyDestroyed ()
		{
			PadDestroyed?.Invoke (this, EventArgs.Empty);
			content?.Dispose ();
		}

		public event EventHandler<VisibilityChangeEventArgs> PadShown;
		public event EventHandler<VisibilityChangeEventArgs> PadHidden;
		public event EventHandler PadContentShown;
		public event EventHandler PadContentHidden;
		public event EventHandler PadDestroyed;

		internal event EventHandler StatusChanged;
	}
}

namespace Quark.Gtk.Components.Docking
{
	using MonoDevelop.Components;
	using MonoDevelop.Ide.Gui;

	public static class PadWindowExtensions
	{
		/// <summary>
		/// Returns a toolbar for the pad.
		/// </summary>
		public static DockItemToolbar GetToolbar (this IPadWindow window, DockPositionType position)
		{
			return ((PadWindow)window).GetToolbar (position);
		}
	}
}
