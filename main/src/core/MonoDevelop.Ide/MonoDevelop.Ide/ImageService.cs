// ImageService.cs
//
// Author:
//   Mike Krüger <mkrueger@novell.com>
//
// Copyright (C) 2009 Novell, Inc (http://www.novell.com)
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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.Core.Imaging;
using Mono.Addins;
using MonoDevelop.Components;
using MonoDevelop.Core;
using MonoDevelop.Ide.Extensions;
using MonoDevelop.Ide.Gui.Components;
using MonoDevelop.Ide.Presentation;
using Xwt.Backends;

namespace MonoDevelop.Ide
{
	public static class ImageService
	{
		const string IconsExtensionPath = "/MonoDevelop/Core/StockIcons";

		// Mapping of icon spec to stock icon id.
		static List<Dictionary<string, string>> addinIcons = new List<Dictionary<string, string>> ();

		// Mapping of icon spec to stock icon id, but used only when the icon is not bound to a specific add-in
		static Dictionary<string, string> iconSpecToStockId = new Dictionary<string, string> ();

		// Map of all animations
		static Dictionary<string, AnimatedIcon> animationFactory = new Dictionary<string, AnimatedIcon> ();

		static List<RuntimeAddin> addins = new List<RuntimeAddin> ();
		static Dictionary<string, string> composedIcons = new Dictionary<string, string> ();
		static Dictionary<RuntimeAddin, CustomImageLoader> imageLoaders = new Dictionary<RuntimeAddin, CustomImageLoader> ();

		// Dictionary of extension nodes by stock icon id. It holds nodes that have not yet been loaded
		static Dictionary<string, List<StockIconCodon>> iconStock = new Dictionary<string, List<StockIconCodon>> ();
		static Dictionary<ImageId, string> imageIdToStockId = new Dictionary<ImageId, string> ();

		static (int Width, int Height)[] iconSizes = new (int Width, int Height)[7];

		static ImageService ()
		{
			NativeImages.Host.RegisterIconFactory ();

			AddinManager.AddExtensionNodeHandler (IconsExtensionPath, delegate (object sender, ExtensionNodeEventArgs args) {
				StockIconCodon iconCodon = (StockIconCodon)args.ExtensionNode;
				switch (args.Change) {
				case ExtensionChange.Add:
					if (!iconStock.TryGetValue (iconCodon.StockId, out var value)) {
						value = new List<StockIconCodon> ();
						iconStock [iconCodon.StockId] = value;

						foreach (var imageId in iconCodon.GetImageIds ()) {
							imageIdToStockId[imageId] = iconCodon.StockId;
						}
					}

					value.Add (iconCodon);
					break;
				}
			});

			for (int i = 0; i < iconSizes.Length; i++) {
				int w, h;
				if (!NativeImages.Host.LookupIconSize ((StockIconSize)i, out w, out h))
					w = h = -1;
				iconSizes[i].Width = w;
				iconSizes[i].Height = h;
			}
			if (Platform.IsWindows) {
				iconSizes[(int)StockIconSize.Menu].Width = 16;
				iconSizes[(int)StockIconSize.Menu].Height = 16;
			}
		}

		static Xwt.Drawing.Image LoadStockIcon (StockIconCodon iconCodon, bool forceWildcard)
		{
			return LoadStockIcon (iconCodon.Addin, iconCodon.StockId, iconCodon.Resource, iconCodon.File, iconCodon.IconId, iconCodon.IconSize, iconCodon.Animation, forceWildcard);
		}

