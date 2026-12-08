//
// SkiaContext.cs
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
using SkiaSharp;
using Xwt;
using Xwt.Backends;
using Xwt.Drawing;

namespace Quark.Modern.Drawing
{
	class SkiaPath
	{
		public SKPath Path { get; set; } = new SKPath ();
	}

	sealed class SkiaContext : SkiaPath
	{
		readonly Stack<State> saved = new Stack<State> ();

		public SkiaContext (SKCanvas canvas, double scaleFactor)
		{
			Canvas = canvas;
			ScaleFactor = scaleFactor;
		}

		public SKCanvas Canvas { get; }

		public double ScaleFactor { get; }

		public State Current { get; set; } = new State ();

		public StyleSet Styles { get; set; }

		public void Save ()
		{
			saved.Push (Current.Clone ());
			Canvas.Save ();
		}

		public void Restore ()
		{
			if (saved.Count > 0)
				Current = saved.Pop ();
			Canvas.Restore ();
		}

		public SKPaint CreatePaint (SKPaintStyle style)
		{
			var paint = new SKPaint {
				IsAntialias = true,
				Style = style,
				Color = Current.Color.WithAlpha ((byte)(Current.Color.Alpha * Current.GlobalAlpha)),
				StrokeWidth = (float)Current.LineWidth,
				StrokeCap = SKStrokeCap.Butt,
			};
			if (Current.Dash != null && Current.Dash.Length > 0 && style == SKPaintStyle.Stroke)
				paint.PathEffect = SKPathEffect.CreateDash (Array.ConvertAll (Current.Dash, d => (float)d), (float)Current.DashOffset);
			if (Current.Shader != null)
				paint.Shader = Current.Shader;
			return paint;
		}

		public sealed class State
		{
			public SKColor Color = SKColors.Black;
			public double LineWidth = 1;
			public double[] Dash;
			public double DashOffset;
			public double GlobalAlpha = 1;
			public SKShader Shader;

			public State Clone () => (State)MemberwiseClone ();
		}
	}

	sealed class SkiaImageBuilder
	{
		public SkiaImageBuilder (int width, int height)
		{
			Bitmap = new SKBitmap (new SKImageInfo (Math.Max (1, width), Math.Max (1, height), SKColorType.Rgba8888, SKAlphaType.Premul));
			Canvas = new SKCanvas (Bitmap);
			Canvas.Clear (SKColors.Transparent);
		}

		public SKBitmap Bitmap { get; }

		public SKCanvas Canvas { get; }
	}

	sealed class SkiaImageBuilderBackendHandler : ImageBuilderBackendHandler
	{
		public override object CreateImageBuilder (int width, int height, ImageFormat format) => new SkiaImageBuilder (width, height);

		public override object CreateContext (object backend) => new SkiaContext (((SkiaImageBuilder)backend).Canvas, 1);

		public override object CreateImage (object backend)
		{
			var builder = (SkiaImageBuilder)backend;
			builder.Canvas.Flush ();
			return new BitmapImage (builder.Bitmap.Copy ());
		}

		public override void Dispose (object backend)
		{
			var builder = (SkiaImageBuilder)backend;
			builder.Canvas.Dispose ();
			builder.Bitmap.Dispose ();
		}
	}

	class SkiaPathBackendHandler : DrawingPathBackendHandler
	{
		static SKPath P (object backend) => ((SkiaPath)backend).Path;

		static SKRect Oval (double xc, double yc, double radius) => new SKRect ((float)(xc - radius), (float)(yc - radius), (float)(xc + radius), (float)(yc + radius));

		public override void Arc (object backend, double xc, double yc, double radius, double angle1, double angle2)
		{
			while (angle2 < angle1)
				angle2 += 360;
			AddArc (P (backend), Oval (xc, yc, radius), angle1, angle2 - angle1);
		}

		public override void ArcNegative (object backend, double xc, double yc, double radius, double angle1, double angle2)
		{
			while (angle2 > angle1)
				angle2 -= 360;
			AddArc (P (backend), Oval (xc, yc, radius), angle1, angle2 - angle1);
		}

		static void AddArc (SKPath path, SKRect oval, double start, double sweep)
		{
			sweep = Math.Clamp (sweep, -360, 360);
			var fullTurn = Math.Abs (sweep) == 360;
			var step = fullTurn ? sweep / 2 : sweep;
			path.ArcTo (oval, (float)start, (float)step, path.IsEmpty);
			if (fullTurn)
				path.ArcTo (oval, (float)(start + step), (float)step, false);
		}

