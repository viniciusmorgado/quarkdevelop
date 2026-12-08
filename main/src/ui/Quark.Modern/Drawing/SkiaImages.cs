//
// SkiaImages.cs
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
using System.Linq;
using SkiaSharp;
using Xwt;
using Xwt.Backends;
using Xwt.Drawing;

namespace Quark.Modern.Drawing
{
	abstract class SkiaImage
	{
		public abstract Size Size { get; }

		public abstract SKBitmap Render (double width, double height, double scaleFactor, ImageDescription description, Toolkit toolkit);
	}

	sealed class BitmapImage : SkiaImage
	{
		public BitmapImage (SKBitmap bitmap, double scaleFactor = 1)
		{
			Bitmap = bitmap;
			ScaleFactor = scaleFactor;
		}

		public SKBitmap Bitmap { get; }

		public double ScaleFactor { get; }

		public override Size Size => new Size (Bitmap.Width / ScaleFactor, Bitmap.Height / ScaleFactor);

		public override SKBitmap Render (double width, double height, double scaleFactor, ImageDescription description, Toolkit toolkit)
		{
			int pixelWidth = Math.Max (1, (int)Math.Round (width * scaleFactor));
			int pixelHeight = Math.Max (1, (int)Math.Round (height * scaleFactor));
			if (pixelWidth == Bitmap.Width && pixelHeight == Bitmap.Height)
				return Bitmap;
			return Bitmap.Resize (new SKImageInfo (pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul), new SKSamplingOptions (SKCubicResampler.Mitchell));
		}
	}

	sealed class MultiResolutionImage : SkiaImage
	{
		readonly BitmapImage[] images;

		public MultiResolutionImage (IEnumerable<BitmapImage> images)
		{
			this.images = images.ToArray ();
		}

		public override Size Size => images[0].Size;

		public override SKBitmap Render (double width, double height, double scaleFactor, ImageDescription description, Toolkit toolkit)
		{
			var best = images.OrderBy (i => Math.Abs (i.ScaleFactor - scaleFactor)).First ();
			return best.Render (width, height, scaleFactor, description, toolkit);
		}
	}

	sealed class MultiSizeIcon : SkiaImage
	{
		readonly SkiaImage[] images;

		public MultiSizeIcon (IEnumerable<SkiaImage> images)
		{
			this.images = images.ToArray ();
		}

		public override Size Size => images[0].Size;

		public override SKBitmap Render (double width, double height, double scaleFactor, ImageDescription description, Toolkit toolkit)
		{
			var best = images.OrderBy (i => i.Size.Width >= width ? i.Size.Width - width : 10000 + width - i.Size.Width).First ();
			return best.Render (width, height, scaleFactor, description, toolkit);
		}
	}

	sealed class CustomDrawnImage : SkiaImage
	{
		readonly ImageDrawCallback callback;

		public CustomDrawnImage (ImageDrawCallback callback)
		{
			this.callback = callback;
		}

		public override Size Size => new Size (16, 16);