		static Xwt.Drawing.Image LoadStockIcon (RuntimeAddin addin, string stockId, string resource, string imageFile, string iconId, StockIconSize iconSize, string animation, bool forceWildcard)
		{
			try {
				AnimatedIcon animatedIcon = null;
				Func<Stream[]> imageLoader = null;

				Xwt.Drawing.Image img = null;

				if (!string.IsNullOrEmpty (resource) || !string.IsNullOrEmpty (imageFile)) {

					if (resource != null) {
						CustomImageLoader loader;
						if (!imageLoaders.TryGetValue (addin, out loader))
							loader = imageLoaders [addin] = new CustomImageLoader (addin);
						img = Xwt.Drawing.Image.FromCustomLoader (loader, resource);
					}
					else {
						img = Xwt.Drawing.Image.FromFile (addin.GetFilePath (imageFile));
					}
				} else if (!string.IsNullOrEmpty (iconId)) {
					var id = GetStockIdForImageSpec (addin, iconId, iconSize);
					img = GetIcon (id, iconSize);
					// This may be an animation, get it
					animationFactory.TryGetValue (id, out animatedIcon);
				} else if (!string.IsNullOrEmpty (animation)) {
					string id = GetStockIdForImageSpec (addin, "animation:" + animation, iconSize);
					img = GetIcon (id, iconSize);
					// This *should* be an animation
					animationFactory.TryGetValue (id, out animatedIcon);
				}

				if (animatedIcon != null)
					AddToAnimatedIconFactory (stockId, animatedIcon);

				if (imageLoader != null)
					img.SetStreamSource (imageLoader);

				return img;

			} catch (Exception ex) {
				LoggingService.LogError (string.Format ("Error loading icon '{0}'", stockId), ex);
				return null;
			}
		}

		public static void Initialize ()
		{
			//forces static constructor to run
		}

		static Dictionary<string,Xwt.Drawing.Image> icons = new Dictionary<string, Xwt.Drawing.Image> ();

		public static Xwt.Drawing.Image GetIcon (string name, StockIconSize size)
		{
			// Converts an image spec into a real stock icon id
			name = GetStockIdForImageSpec (name, size);
			return GetIcon (name).WithSize (size);
		}

		public static Xwt.Drawing.Image WithSize (this Xwt.Drawing.Image image, StockIconSize size)
		{
			return NativeImages.Host.WithSize (image, size);
		}

		public static bool TryGetImage (ImageId imageId, out Xwt.Drawing.Image image) => TryGetImage (imageId, true, out image, out _);

		public static bool TryGetImage (ImageId imageId, bool generateDefaultIcon, out Xwt.Drawing.Image image) => TryGetImage (imageId, generateDefaultIcon, out image, out _);

		public static bool TryGetImage (ImageId imageId, bool generateDefaultIcon, out Xwt.Drawing.Image image, out string name)
		{
			var success = true;
			if (!imageIdToStockId.TryGetValue (imageId, out name)) {
				success = false;
				if (!generateDefaultIcon) {
					image = null;
					return success;
				}
				name = "gtk-missing-image";
			}
			image = GetIcon (name);
			return success;
		}

		public static void AddImage (ImageId imageId, Xwt.Drawing.Image icon)
		{
			if (Guid.Empty == imageId.Guid)
				throw new ArgumentException (nameof (imageId));
			ArgumentNullException.ThrowIfNull (icon);
			var iconId = $"{imageId.Guid};{imageId.Id}";
			imageIdToStockId.Add (imageId, iconId);
			AddIcon (iconId, icon);
		}

		public static void AddIcon (string iconId, Xwt.Drawing.Image icon)
		{
			ArgumentNullException.ThrowIfNull (iconId);
			ArgumentNullException.ThrowIfNull (icon);
			icons.Add (iconId, icon);
		}

		public static bool HasIcon (string iconId)
		{
			return icons.ContainsKey (iconId);
		}

		public static bool HasImage (ImageId imageId)
		{
			return imageIdToStockId.TryGetValue (imageId, out var iconId) && HasIcon (iconId);
		}


		public static Xwt.Drawing.Image GetIcon (string name)
		{
			return GetIcon (name, true);
		}

		public static Xwt.Drawing.Image GetIcon (string name, bool generateDefaultIcon)
		{
			name = name ?? "";

			Xwt.Drawing.Image img;
			if (icons.TryGetValue (name, out img))
				return img;

			if (string.IsNullOrEmpty (name)) {
				LoggingService.LogWarning ("Empty icon requested. Stack Trace: " + Environment.NewLine + Environment.StackTrace);
				icons [name] = img = GetMissingIcon ();
				return img;
			}

			//if an icon name begins with '#', we assume it's a hex colour
			if (name[0] == '#') {
				icons [name] = img = NativeImages.Host.CreateColorBlock (name);
				return img;
			}

			EnsureStockIconIsLoaded (name);

			// Try again since it may have already been registered
			if (icons.TryGetValue (name, out img))
				return img;

			if (generateDefaultIcon) {
				LoggingService.LogWarning ("Unknown icon: " + name);
				return GetMissingIcon ();
			}

			return icons [name] = img = Xwt.Toolkit.CurrentEngine.WrapImage (name);
		}

