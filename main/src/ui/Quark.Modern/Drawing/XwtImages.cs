//
// XwtImages.cs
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
using System.IO;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Xwt;

namespace Quark.Modern.Drawing
{
	static class XwtImages
	{
		static readonly ConditionalWeakTable<Xwt.Drawing.Image, Dictionary<int, Bitmap>> cache = new ConditionalWeakTable<Xwt.Drawing.Image, Dictionary<int, Bitmap>> ();

		public static double RenderScale { get; set; } = 2;

		public static Bitmap ToAvalonia (Xwt.Drawing.Image image, double size)
		{
			if (image == null)
				return null;
			var key = (int)Math.Round (size * RenderScale);
			var entries = cache.GetOrCreateValue (image);
			lock (entries) {
				if (!entries.TryGetValue (key, out var bitmap)) {
					bitmap = Render (image, size);
					entries[key] = bitmap;
				}
				return bitmap;
			}
		}

		static Bitmap Render (Xwt.Drawing.Image image, double size)
		{
			var rendered = image.WithSize (size).ToBitmap (RenderScale);
			var backend = (BitmapImage)Toolkit.GetBackend (rendered);
			using var data = SKImage.FromBitmap (backend.Bitmap).Encode (SKEncodedImageFormat.Png, 100);
			using var stream = new MemoryStream ();
			data.SaveTo (stream);
			stream.Position = 0;
			return new Bitmap (stream);
		}
	}
}