		public override SKBitmap Render (double width, double height, double scaleFactor, ImageDescription description, Toolkit toolkit)
		{
			int pixelWidth = Math.Max (1, (int)Math.Ceiling (width * scaleFactor));
			int pixelHeight = Math.Max (1, (int)Math.Ceiling (height * scaleFactor));
			var bitmap = new SKBitmap (new SKImageInfo (pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
			using (var canvas = new SKCanvas (bitmap)) {
				canvas.Clear (SKColors.Transparent);
				canvas.Scale ((float)scaleFactor);
				var context = new SkiaContext (canvas, scaleFactor);
				callback (context, new Rectangle (0, 0, width, height), description, toolkit);
			}
			return bitmap;
		}
	}

	sealed class SkiaImageBackendHandler : ImageBackendHandler
	{
		public override object LoadFromStream (Stream stream)
		{
			using var memory = new MemoryStream ();
			stream.CopyTo (memory);
			memory.Position = 0;
			var bitmap = SKBitmap.Decode (memory) ?? throw new InvalidOperationException ("The image could not be decoded.");
			return new BitmapImage (bitmap);
		}

		public override object CreateCustomDrawn (ImageDrawCallback drawCallback)
		{
			return new CustomDrawnImage (drawCallback);
		}

		public override object CreateMultiResolutionImage (IEnumerable<object> images)
		{
			var list = images.Cast<SkiaImage> ().ToList ();
			var reference = list[0].Size;
			return new MultiResolutionImage (list.Select (i => i is BitmapImage b
				? new BitmapImage (b.Bitmap, b.Bitmap.Width / reference.Width)
				: new BitmapImage (i.Render (reference.Width, reference.Height, 1, default, ApplicationContext.Toolkit))));
		}

		public override object CreateMultiSizeIcon (IEnumerable<object> images)
		{
			return new MultiSizeIcon (images.Cast<SkiaImage> ());
		}

		public override void SaveToStream (object backend, Stream stream, ImageFileType fileType)
		{
			var bitmap = ((SkiaImage)backend).Render (((SkiaImage)backend).Size.Width, ((SkiaImage)backend).Size.Height, 1, default, ApplicationContext.Toolkit);
			var format = fileType switch {
				ImageFileType.Jpeg => SKEncodedImageFormat.Jpeg,
				ImageFileType.Bmp => SKEncodedImageFormat.Bmp,
				_ => SKEncodedImageFormat.Png,
			};
			bitmap.Encode (stream, format, 100);
		}

		public override Image GetStockIcon (string id)
		{
			return ApplicationContext.Toolkit.WrapImage (new BitmapImage (new SKBitmap (16, 16)));
		}

		public override bool IsBitmap (object handle) => handle is BitmapImage;

		public override object ConvertToBitmap (ImageDescription idesc, double scaleFactor, ImageFormat format)
		{
			var image = (SkiaImage)idesc.Backend;
			var size = idesc.Size.IsZero ? image.Size : idesc.Size;
			var rendered = image.Render (size.Width, size.Height, scaleFactor, idesc, ApplicationContext.Toolkit);
			if (idesc.Alpha < 1 && idesc.Alpha > 0)
				rendered = WithAlpha (rendered, idesc.Alpha);
			return new BitmapImage (rendered, scaleFactor);
		}

		static SKBitmap WithAlpha (SKBitmap source, double alpha)
		{
			var result = new SKBitmap (source.Info);
			using var canvas = new SKCanvas (result);
			canvas.Clear (SKColors.Transparent);
			using var paint = new SKPaint { Color = SKColors.White.WithAlpha ((byte)(alpha * 255)) };
			canvas.DrawBitmap (source, 0, 0, paint);
			return result;
		}

		public override bool HasMultipleSizes (object handle) => handle is MultiSizeIcon;

		public override Size GetSize (object handle) => handle is BitmapImage image ? new Size (image.Bitmap.Width, image.Bitmap.Height) : ((SkiaImage)handle).Size;

		public override Size GetSize (string file)
		{
			using var codec = SKCodec.Create (file);
			return codec == null ? Size.Zero : new Size (codec.Info.Width, codec.Info.Height);
		}

		public override object CopyBitmap (object handle) => new BitmapImage (((BitmapImage)handle).Bitmap.Copy (), ((BitmapImage)handle).ScaleFactor);

		public override void CopyBitmapArea (object srcHandle, int srcX, int srcY, int width, int height, object destHandle, int destX, int destY)
		{
			var source = ((BitmapImage)srcHandle).Bitmap;
			var destination = ((BitmapImage)destHandle).Bitmap;
			using var canvas = new SKCanvas (destination);
			canvas.DrawBitmap (source, new SKRect (srcX, srcY, srcX + width, srcY + height), new SKRect (destX, destY, destX + width, destY + height));
		}

		public override object CropBitmap (object handle, int srcX, int srcY, int width, int height)
		{
			var source = ((BitmapImage)handle).Bitmap;
			var result = new SKBitmap (width, height);
			source.ExtractSubset (result, new SKRectI (srcX, srcY, srcX + width, srcY + height));
			return new BitmapImage (result.Copy ());
		}

		public override void SetBitmapPixel (object handle, int x, int y, Color color)
		{
			((BitmapImage)handle).Bitmap.SetPixel (x, y, color.ToSkia ());
		}

		public override Color GetBitmapPixel (object handle, int x, int y)
		{
			var c = ((BitmapImage)handle).Bitmap.GetPixel (x, y);
			return Color.FromBytes (c.Red, c.Green, c.Blue, c.Alpha);
		}
	}

	static class SkiaColors
	{
		public static SKColor ToSkia (this Color color)
		{
			return new SKColor ((byte)(color.Red * 255), (byte)(color.Green * 255), (byte)(color.Blue * 255), (byte)(color.Alpha * 255));
		}
	}
}