		static Xwt.Drawing.Image GetMissingIcon ()
		{
			Xwt.Drawing.Image img;
			if (icons.TryGetValue ("gtk-missing-image", out img))
				return img;

			EnsureStockIconIsLoaded ("gtk-missing-image");

			// Try again since it may have already been registered
			if (icons.TryGetValue ("gtk-missing-image", out img))
				return img;

			// fallback to default Gtk icon if the Gtk theme has one
			img = NativeImages.Host.GetThemeIcon ("gtk-missing-image");
			if (img != null)
				return icons ["gtk-missing-image"] = img;

			// we should never end up here, log an error
			LoggingService.LogError ("Loading gtk-missing-image icon failed. Stack Trace: " + Environment.NewLine + Environment.StackTrace);
			return CreateColorIcon ("#FF00FF");
		}

		public static Xwt.Drawing.Image GetImageResource (this RuntimeAddin addin, string resource)
		{
			var loader = new CustomImageLoader (addin);
			return Xwt.Drawing.Image.FromCustomLoader (loader, resource);
		}

		internal static void EnsureStockIconIsLoaded (string stockId)
		{
			if (string.IsNullOrEmpty (stockId))
				return;

			List<StockIconCodon> stockIcon;
			if (iconStock.TryGetValue (stockId, out stockIcon)) {
				var frames = new List<Xwt.Drawing.Image> ();
				//determine whether there's a wildcarded image
				bool hasWildcard = false;
				foreach (var i in stockIcon) {
					if (i.IconSize == StockIconSize.Invalid)
						hasWildcard = true;
				}
				//load all the images
				foreach (var i in stockIcon) {
					var si = LoadStockIcon (i, false);
					if (si != null)
						frames.Add (si);
				}
				//if there's no wildcard, find the "biggest" version and make it a wildcard
				if (!hasWildcard) {
					int biggest = 0, biggestSize = iconSizes[(int)stockIcon[0].IconSize].Width;
					for (int i = 1; i < stockIcon.Count; i++) {
						int w = iconSizes[(int)stockIcon[i].IconSize].Width;
						if (w > biggestSize) {
							biggest = i;
							biggestSize = w;
						}
					}
					//	LoggingService.LogWarning ("Stock icon '{0}' registered without wildcarded version.", stockId);
					LoadStockIcon (stockIcon[biggest], true);

				}
				// Icon loaded, it can be removed from the pending icon collection
				iconStock.Remove (stockId);

				if (frames.Count > 0)
					icons [stockId] = Xwt.Drawing.Image.CreateMultiSizeIcon (frames);
			}
		}

		static Xwt.Drawing.Image CreateColorIcon (string name)
		{
			var color = Xwt.Drawing.Color.FromName (name);
			using (var ib = new Xwt.Drawing.ImageBuilder (16, 16)) {
				ib.Context.Rectangle (0, 0, 16, 16);
				ib.Context.SetColor (color);
				ib.Context.Fill ();
				return ib.ToVectorImage ();
			}
		}

		/*
		public static string GetStockIdFromResource (RuntimeAddin addin, string id)
		{
			return InternalGetStockIdFromResource (addin, id);
		}
		 */

		public static string GetStockId (string filename)
		{
			return GetStockId (filename, StockIconSize.Invalid);
		}

		public static string GetStockId (string filename, StockIconSize iconSize)
		{
			return GetStockIdForImageSpec (filename, iconSize);
		}

		public static string GetStockId (RuntimeAddin addin, string filename)
		{
			return GetStockId (addin, filename, StockIconSize.Invalid);
		}

		public static string GetStockId (RuntimeAddin addin, string filename, StockIconSize iconSize)
		{
			return GetStockIdForImageSpec (addin, filename, iconSize);
		}

		static void AddToAnimatedIconFactory (string stockId, AnimatedIcon aicon)
		{
			animationFactory [stockId] = aicon;
		}

		static string InternalGetStockIdFromResource (RuntimeAddin addin, string id, StockIconSize size)
		{
			if (!id.StartsWith ("res:", StringComparison.Ordinal))
				return id;

			id = id.Substring (4);
			int addinId = GetAddinId (addin);
			Dictionary<string, string> hash = addinIcons[addinId];
			string stockId = "__asm" + addinId + "__" + id + "__" + size;
			if (!hash.ContainsKey (stockId)) {
				icons[stockId] = LoadStockIcon (addin, stockId, id, null, null, size, null, false);
				hash[stockId] = stockId;
			}
			return stockId;
		}

