// 
// PathEntry.cs
//  
// Author:
//       Michael Hutchinson <mhutchinson@novell.com>
// 
// Copyright (c) 2010 Novell, Inc. (http://www.novell.com)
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

namespace MonoDevelop.Components
{
	public enum EntryPosition
	{
		Left,
		Right
	}

	public class PathEntry : IDisposable
	{
		Xwt.Drawing.Image darkIcon;

		public Xwt.Drawing.Image Icon {
			get;
			private set;
		}

		public string Markup {
			get;
			private set;
		}

		public object Tag {
			get;
			set;
		}

		public bool IsPathEnd {
			get;
			set;
		}

		public EntryPosition Position {
			get;
			set;
		}

		internal object accessible;
		internal Action releaseAccessible;

		public PathEntry (Xwt.Drawing.Image icon, string markup) : this (markup)
		{
			this.Icon = icon;
		}

		public PathEntry (string markup)
		{
			this.Markup = markup;
		}

		public override bool Equals (object obj)
		{
			if (obj == null)
				return false;
			if (ReferenceEquals (this, obj))
				return true;
			if (obj.GetType () != typeof (PathEntry))
				return false;
			MonoDevelop.Components.PathEntry other = (MonoDevelop.Components.PathEntry)obj;
			return Icon == other.Icon && Markup == other.Markup;
		}

		public override int GetHashCode ()
		{
			unchecked {
				return (Icon != null ? Icon.GetHashCode () : 0) ^ (Markup != null ? Markup.GetHashCode () : 0);
			}
		}

		internal Xwt.Drawing.Image DarkIcon {
			get {
				if (darkIcon == null && Icon != null) {
					darkIcon = Icon;
					/*					if (Styles.BreadcrumbGreyscaleIcons)
											darkIcon = ImageService.MakeGrayscale (darkIcon);
										if (Styles.BreadcrumbInvertedIcons)
											darkIcon = ImageService.MakeInverted (darkIcon);*/
				}
				return darkIcon;
			}
		}

		internal event EventHandler PerformShowMenu;
		internal void OnPerformShowMenu (object sender, EventArgs e)
		{
			PerformShowMenu?.Invoke (this, EventArgs.Empty);
		}

		public void Dispose ()
		{
			if (accessible != null) {
				releaseAccessible ();
				accessible = null;
			}
		}
	}
}
