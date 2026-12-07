// 
// QuickTaskFullMode.cs
//  
// Author:
//       Mike Krüger <mkrueger@xamarin.com>
// 
// Copyright (c) 2012 Xamarin Inc. (http://xamarin.com)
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
using Gtk;
using Mono.TextEditor;
using Gdk;
using MonoDevelop.Core;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor.Highlighting;

namespace MonoDevelop.SourceEditor.QuickTasks
{
	class QuickTaskMiniMapMode : HBox, IMapMode
	{
		Minimpap minimap;
		QuickTaskOverviewMode rightMap;
		Adjustment vadjustment;

		public QuickTaskMiniMapMode (QuickTaskStrip parent)
		{
			minimap = new Minimpap (parent);
			PackStart (minimap, true, true, 0);

			rightMap = new QuickTaskOverviewMode (parent);
			PackStart (rightMap, true, true, 0);
			vadjustment = parent.VAdjustment;

			vadjustment.ValueChanged += RedrawOnVAdjustmentChange;

		}


		protected override void OnDestroyed ()
		{
			vadjustment.ValueChanged -= RedrawOnVAdjustmentChange;

			base.OnDestroyed ();
		}

		void RedrawOnVAdjustmentChange (object sender, EventArgs e)
		{
			QueueDraw ();
		}

		public void ForceDraw ()
		{
			minimap.RequestRedraw ();
		}

		class Minimpap : QuickTaskOverviewMode
		{
			const double lineHeight = 2;

			public Minimpap (QuickTaskStrip parent) : base (parent)
			{
				doc = parent.TextEditor.Document;
				doc.TextChanged += TextReplaced;
				doc.Folded += HandleFolded;
			}

			// GTK3: client-side image surfaces replace the GTK2 server-side pixmaps.
			Cairo.ImageSurface backgroundPixbuf, backgroundBuffer;
			uint redrawTimeout;
			TextDocument doc;

			void HandleFolded (object sender, FoldSegmentEventArgs e)
			{
				RequestRedraw ();
			}

			void TextReplaced (object sender, TextChangeEventArgs args)
			{
				RequestRedraw ();
			}

			public void RemoveRedrawTimer ()
			{
				if (redrawTimeout != 0) {
					GLib.Source.Remove (redrawTimeout);
					redrawTimeout = 0;
				}
			}

			public void RequestRedraw ()
			{
				RemoveRedrawTimer ();
				redrawTimeout = GLib.Timeout.Add (450, delegate {
					if (curUpdate != null) {
						curUpdate.RemoveHandler ();
						curUpdate = null;
					}
					if (backgroundPixbuf != null)
						curUpdate = new BgBufferUpdate (this);
					redrawTimeout = 0;
					return false;
				});
			}

			protected override void DrawBar (Cairo.Context cr)
			{
				/*
				if (vadjustment == null || vadjustment.Upper <= vadjustment.PageSize) 
					return;
				var h = Allocation.Height;

				cr.Rectangle (
					1.5,
					y,
					Allocation.Width - 2,
					h * (vadjustment.PageSize / vadjustment.Upper));
				Cairo.Color color = (TextEditor.ColorStyle != null) ? TextEditor.ColorStyle.Default.CairoColor : new Cairo.Color (0, 0, 0);
				color.A = 0.5;
				cr.Color = color;
				cr.StrokePreserve ();
				
				color.A = 0.05;
				cr.Color = color;
				cr.Fill ();*/
			}


			protected override void MovePosition (double y)
			{
				var ph = (int)(lineHeight * (TextEditor.GetTextEditorData ().VisibleLineCount));
				double position = vadjustment.Upper * (Math.Min (GetBufferYOffset () + y, ph) / (double)ph) - vadjustment.PageSize / 2;
				position = Math.Max (vadjustment.Lower, Math.Min (position, vadjustment.Upper - vadjustment.PageSize));
				vadjustment.Value = position;
			}

			Gtk.Requisition Gtk3SizeRequest ()
			{
				var requisition = new Gtk.Requisition ();
				requisition = Gtk3BaseSizeRequest ();
				requisition.Width = 150;
				return requisition;
			}