		static Stream GetResource2x (this RuntimeAddin addin, string id)
		{
			var stream = addin.GetResource (Path.GetFileNameWithoutExtension (id) + "@2x" + Path.GetExtension (id));
			if (stream == null)
				stream = addin.GetResource (id + "@2x");
			return stream;
		}

		static string InternalGetStockIdFromAnimation (RuntimeAddin addin, string id, StockIconSize size)
		{
			if (!id.StartsWith ("animation:", StringComparison.Ordinal))
				return id;

			id = id.Substring (10);
			Dictionary<string, string> hash;
			int addinId;

			if (addin != null) {
				addinId = GetAddinId (addin);
				hash = addinIcons[addinId];
			} else {
				addinId = -1;
				hash = iconSpecToStockId;
			}

			string stockId = "__asm" + addinId + "__" + id + "__" + size;
			if (!hash.ContainsKey (stockId)) {
				var aicon = new AnimatedIcon (addin, id, size);
				AddToAnimatedIconFactory (stockId, aicon);
				hash[stockId] = stockId;
				icons [stockId] = aicon.FirstFrame;
			}
			return stockId;
		}

		static int GetAddinId (RuntimeAddin addin)
		{
			int result = addins.IndexOf (addin);
			if (result == -1) {
				result = addins.Count;
				addins.Add (addin);
				addinIcons.Add (new Dictionary<string, string> ());
			}
			return result;
		}

		static string GetComposedIcon (string[] ids, StockIconSize size)
		{
			string id = string.Join ("_", ids);
			string cid;
			if (composedIcons.TryGetValue (id, out cid))
				return cid;
			var col = size == StockIconSize.Invalid ? Enum.GetValues (typeof(StockIconSize)) : new object [] { size };
			var frames = new List<Xwt.Drawing.Image> (col.Length);
			foreach (StockIconSize sz in col) {
				if (sz == StockIconSize.Invalid)
					continue;

				var parts = new List <Xwt.Drawing.Image> (ids.Length);
				for (int n = 0; n < ids.Length; n++) {
					var px = GetIcon (ids[n], sz);
					if (px == null) {
						LoggingService.LogError ("Error creating composed icon {0} at size {1}. Icon {2} is missing.", id, sz, ids[n]);
						break;
					}
					parts.Add (px);
				}

				if (parts.Count > 0)
					frames.Add (parts.Count > 1 ? Xwt.Drawing.Image.CreateComposedImage (parts) : parts[0]);
			}

			if (frames.Count == 1)
				icons[id] = frames[0];
			else if (frames.Count > 1)
				icons[id] = Xwt.Drawing.Image.CreateMultiSizeIcon (frames);
			else
				icons[id] = GetMissingIcon ();
			composedIcons[id] = id;
			return id;
		}

		static string GetStockIdForImageSpec (string filename, StockIconSize size)
		{
			return GetStockIdForImageSpec (null, filename, size);
		}

		static string GetStockIdForImageSpec (RuntimeAddin addin, string filename, StockIconSize size)
		{
			if (String.IsNullOrEmpty (filename))
				return String.Empty;
			if (filename.IndexOf ('|') == -1)
				return PrivGetStockId (addin, filename, size);

			string[] parts = filename.Split ('|');
			for (int n = 0; n < parts.Length; n++) {
				parts[n] = PrivGetStockId (addin, parts[n], size);
			}
			return GetComposedIcon (parts, size);
		}

		static string PrivGetStockId (RuntimeAddin addin, string filename, StockIconSize size)
		{
			if (addin != null && filename.StartsWith ("res:", StringComparison.Ordinal))
				return InternalGetStockIdFromResource (addin, filename, size);

			if (filename.StartsWith ("animation:", StringComparison.Ordinal))
				return InternalGetStockIdFromAnimation (addin, filename, size);

			return filename;
		}

		public static bool IsAnimation (string iconId, StockIconSize size)
		{
			EnsureStockIconIsLoaded (iconId);
			string id = GetStockIdForImageSpec (iconId, size);
			return animationFactory.ContainsKey (id);
		}

		public static AnimatedIcon GetAnimatedIcon (string iconId)
		{
			return GetAnimatedIcon (iconId, StockIconSize.Button);
		}

