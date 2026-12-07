//
// Authors: John Luke  <jluke@cfl.rr.com>
//          Jacob Ilsø Christensen <jacobilsoe@gmail.com>
// License: LGPL
//

using System;
using System.Drawing;
using Gtk;
using Gdk;

namespace Quark.Gtk.Components
{
	using MonoDevelop.Components;

	public class TabLabel : HBox
	{
		private Label title;
		private ImageView icon;
		private EventBox titleBox;
		private static Xwt.Drawing.Image closeImage;

		static TabLabel ()
		{
			try {
				closeImage = Xwt.Drawing.Image.FromResource ("popup-close-16.png");
			} catch (Exception e) {
				MonoDevelop.Core.LoggingService.LogError ("Can't create pixbuf from resource: popup-close-16.png", e);
			}
		}

		protected TabLabel (IntPtr p): base (p)
		{
		}

		public TabLabel (Label label, ImageView icon) : base (false, 0)
		{
			this.title = label;
			this.icon = icon;
			icon.Xpad = 2;

			EventBox eventBox = new EventBox ();
			eventBox.BorderWidth = 0;
			eventBox.VisibleWindow = false;
			eventBox.Add (icon);
			this.PackStart (eventBox, false, true, 0);

			titleBox = new EventBox ();
			titleBox.VisibleWindow = false;
			titleBox.Add (title);
			this.PackStart (titleBox, true, true, 0);

			Button button = new Button ();
			button.CanDefault = false;
			var closeIcon = new Xwt.ImageView (closeImage).ToGtkWidget ();
			button.Image = closeIcon;
			button.Relief = ReliefStyle.None;
			button.BorderWidth = 0;
			button.Clicked += new EventHandler(ButtonClicked);
			button.Name = "MonoDevelop.TabLabel.CloseButton";
			// GTK 2 inner-border 0: no padding and no theme minimum size around the close icon
			GtkCss.SetStyle (button, "MonoDevelop.TabLabel.CloseButton", "button { padding: 0; min-width: 0; min-height: 0; }");
			this.PackStart (button, false, true, 0);
			CanFocus = false;
			this.BorderWidth = 0;

			this.ShowAll ();
		}

		public Label Label
		{
			get { return title; }
			set { title = value; }
		}

		public ImageView Icon
		{
			get { return icon; }
			set { icon = value; }
		}

		public event EventHandler CloseClicked;

		public void SetTooltip (string tip, string desc)
		{
			titleBox.TooltipText = tip;
		}

		protected override bool OnButtonReleaseEvent (EventButton evnt)
		{
			if (evnt.Button == 2 && CloseClicked != null)
			{
				CloseClicked(this, null);
				return true;
			}

			return false;
		}

		private void ButtonClicked(object o, EventArgs eventArgs)
		{
			if (CloseClicked != null)
			{
				CloseClicked(this, null);
			}
		}
	}
}
