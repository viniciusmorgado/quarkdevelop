//
// XwtEngineTests.cs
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

using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using Xwt;
using Xwt.Drawing;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class XwtEngineTests
	{
		static readonly Color Accent = Color.FromBytes (0x73, 0x50, 0xF2);

		static BitmapImage Draw (int width, int height, System.Action<Context> draw)
		{
			using var builder = new ImageBuilder (width, height);
			draw (builder.Context);
			return builder.ToBitmap ();
		}

		const string Clear = "clear";

		static string Pixel (Image image, int x, int y) => Describe (((BitmapImage)image).GetPixel (x, y));

		static string Describe (Color color) => color.Alpha == 0 ? Clear : color.ToHexString ();

		[Test]
		public async Task AFilledRectangleColorsOnlyItsAreaAsync ()
		{
			var pixels = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (20, 20, context => {
					context.Rectangle (5, 5, 10, 10);
					context.SetColor (Accent);
					context.Fill ();
				});
				return (Inside: Pixel (image, 10, 10), Outside: Pixel (image, 1, 1), image.PixelWidth, image.PixelHeight);
			});

			Assert.AreEqual (Accent.ToHexString (), pixels.Inside);
			Assert.AreEqual (Clear, pixels.Outside);
			Assert.AreEqual ((20.0, 20.0), (pixels.PixelWidth, pixels.PixelHeight));
		}

		[Test]
		public async Task AStrokedPathIsDrawnAlongItsLineAsync ()
		{
			var pixels = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (20, 20, context => {
					context.MoveTo (0, 10);
					context.LineTo (20, 10);
					context.SetLineWidth (4);
					context.SetColor (Colors.Black);
					context.Stroke ();
				});
				return (OnLine: Pixel (image, 10, 10), AwayFromLine: Pixel (image, 10, 2));
			});

			Assert.AreEqual (Colors.Black.ToHexString (), pixels.OnLine);
			Assert.AreEqual (Clear, pixels.AwayFromLine);
		}

		[Test]
		public async Task SaveAndRestoreUndoATranslationAsync ()
		{
			var pixels = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (20, 20, context => {
					context.Save ();
					context.Translate (10, 10);
					context.Rectangle (0, 0, 10, 10);
					context.SetColor (Colors.Red);
					context.Fill ();
					context.Restore ();
					context.Rectangle (0, 0, 5, 5);
					context.SetColor (Colors.Blue);
					context.Fill ();
				});
				return (Translated: Pixel (image, 15, 15), Restored: Pixel (image, 2, 2), Between: Pixel (image, 7, 7));
			});

			Assert.AreEqual (Colors.Red.ToHexString (), pixels.Translated);
			Assert.AreEqual (Colors.Blue.ToHexString (), pixels.Restored);
			Assert.AreEqual (Clear, pixels.Between);
		}

		[Test]
		public async Task AnImageDrawnIntoAnotherKeepsItsPixelsAsync ()
		{
			var pixel = await ModernTestSession.OnUiThreadAsync (() => {
				var square = Draw (4, 4, context => {
					context.Rectangle (0, 0, 4, 4);
					context.SetColor (Accent);
					context.Fill ();
				});
				var image = Draw (12, 12, context => context.DrawImage (square, 8, 8));
				return (Drawn: Pixel (image, 10, 10), Empty: Pixel (image, 2, 2));
			});

			Assert.AreEqual (Accent.ToHexString (), pixel.Drawn);
			Assert.AreEqual (Clear, pixel.Empty);
		}

		[Test]
		public async Task PngImagesRoundTripThroughAStreamAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (6, 3, context => {
					context.Rectangle (0, 0, 3, 3);
					context.SetColor (Colors.Red);
					context.Fill ();
				});
				using var stream = new MemoryStream ();
				image.Save (stream, ImageFileType.Png);
				stream.Position = 0;
				var loaded = Image.FromStream (stream);
				return (loaded.Size, Left: Pixel (loaded.ToBitmap (), 1, 1), Right: Pixel (loaded.ToBitmap (), 4, 1));
			});

			Assert.AreEqual (new Size (6, 3), result.Size);
			Assert.AreEqual (Colors.Red.ToHexString (), result.Left);
			Assert.AreEqual (Clear, result.Right);
		}

		[Test]
		public async Task BitmapsCanBeCroppedAndEditedPixelByPixelAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (10, 10, context => {
					context.Rectangle (5, 0, 5, 10);
					context.SetColor (Colors.Green);
					context.Fill ();
				});
				var cropped = image.Crop (new Rectangle (5, 0, 5, 5));
				var copy = (BitmapImage)cropped.ToBitmap ();
				copy.SetPixel (0, 0, Colors.Yellow);
				return (cropped.Size, Corner: Describe (copy.GetPixel (0, 0)), Interior: Describe (copy.GetPixel (4, 4)));
			});

			Assert.AreEqual (new Size (5, 5), result.Size);
			Assert.AreEqual (Colors.Yellow.ToHexString (), result.Corner);
			Assert.AreEqual (Colors.Green.ToHexString (), result.Interior);
		}

		[Test]
		public async Task CustomDrawnImagesRenderAtTheRequestedSizeAndScaleAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var drawn = new DrawnSquare ().WithSize (8, 8);
				var bitmap = (BitmapImage)drawn.ToBitmap (2);
				return (bitmap.PixelWidth, bitmap.PixelHeight, Pixel: Describe (bitmap.GetPixel (3, 3)));
			});

			Assert.AreEqual ((16.0, 16.0), (result.PixelWidth, result.PixelHeight));
			Assert.AreEqual (Colors.Blue.ToHexString (), result.Pixel);
		}

		[Test]
		public async Task ImagesWithAlphaAreRenderedTranslucentAsync ()
		{
			var alpha = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (4, 4, context => {
					context.Rectangle (0, 0, 4, 4);
					context.SetColor (Colors.Black);
					context.Fill ();
				});
				return ((BitmapImage)image.WithAlpha (0.5).ToBitmap ()).GetPixel (2, 2).Alpha;
			});

			Assert.AreEqual (0.5, alpha, 0.01);
		}

		[Test]
		public async Task XwtImagesBecomeCachedAvaloniaBitmapsAtTheRenderScaleAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (16, 16, context => {
					context.Rectangle (0, 0, 16, 16);
					context.SetColor (Accent);
					context.Fill ();
				});
				var first = Drawing.XwtImages.ToAvalonia (image, 16);
				var second = Drawing.XwtImages.ToAvalonia (image, 16);
				var larger = Drawing.XwtImages.ToAvalonia (image, 24);
				return (Same: ReferenceEquals (first, second), first.PixelSize.Width, LargerWidth: larger.PixelSize.Width, Null: Drawing.XwtImages.ToAvalonia (null, 16) == null);
			});

			Assert.IsTrue (result.Same);
			Assert.AreEqual (16 * Drawing.XwtImages.RenderScale, result.Width);
			Assert.AreEqual (24 * Drawing.XwtImages.RenderScale, result.LargerWidth);
			Assert.IsTrue (result.Null);
		}

		[Test]
		public async Task FontsKeepTheirFamilySizeAndWeightAsync ()
		{
			var font = await ModernTestSession.OnUiThreadAsync (() => {
				var bold = Font.FromName ("Inter Bold 12");
				var larger = bold.WithSize (14);
				return (bold.Family, bold.Size, bold.Weight, LargerSize: larger.Size, LargerFamily: larger.Family, Default: Font.SystemFont.Family, Monospace: Font.SystemMonospaceFont.Family);
			});

			Assert.AreEqual ("Inter", font.Family);
			Assert.AreEqual (12, font.Size);
			Assert.AreEqual (FontWeight.Bold, font.Weight);
			Assert.AreEqual (14, font.LargerSize);
			Assert.AreEqual ("Inter", font.LargerFamily);
			Assert.AreEqual (Drawing.SkiaFontBackendHandler.UserInterfaceFamily, font.Default);
			Assert.AreEqual (Drawing.SkiaFontBackendHandler.CodeFamily, font.Monospace);
		}

		[Test]
		public async Task TextLayoutsMeasureAndLocateTheirCharactersAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var font = Font.FromName ("Inter 12");
				var shortText = new TextLayout { Font = font, Text = "Hello" };
				var longText = new TextLayout { Font = font, Text = "Hello, World" };
				var third = shortText.GetCoordinateFromIndex (3);
				return (Short: shortText.GetSize (), Long: longText.GetSize (), ThirdX: third.X, Index: shortText.GetIndexFromCoordinates (third.X + 0.5, 1), Baseline: shortText.Baseline);
			});

			Assert.Greater (result.Short.Width, 0);
			Assert.Greater (result.Long.Width, result.Short.Width);
			Assert.AreEqual (result.Short.Height, result.Long.Height, 0.01);
			Assert.Greater (result.ThirdX, 0);
			Assert.AreEqual (3, result.Index);
			Assert.That (result.Baseline, Is.GreaterThan (0).And.LessThan (result.Short.Height));
		}

		[Test]
		public async Task TextIsDrawnWithTheContextColorAsync ()
		{
			var painted = await ModernTestSession.OnUiThreadAsync (() => {
				var image = Draw (40, 20, context => {
					context.SetColor (Colors.Black);
					context.DrawTextLayout (new TextLayout { Font = Font.FromName ("Inter 12"), Text = "MMMM" }, 0, 0);
				});
				var count = 0;
				for (var x = 0; x < 40; x++)
					for (var y = 0; y < 20; y++)
						if (image.GetPixel (x, y).Alpha > 0.5)
							count++;
				return count;
			});

			Assert.Greater (painted, 20);
		}

		[Test]
		public async Task PathsKnowWhetherAPointIsInsideAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var path = new DrawingPath ();
				path.Arc (10, 10, 5, 0, 360);
				return (Center: path.IsPointInFill (10, 10), Outside: path.IsPointInFill (1, 1));
			});

			Assert.IsTrue (result.Center);
			Assert.IsFalse (result.Outside);
		}

		sealed class DrawnSquare : DrawingImage
		{
			protected override void OnDraw (Context ctx, Rectangle bounds)
			{
				ctx.Rectangle (bounds);
				ctx.SetColor (Colors.Blue);
				ctx.Fill ();
			}
		}
	}
}