		public static AnimatedIcon GetAnimatedIcon (string iconId, StockIconSize size)
		{
			EnsureStockIconIsLoaded (iconId);
			string id = GetStockIdForImageSpec (iconId, size);

			AnimatedIcon aicon;
			animationFactory.TryGetValue (id, out aicon);
			return aicon;
		}

		//TODO: size-limit the in-memory cache
		//TODO: size-limit the on-disk cache
		static Dictionary<string,ImageLoader> gravatars = new Dictionary<string,ImageLoader> ();

		public static ImageLoader GetUserIcon (string email, int size, Xwt.Screen screen = null)
		{

			if (screen == null) {
				screen = Xwt.Desktop.PrimaryScreen;
			}

			//only support integer scaling for now
			var scaleFactor = (int) screen.ScaleFactor;
			size = size * scaleFactor;

			var hash = GetGravatarHash (email);
			string key = hash + "@" + size + "x" + size;

			if (scaleFactor != 1) {
				key += "x" + scaleFactor;
			}

			ImageLoader loader;
			if (!gravatars.TryGetValue (key, out loader) || (!loader.Downloading && loader.Image == null)) {
				var cacheFile = UserProfile.Current.TempDir.Combine ("Gravatars", key);
				string url = "https://www.gravatar.com/avatar/" + hash + "?d=mm&s=" + size;
				gravatars[key] = loader = new ImageLoader (cacheFile, url, scaleFactor);
			}

			return loader;
		}

		// Gravatar accepts SHA-256 e-mail hashes (MD5 is a broken algorithm, CA5351)
		static string GetGravatarHash (string email)
		{
			byte[] hash = System.Security.Cryptography.SHA256.HashData (Encoding.UTF8.GetBytes (email.Trim ().ToLowerInvariant ()));
			StringBuilder sb = StringBuilderCache.Allocate ();
			foreach (byte b in hash)
				sb.Append (b.ToString ("x2"));
			return StringBuilderCache.ReturnAndFree (sb);
		}
	}

	class CustomImageLoader : Xwt.Drawing.IImageLoader
	{
		RuntimeAddin addin;
		static Dictionary<System.Reflection.Assembly, List<string>> resources = new Dictionary<System.Reflection.Assembly, List<string>> ();

		public CustomImageLoader (RuntimeAddin addin)
		{
			this.addin = addin;
		}

		public IEnumerable<string> GetAlternativeFiles (string fileName, string baseName, string ext)
		{
			var r = addin.GetResourceInfo (fileName);

			if (!resources.TryGetValue (r.ReferencedAssembly, out var resourceList)) {
				resourceList = resources [r.ReferencedAssembly] = r.ReferencedAssembly.GetManifestResourceNames ().ToList ();
				resourceList.Sort (); // sort resources by name
			}

			return GetFinalFilelist (resourceList, baseName, ext);
		}

		IEnumerable<string> GetFinalFilelist (IEnumerable<string> source, string baseName, string ext)
		{
			foreach (var name in source) {
				if (name.StartsWith (baseName) && name.EndsWith (ext)) {
					yield return name;

					// to avoid duplicate resource entries in project files, add virtual file mappings for
					// high contrast icons in selected state.
					// note: we include the "." to ensure that we match "~dark~sel" exactly and not "~dark~sel~xyz".
					int start = baseName.Length;
					int length = name.Length - baseName.Length - ext.Length + 1;
					if (name.IndexOf ("~dark~sel.", start, length, StringComparison.Ordinal) == start ||
						name.IndexOf ("~dark~sel@2x.", start, length, StringComparison.Ordinal) == start)
					{
						var map = name.Replace ("~dark~sel", "~contrast~dark~sel");
						if (virtualMappings == null) {
							virtualMappings = new Dictionary<string, string> ();
						}
						if (!virtualMappings.ContainsKey (map)) {
							virtualMappings.Add (map, name);
						}
						yield return map;
					} else {
						// remove existing mapping if a resource with the same name exists.
						// note: we know that the source is sorted
						virtualMappings?.Remove (name);
					}
				}
			}
		}

		Dictionary<string, string> virtualMappings;

		public Stream LoadImage (string fileName)
		{
			// load original resource if a mapping exists
			if (virtualMappings != null && virtualMappings.TryGetValue (fileName, out var mapsTo))
				return addin.GetResource (mapsTo, true);
			else
				return addin.GetResource (fileName, true);
		}
	}
}