		public override void ClosePath (object backend) => P (backend).Close ();

		public override void CurveTo (object backend, double x1, double y1, double x2, double y2, double x3, double y3) =>
			P (backend).CubicTo ((float)x1, (float)y1, (float)x2, (float)y2, (float)x3, (float)y3);

		public override void LineTo (object backend, double x, double y) => P (backend).LineTo ((float)x, (float)y);

		public override void MoveTo (object backend, double x, double y) => P (backend).MoveTo ((float)x, (float)y);

		public override void Rectangle (object backend, double x, double y, double width, double height) =>
			P (backend).AddRect (new SKRect ((float)x, (float)y, (float)(x + width), (float)(y + height)));

		public override void RelCurveTo (object backend, double dx1, double dy1, double dx2, double dy2, double dx3, double dy3) =>
			P (backend).RCubicTo ((float)dx1, (float)dy1, (float)dx2, (float)dy2, (float)dx3, (float)dy3);

		public override void RelLineTo (object backend, double dx, double dy) => P (backend).RLineTo ((float)dx, (float)dy);

		public override void RelMoveTo (object backend, double dx, double dy) => P (backend).RMoveTo ((float)dx, (float)dy);

		public override object CreatePath () => new SkiaPath ();

		public override object CopyPath (object backend) => new SkiaPath { Path = new SKPath (P (backend)) };

		public override void AppendPath (object backend, object otherBackend) => P (backend).AddPath (P (otherBackend));

		public override bool IsPointInFill (object backend, double x, double y) => P (backend).Contains ((float)x, (float)y);

		public override void Dispose (object backend)
		{
			if (backend is SkiaPath path && backend is not SkiaContext)
				path.Path.Dispose ();
		}
	}

	sealed class SkiaContextBackendHandler : ContextBackendHandler
	{
		readonly SkiaPathBackendHandler paths = new SkiaPathBackendHandler ();

		static SkiaContext C (object backend) => (SkiaContext)backend;

		public override void Arc (object backend, double xc, double yc, double radius, double angle1, double angle2) => paths.Arc (backend, xc, yc, radius, angle1, angle2);

		public override void ArcNegative (object backend, double xc, double yc, double radius, double angle1, double angle2) => paths.ArcNegative (backend, xc, yc, radius, angle1, angle2);

		public override void ClosePath (object backend) => paths.ClosePath (backend);

		public override void CurveTo (object backend, double x1, double y1, double x2, double y2, double x3, double y3) => paths.CurveTo (backend, x1, y1, x2, y2, x3, y3);

		public override void LineTo (object backend, double x, double y) => paths.LineTo (backend, x, y);

		public override void MoveTo (object backend, double x, double y) => paths.MoveTo (backend, x, y);

		public override void Rectangle (object backend, double x, double y, double width, double height) => paths.Rectangle (backend, x, y, width, height);

		public override void RelCurveTo (object backend, double dx1, double dy1, double dx2, double dy2, double dx3, double dy3) => paths.RelCurveTo (backend, dx1, dy1, dx2, dy2, dx3, dy3);

		public override void RelLineTo (object backend, double dx, double dy) => paths.RelLineTo (backend, dx, dy);

		public override void RelMoveTo (object backend, double dx, double dy) => paths.RelMoveTo (backend, dx, dy);

		public override object CreatePath () => paths.CreatePath ();

		public override object CopyPath (object backend) => paths.CopyPath (backend);

		public override void AppendPath (object backend, object otherBackend) => paths.AppendPath (backend, otherBackend);

		public override bool IsPointInFill (object backend, double x, double y) => paths.IsPointInFill (backend, x, y);

		public override void Save (object backend) => C (backend).Save ();

		public override void Restore (object backend) => C (backend).Restore ();

		public override void Clip (object backend)
		{
			ClipPreserve (backend);
			NewPath (backend);
		}

		public override void ClipPreserve (object backend) => C (backend).Canvas.ClipPath (C (backend).Path, SKClipOperation.Intersect, true);

		public override void Fill (object backend)
		{
			FillPreserve (backend);
			NewPath (backend);
		}

		public override void FillPreserve (object backend)
		{
			using var paint = C (backend).CreatePaint (SKPaintStyle.Fill);
			C (backend).Canvas.DrawPath (C (backend).Path, paint);
		}

