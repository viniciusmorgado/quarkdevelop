//
// ImageServiceGtk.cs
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

using System;
using System.Collections.Generic;
using System.Linq;
using Gdk;
using Gtk;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Ide.Gui.Components;
using Quark.Gtk.Gui.Components;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;
	using MonoDevelop.Ide;

	public static class ImageServiceGtkExtensions
	{
		extension(ImageService)
		{
			public static Xwt.Drawing.Image GetIcon (string name, Gtk.IconSize size = IconSize.Menu)
			{
				return ImageService.GetIcon (name, (StockIconSize)size);
			}

			public static Gtk.Image GetImage (string name, Gtk.IconSize size)
			{
				var img = new Gtk.Image ();
				img.LoadIcon (name, size);
				return img;
			}

			public static string GetStockId (string filename, Gtk.IconSize iconSize)
			{
				return ImageService.GetStockId (filename, (StockIconSize)iconSize);
			}

			public static string GetStockId (Mono.Addins.RuntimeAddin addin, string filename, Gtk.IconSize iconSize)
			{
				return ImageService.GetStockId (addin, filename, (StockIconSize)iconSize);
			}

			public static bool IsAnimation (string iconId, Gtk.IconSize size)
			{
				return ImageService.IsAnimation (iconId, (StockIconSize)size);
			}

			public static AnimatedIcon GetAnimatedIcon (string iconId, Gtk.IconSize size)
			{
				return ImageService.GetAnimatedIcon (iconId, (StockIconSize)size);
			}
		}

		static List<WeakReference> animatedImages = new List<WeakReference> ();

		class AnimatedImageInfo
		{
			public Gtk.Image Image;
			public AnimatedIcon AnimatedIcon;
			public IDisposable Animation;

			public AnimatedImageInfo (Gtk.Image img, AnimatedIcon anim)
			{
				Image = img;
				AnimatedIcon = anim;
				img.Realized += HandleRealized;
				img.Unrealized += HandleUnrealized;
				img.Destroyed += HandleDestroyed;
				if (img.IsRealized)
					StartAnimation ();
			}

			void StartAnimation ()
			{
				if (Animation == null) {
					Animation = AnimatedIcon.StartAnimation (delegate (Xwt.Drawing.Image pix) {
						Image.Pixbuf = pix.ToPixbuf ();
					});
				}
			}

			void StopAnimation ()
			{
				if (Animation != null) {
					Animation.Dispose ();
					Animation = null;
				}
			}

			void HandleDestroyed (object sender, EventArgs e)
			{
				UnregisterImageAnimation (this);
			}

			void HandleUnrealized (object sender, EventArgs e)
			{
				StopAnimation ();
			}

			void HandleRealized (object sender, EventArgs e)
			{
				StartAnimation ();
			}

			public void Dispose ()
			{
				StopAnimation ();
				Image.Realized -= HandleRealized;
				Image.Unrealized -= HandleUnrealized;
				Image.Destroyed -= HandleDestroyed;
			}
		}

		public static void LoadIcon (this Gtk.Image image, string iconId, Gtk.IconSize size)
		{
			AnimatedImageInfo ainfo = animatedImages.Select (a => (AnimatedImageInfo)a.Target).FirstOrDefault (a => a != null && a.Image == image);
			if (ainfo != null) {
				if (ainfo.AnimatedIcon.AnimationSpec == iconId)
					return;
				UnregisterImageAnimation (ainfo);
			}
			if (ImageService.IsAnimation (iconId, (StockIconSize)size)) {
				var anim = ImageService.GetAnimatedIcon (iconId);
				ainfo = new AnimatedImageInfo (image, anim);
				ainfo.Animation = anim.StartAnimation (delegate (Xwt.Drawing.Image pix) {
					image.Pixbuf = pix.ToPixbuf ();
				});
				animatedImages.Add (new WeakReference (ainfo));
			} else
				image.SetFromStock (iconId, size);
		}

		static void UnregisterImageAnimation (AnimatedImageInfo ainfo)
		{
			ainfo.Dispose ();
			animatedImages.RemoveAll (a => (AnimatedImageInfo)a.Target == ainfo);
		}

		static List<WeakReference> animatedTreeStoreIconImages = new List<WeakReference> ();

		class AnimatedTreeStoreIconInfo
		{
			public Gtk.TreeStore TreeStore;
			public AnimatedIcon AnimatedIcon;
			public IDisposable Animation;
			public string IconId;
			public Gtk.TreeIter Iter;
			public int Column;

			public AnimatedTreeStoreIconInfo (Gtk.TreeStore treeStore, Gtk.TreeIter iter, int column, AnimatedIcon anim, string iconId)
			{
				TreeStore = treeStore;
				Iter = iter;
				Column = column;
				AnimatedIcon = anim;
				IconId = iconId;
				TreeStore.RowDeleted += HandleRowDeleted;
				StartAnimation ();
			}

			void HandleRowDeleted (object o, Gtk.RowDeletedArgs args)
			{
				Gtk.TreeIter outIter;
				if (TreeStore.GetIter (out outIter, args.Path) && outIter.Equals (Iter)) {
					UnregisterTreeAnimation (this);
				}
			}

			void StartAnimation ()
			{
				if (Animation == null) {
					Animation = AnimatedIcon.StartAnimation (delegate (Xwt.Drawing.Image pix) {
						if (TreeStore.IterIsValid (Iter)) {
							TreeStore.SetValue (Iter, Column, pix);
						} else {
							UnregisterTreeAnimation (this);
						}
					});
				}
			}

			void StopAnimation ()
			{
				if (Animation != null) {
					Animation.Dispose ();
					Animation = null;
				}
			}

			public void Dispose ()
			{
				TreeStore.RowDeleted -= HandleRowDeleted;
				StopAnimation ();
			}
		}

		public static void LoadIcon (this Gtk.TreeStore treeStore, Gtk.TreeIter iter, int column, string iconId, Gtk.IconSize size)
		{
			var ainfo = animatedTreeStoreIconImages.Select (a => (AnimatedTreeStoreIconInfo)a.Target).FirstOrDefault (a => a != null && a.TreeStore == treeStore && a.Iter.Equals (iter) && a.Column == column);
			if (ainfo != null) {
				if (ainfo.IconId == iconId)
					return;
				UnregisterTreeAnimation (ainfo);
			}
			if (iconId == null) {
				treeStore.SetValue (iter, column, CellRendererImage.NullImage);
			} else if (ImageService.IsAnimation (iconId, (StockIconSize)size)) {
				var anim = ImageService.GetAnimatedIcon (iconId);
				ainfo = new AnimatedTreeStoreIconInfo (treeStore, iter, column, anim, iconId);
				animatedTreeStoreIconImages.Add (new WeakReference (ainfo));
			} else {
				treeStore.SetValue (iter, column, ImageService.GetIcon (iconId));
			}
		}

		static void UnregisterTreeAnimation (AnimatedTreeStoreIconInfo ainfo)
		{
			ainfo.Dispose ();
			animatedTreeStoreIconImages.RemoveAll (a => (AnimatedTreeStoreIconInfo)a.Target == ainfo);
		}

		public static void LoadUserIcon (this Gtk.Image image, string email, int size)
		{
			image.WidthRequest = size;
			image.HeightRequest = size;
			ImageLoader gravatar = ImageService.GetUserIcon (email, size);
			gravatar.Completed += delegate {
				if (gravatar.Image != null)
					image.Pixbuf = gravatar.Image.ToPixbuf ();
			};
		}

		public static Pixbuf ColorShiftPixbuf (this Pixbuf src, byte shift = 120)
		{
			var dest = new Gdk.Pixbuf (src.Colorspace, src.HasAlpha, src.BitsPerSample, src.Width, src.Height);

			unsafe {

				byte* src_pixels_orig = (byte*)src.Pixels;
				byte* dest_pixels_orig = (byte*)dest.Pixels;

				for (int i = 0; i < src.Height; i++) {
					byte* src_pixels = src_pixels_orig + i * src.Rowstride;
					byte* dest_pixels = dest_pixels_orig + i * dest.Rowstride;

					for (int j = 0; j < src.Width; j++) {
						*(dest_pixels++) = PixelClamp (*(src_pixels++) + shift);
						*(dest_pixels++) = PixelClamp (*(src_pixels++) + shift);
						*(dest_pixels++) = PixelClamp (*(src_pixels++) + shift);

						if (src.HasAlpha) {
							*(dest_pixels++) = *(src_pixels++);
						}
					}
				}
			}
			return dest;
		}

		static byte PixelClamp (int val)
		{
			return (byte)System.Math.Max (0, System.Math.Min (255, val));
		}


	}
}