			protected override void OnGetPreferredWidth (out int minimum_width, out int natural_width)
			{
				minimum_width = natural_width = Gtk3SizeRequest ().Width;
			}

			protected override void OnGetPreferredHeight (out int minimum_height, out int natural_height)
			{
				minimum_height = natural_height = Gtk3SizeRequest ().Height;
			}

			Gtk.Requisition Gtk3BaseSizeRequest ()
			{
				base.OnGetPreferredWidth (out _, out int width);
				base.OnGetPreferredHeight (out _, out int height);
				return new Gtk.Requisition { Width = width, Height = height };
			}

			void DestroyBgBuffer ()
			{
				if (curUpdate != null)
					curUpdate.RemoveHandler ();
				if (backgroundPixbuf != null) {
					backgroundPixbuf.Dispose ();
					backgroundBuffer.Dispose ();
					backgroundPixbuf = backgroundBuffer = null;
					curWidth = curHeight = -1;
				}
			}

			protected override void OnDestroyed ()
			{
				base.OnDestroyed ();
				doc.Folded -= HandleFolded;
				doc.TextChanged -= TextReplaced;
				RemoveRedrawTimer ();
				DestroyBgBuffer ();
			}

			protected override void OnSizeAllocated (Rectangle allocation)
			{
				base.OnSizeAllocated (allocation);
				if (allocation.Width > 1 && (allocation.Width != curWidth || allocation.Height != curHeight))
					CreateBgBuffer ();
			}

			protected override void OnMapped ()
			{
				if (backgroundPixbuf == null && Allocation.Width > 1)
					CreateBgBuffer ();
				base.OnMapped ();
			}

			protected override void OnUnmapped ()
			{
				DestroyBgBuffer ();
				base.OnUnmapped ();
			}

			BgBufferUpdate curUpdate;
			void SwapBuffer ()
			{
				var tmp = backgroundPixbuf;
				backgroundPixbuf = backgroundBuffer;
				backgroundBuffer = tmp;
			}

			int curWidth = -1, curHeight = -1;
			void CreateBgBuffer ()
			{
				DestroyBgBuffer ();
				curWidth = Allocation.Width;
				curHeight = Math.Max (Allocation.Height, (int)(lineHeight * (TextEditor.GetTextEditorData ().VisibleLineCount)));
				if (GdkWindow == null || curWidth < 1 || curHeight < 1)
					return;
				var displayScale = Platform.IsWindows ? GtkWorkarounds.GetScaleFactor (this) : 1.0;
				backgroundPixbuf = new Cairo.ImageSurface (Cairo.Format.Rgb24, (int)(curWidth * displayScale), (int)(curHeight * displayScale));
				backgroundBuffer = new Cairo.ImageSurface (Cairo.Format.Rgb24, (int)(curWidth * displayScale), (int)(curHeight * displayScale));
				
				if (TextEditor.EditorTheme != null) {
					using (var cr = new Cairo.Context (backgroundPixbuf)) {
						cr.Rectangle (0, 0, curWidth * displayScale, curHeight * displayScale);
						cr.SetSourceColor (SyntaxHighlightingService.GetColor (TextEditor.EditorTheme, EditorThemeColors.Background).ToCairoColor ());
						cr.Fill ();
					}
				}
				curUpdate = new BgBufferUpdate (this);
			}

			class BgBufferUpdate
			{
				int maxLine;
				double sx;
				double sy;
				uint handler;

				Cairo.Context cr;

				Minimpap mode;

				int curLine = 1;

				public BgBufferUpdate (Minimpap mode)
				{
					this.mode = mode;

					cr = new Cairo.Context (mode.backgroundBuffer);
					
					cr.LineWidth = 1;
					int w = mode.backgroundBuffer.Width;
					int h = mode.backgroundBuffer.Height;
					cr.Rectangle (0, 0, w, h);
					if (mode.TextEditor.EditorTheme != null)
						cr.SetSourceColor (SyntaxHighlightingService.GetColor (mode.TextEditor.EditorTheme, EditorThemeColors.Background).ToCairoColor ());
					cr.Fill ();

					maxLine = mode.TextEditor.GetTextEditorData ().VisibleLineCount;
					sx = w / (double)mode.TextEditor.Allocation.Width;
					sy = Math.Min (1, lineHeight * maxLine / (double)mode.TextEditor.GetTextEditorData ().TotalHeight);
					cr.Scale (sx, sy);

					handler = GLib.Idle.Add (BgBufferUpdater);
				}