		public override void NewPath (object backend) => C (backend).Path = new SKPath ();

		public override void Stroke (object backend)
		{
			StrokePreserve (backend);
			NewPath (backend);
		}

		public override void StrokePreserve (object backend)
		{
			using var paint = C (backend).CreatePaint (SKPaintStyle.Stroke);
			C (backend).Canvas.DrawPath (C (backend).Path, paint);
		}

		public override void SetColor (object backend, Color color)
		{
			C (backend).Current.Color = color.ToSkia ();
			C (backend).Current.Shader = null;
		}

		public override void SetLineWidth (object backend, double width) => C (backend).Current.LineWidth = width;

		public override void SetLineDash (object backend, double offset, params double[] pattern)
		{
			C (backend).Current.Dash = pattern;
			C (backend).Current.DashOffset = offset;
		}

		public override void SetPattern (object backend, object p) => C (backend).Current.Shader = p as SKShader;

		public override void DrawTextLayout (object backend, TextLayout layout, double x, double y)
		{
			var text = (SkiaTextLayout)Toolkit.GetBackend (layout);
			text.Draw (C (backend).Canvas, C (backend).Current.Color.WithAlpha ((byte)(C (backend).Current.Color.Alpha * C (backend).Current.GlobalAlpha)), x, y);
		}

		public override void DrawImage (object backend, ImageDescription img, double x, double y)
		{
			DrawImage (backend, img, new Rectangle (0, 0, img.Size.Width, img.Size.Height), new Rectangle (x, y, img.Size.Width, img.Size.Height));
		}

		public override void DrawImage (object backend, ImageDescription img, Rectangle srcRect, Rectangle destRect)
		{
			var context = C (backend);
			var image = (SkiaImage)img.Backend;
			var size = img.Size.IsZero ? image.Size : img.Size;
			var scale = Math.Max (1, context.Canvas.TotalMatrix.ScaleX);
			var bitmap = image.Render (size.Width, size.Height, scale, img, ApplicationContext.Toolkit);
			var sx = bitmap.Width / size.Width;
			var sy = bitmap.Height / size.Height;
			var source = new SKRect ((float)(srcRect.X * sx), (float)(srcRect.Y * sy), (float)(srcRect.Right * sx), (float)(srcRect.Bottom * sy));
			var destination = new SKRect ((float)destRect.X, (float)destRect.Y, (float)destRect.Right, (float)destRect.Bottom);
			var alpha = (img.Alpha <= 0 ? 1 : img.Alpha) * context.Current.GlobalAlpha;
			using var paint = new SKPaint { Color = SKColors.White.WithAlpha ((byte)(alpha * 255)) };
			using var skImage = SKImage.FromBitmap (bitmap);
			context.Canvas.DrawImage (skImage, source, destination, new SKSamplingOptions (SKFilterMode.Linear, SKMipmapMode.None), paint);
		}

		public override void Rotate (object backend, double angle) => C (backend).Canvas.RotateDegrees ((float)angle);

		public override void Scale (object backend, double scaleX, double scaleY) => C (backend).Canvas.Scale ((float)scaleX, (float)scaleY);

		public override void Translate (object backend, double tx, double ty) => C (backend).Canvas.Translate ((float)tx, (float)ty);

		public override void ModifyCTM (object backend, Matrix transform)
		{
			var m = new SKMatrix ((float)transform.M11, (float)transform.M21, (float)transform.OffsetX, (float)transform.M12, (float)transform.M22, (float)transform.OffsetY, 0, 0, 1);
			C (backend).Canvas.Concat (in m);
		}

		public override Matrix GetCTM (object backend)
		{
			var m = C (backend).Canvas.TotalMatrix;
			return new Matrix (m.ScaleX, m.SkewY, m.SkewX, m.ScaleY, m.TransX, m.TransY);
		}

		public override bool IsPointInStroke (object backend, double x, double y)
		{
			using var paint = C (backend).CreatePaint (SKPaintStyle.Stroke);
			using var stroked = paint.GetFillPath (C (backend).Path);
			return stroked != null && stroked.Contains ((float)x, (float)y);
		}

		public override void SetGlobalAlpha (object backend, double globalAlpha) => C (backend).Current.GlobalAlpha = globalAlpha;

		public override double GetScaleFactor (object backend) => C (backend).ScaleFactor;

		public override void SetStyles (object backend, StyleSet styles) => C (backend).Styles = styles;

		public override void Dispose (object backend)
		{
		}
	}
}
