//
// EditorPopup.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;

namespace Quark.Modern.Editor
{
	sealed class EditorPopup
	{
		public EditorPopup (Control child)
		{
			Popup = new Popup {
				Child = child,
				IsLightDismissEnabled = false,
				Placement = PlacementMode.AnchorAndGravity,
				PlacementAnchor = PopupAnchor.BottomLeft,
				PlacementGravity = PopupGravity.BottomRight,
				Focusable = false,
			};
		}

		public Popup Popup { get; }

		public ModernTextEditorView Editor { get; private set; }

		public bool IsOpen => Popup.IsOpen;

		public event EventHandler<EventArgs> Closed {
			add => Popup.Closed += value;
			remove => Popup.Closed -= value;
		}

		public void Attach (ModernTextEditorView editor)
		{
			if (editor == null || Editor == editor)
				return;
			var wasOpen = Popup.IsOpen;
			Popup.IsOpen = false;
			Editor = editor;
			editor.HostPopup (Popup);
			Popup.PlacementTarget = editor.Surface.TextArea.TextView;
			Popup.IsOpen = wasOpen;
		}

		public void PlaceBelow (Rect anchor)
		{
			Popup.PlacementAnchor = PopupAnchor.BottomLeft;
			Popup.PlacementGravity = PopupGravity.BottomRight;
			Popup.PlacementRect = anchor;
		}

		public void PlaceAbove (Rect anchor)
		{
			Popup.PlacementAnchor = PopupAnchor.TopLeft;
			Popup.PlacementGravity = PopupGravity.TopRight;
			Popup.PlacementRect = anchor;
		}

		public void PlaceRightOf (Control target)
		{
			Popup.PlacementTarget = target;
			Popup.PlacementAnchor = PopupAnchor.TopRight;
			Popup.PlacementGravity = PopupGravity.BottomRight;
			Popup.PlacementRect = null;
		}

		public Rect? ScreenToTextView (int x, int y, int height)
		{
			if (Editor == null || TopLevel.GetTopLevel (Editor.Surface) == null)
				return null;
			var point = Editor.Surface.TextArea.TextView.PointToClient (new PixelPoint (x, y));
			return new Rect (point.X, point.Y - height, 1, Math.Max (1, height));
		}

		public void Show ()
		{
			if (Editor == null || Popup.IsOpen)
				return;
			Popup.IsOpen = true;
		}

		public void Hide () => Popup.IsOpen = false;

		public void Detach ()
		{
			Popup.IsOpen = false;
			Editor?.ReleasePopup (Popup);
			Editor = null;
		}

		public PixelRect ScreenBounds ()
		{
			var child = Popup.Child;
			if (child == null || !Popup.IsOpen || TopLevel.GetTopLevel (child) == null)
				return default;
			var topLeft = child.PointToScreen (new Point (0, 0));
			var bottomRight = child.PointToScreen (new Point (child.Bounds.Width, child.Bounds.Height));
			return new PixelRect (topLeft, bottomRight);
		}
	}
}