				public void RemoveHandler ()
				{
					if (cr == null)
						return;
					GLib.Source.Remove (handler);
					handler = 0;
					((IDisposable)cr).Dispose ();
					cr = null;
					mode.curUpdate = null;
				}

				bool BgBufferUpdater ()
				{
					if (mode.TextEditor.Document == null || handler == 0)
						return false;
					try {
						for (int i = 0; i < 25 && curLine < maxLine; i++) {
							var nr = mode.TextEditor.GetTextEditorData ().VisualToLogicalLine (curLine);
							var line = mode.TextEditor.GetLine (nr);
							if (line != null) {
								var layout = mode.TextEditor.TextViewMargin.GetLayout (line);
								cr.MoveTo (0, (curLine - 1) * mode.TextEditor.LineHeight);
								cr.ShowLayout (layout.Layout);

								if (layout.IsUncached)
									layout.Dispose ();
							}

							curLine++;
						}

						if (curLine >= maxLine) {
							mode.SwapBuffer ();
							((IDisposable)cr).Dispose ();
							cr = null;
							mode.curUpdate = null;
							mode.QueueDraw ();
							handler = 0;
							return false;
						}
					} catch (Exception e) {
						LoggingService.LogError ("Error in background buffer drawer.", e);
						handler = 0;
						return false;
					}
					return true;
				}
			}

			int GetBufferYOffset ()
			{
				var displayScale = Platform.IsWindows ? GtkWorkarounds.GetScaleFactor (this) : 1.0;
				int h = (int)(backgroundPixbuf.Height / displayScale) - Allocation.Height;
				if (h < 0)
					return 0;
				return Math.Max (0, (int)(h * (vadjustment.Value) / (vadjustment.Upper - vadjustment.Lower - vadjustment.PageSize)));
			}

			protected override bool OnDrawn (Cairo.Context gtk3cr)
			{
				var e = new Quark.Gtk.Components.Gtk3ExposeEvent (this, gtk3cr);
				if (TextEditor == null)
					return true;
				using (Cairo.Context cr = e.CreateContext ()) {
					cr.LineWidth = 1;
					if (backgroundPixbuf != null) {
						cr.Save ();
						cr.Rectangle (0, 0, Allocation.Width, Allocation.Height);
						cr.Clip ();
						cr.SetSourceSurface (backgroundPixbuf, 0, -GetBufferYOffset ());
						cr.Paint ();
						cr.Restore ();
					} else {
						cr.Rectangle (0, 0, Allocation.Width, Allocation.Height);
						if (TextEditor.EditorTheme != null)
							cr.SetSourceColor (SyntaxHighlightingService.GetColor (TextEditor.EditorTheme, EditorThemeColors.Background).ToCairoColor ());
						cr.Fill ();
					}
					/*
					cr.Color = (HslColor)Style.Dark (State);
					cr.MoveTo (-0.5, 0.5);
					cr.LineTo (Allocation.Width, 0.5);
					cr.MoveTo (-0.5, Allocation.Height - 0.5);
					cr.LineTo (Allocation.Width, Allocation.Height - 0.5);
					cr.Stroke ();*/

					if (backgroundPixbuf != null) {
						int y = GetBufferYOffset ();

						int startLine = TextEditor.YToLine (vadjustment.Value);
						double dy = TextEditor.LogicalToVisualLocation (startLine, 1).Line * lineHeight;

						cr.Rectangle (0,
									  dy - y,
									  Allocation.Width,
									  lineHeight * vadjustment.PageSize / TextEditor.LineHeight);
						var c = this.GetStyleDarkColor (StateType.Normal);
						c.A = 0.2;
						cr.SetSourceColor (c);
						cr.Fill ();
					}
					DrawLeftBorder (cr);
				}

				return true;
			}
		}
	}

}
