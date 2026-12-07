// 
// FontServiceGtk.cs
//  
// Author:
//       Mike Krüger <mkrueger@novell.com>
// 
// Copyright (c) 2010 Novell, Inc (http://www.novell.com)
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
using System.Runtime.CompilerServices;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;
using Pango;
#if MAC
using AppKit;
#endif

namespace Quark.Gtk.Fonts
{
	using MonoDevelop.Ide.Fonts;
	using MonoDevelop.Ide;

	public static class FontServiceGtkExtensions
	{
		sealed class FontCache
		{
			public readonly Dictionary<string, FontDescription> LoadedFonts = new Dictionary<string, FontDescription> ();
			public string MonospaceFontName;
			public FontDescription MonospaceFont;
		}

		static readonly ConditionalWeakTable<FontService, FontCache> caches = new ConditionalWeakTable<FontService, FontCache> ();

		static FontCache GetCache (FontService service)
		{
			return caches.GetValue (service, s => {
				var cache = new FontCache ();
				s.FontInvalidated += name => cache.LoadedFonts.Remove (name);
				return cache;
			});
		}

		static FontDescription GetMonospaceFont (FontService service)
		{
			var cache = GetCache (service);
			if (cache.MonospaceFont == null || cache.MonospaceFontName != service.MonospaceFontName) {
				cache.MonospaceFontName = service.MonospaceFontName;
				cache.MonospaceFont = FontDescription.FromString (cache.MonospaceFontName);
			}
			return cache.MonospaceFont;
		}

		static FontDescription LoadFont (FontService service, string name)
		{
			var fontName = service.FilterFontName (name);
			return FontDescription.FromString (fontName);
		}

		extension(FontService service)
		{
			public FontDescription MonospaceFont => GetMonospaceFont (service);

			public FontDescription SansFont => MonoDevelop.Ide.Gui.Styles.DefaultFont;

			[Obsolete ("Use MonospaceFont")]
			public FontDescription DefaultMonospaceFontDescription => GetMonospaceFont (service);

			public FontDescription GetFontDescription (string name, bool createDefaultFont = true)
			{
				var loadedFonts = GetCache (service).LoadedFonts;
				if (loadedFonts.TryGetValue (name, out var value))
					return value;
				return loadedFonts[name] = LoadFont (service, service.GetUnderlyingFontName (name));
			}

			internal ConfigurationProperty<FontDescription> GetFontProperty (string name)
			{
				return new FontConfigurationProperty (name);
			}
		}

	}

	public static class IdePreferencesFontExtensions
	{
		sealed class PadFonts
		{
			public readonly Lazy<ConfigurationProperty<FontDescription>> Pad = new Lazy<ConfigurationProperty<FontDescription>> (() => IdeServices.FontService.GetFontProperty ("Pad"));
			public readonly Lazy<ConfigurationProperty<FontDescription>> OutputPad = new Lazy<ConfigurationProperty<FontDescription>> (() => IdeServices.FontService.GetFontProperty ("OutputPad"));
		}

		static readonly ConditionalWeakTable<IdePreferences, PadFonts> padFonts = new ConditionalWeakTable<IdePreferences, PadFonts> ();

		extension(IdePreferences preferences)
		{
			public ConfigurationProperty<FontDescription> CustomPadFont => padFonts.GetOrCreateValue (preferences).Pad.Value;

			public ConfigurationProperty<FontDescription> CustomOutputPadFont => padFonts.GetOrCreateValue (preferences).OutputPad.Value;
		}
	}

	class FontConfigurationProperty : ConfigurationProperty<FontDescription>
	{
		string name;

		public FontConfigurationProperty (string name)
		{
			this.name = name;
			IdeServices.FontService.RegisterFontChangedCallback (name, OnChanged);
		}

		protected override FontDescription OnGetValue ()
		{
			return IdeServices.FontService.GetFontDescription (name);
		}

		protected override bool OnSetValue (FontDescription value)
		{
			IdeServices.FontService.SetFont (name, value.ToString ());
			return true;
		}
	}

	public static class FontExtensions
	{
		public static FontDescription CopyModified (this FontDescription font, double? scale = null, Pango.Weight? weight = null)
		{
			font = font.Copy ();

			if (scale.HasValue)
				Scale (font, scale.Value);

			if (weight.HasValue)
				font.Weight = weight.Value;

			return font;
		}
		public static FontDescription CopyModified (this FontDescription font, int absoluteResize, Pango.Weight? weight = null)
		{
			font = font.Copy ();

			ResizeAbsolute (font, absoluteResize);

			if (weight.HasValue)
				font.Weight = weight.Value;

			return font;
		}

		static void Scale (FontDescription font, double scale)
		{
			if (font.SizeIsAbsolute) {
				font.AbsoluteSize = scale * font.Size;
			} else {
				var size = font.Size;
				if (size == 0)
					size = (int)(10 * Pango.Scale.PangoScale);
				font.Size = (int)(Pango.Scale.PangoScale * (int)(scale * size / Pango.Scale.PangoScale));
			}
		}

		static void ResizeAbsolute (FontDescription font, int pt)
		{
			if (font.SizeIsAbsolute) {
				font.AbsoluteSize = font.Size + pt;
			} else {
				var size = font.Size;
				if (size == 0)
					size = (int)((10 + pt) * Pango.Scale.PangoScale);
				font.Size = (int)(Pango.Scale.PangoScale * (int)(pt + size / Pango.Scale.PangoScale));
			}
		}

		public static FontDescription ToPangoFont (this Xwt.Drawing.Font font)
		{
			var backend = Xwt.Toolkit.GetBackend (font) as FontDescription;
			if (backend != null)
				return backend.Copy ();
			var description = FontDescription.FromString (font.Family + " " + font.Size);
			description.Weight = (Pango.Weight)font.Weight;
			description.Style = (Pango.Style)font.Style;
			description.Stretch = (Pango.Stretch)font.Stretch;
			return description;
		}
#if MAC
		public static NSFont ToNSFont (this Xwt.Drawing.Font font)
		{
			if (Xwt.Toolkit.GetBackend (font) is Xwt.Mac.FontData fontData)
				return fontData.Font;
			NSFont result = null;
			Xwt.Toolkit.NativeEngine.Invoke (() => {
				var nativeXwtFont = Xwt.Drawing.Font.FromName (font.ToString ());
				if (Xwt.Toolkit.GetBackend (nativeXwtFont) is Xwt.Mac.FontData fontData)
					result = fontData.Font;
			});
			return result;
		}
#endif

		public static Xwt.Drawing.Font ToXwtFont (this FontDescription font)
		{
			return font.ToXwtFont (null);
		}

		public static Xwt.Drawing.Font ToXwtFont (this FontDescription font, Xwt.Toolkit withToolkit)
		{
			var toolkit = withToolkit ?? Xwt.Toolkit.CurrentEngine;

			Xwt.Drawing.Font xwtFont = null;
			toolkit.Invoke (() => {
				xwtFont = Xwt.Drawing.Font.FromName (font.Family + " " + (int)(font.Size / Pango.Scale.PangoScale))
					.WithWeight ((Xwt.Drawing.FontWeight)font.Weight)
					.WithStyle ((Xwt.Drawing.FontStyle)font.Style)
					.WithStretch ((Xwt.Drawing.FontStretch)font.Stretch);
			});
			return xwtFont;
		}
	}
}
