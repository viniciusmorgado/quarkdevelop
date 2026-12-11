//
// InsertionMode.cs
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

#pragma warning disable CS0612, CS0618

using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using MonoDevelop.Core;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Highlighting;

namespace Quark.Modern.Editor
{
	sealed class InsertionMode
	{
		readonly ModernTextEditorView view;
		readonly InsertionModeOptions options;
		readonly List<InsertionPoint> points;
		bool exited;

		InsertionMode (ModernTextEditorView view, InsertionModeOptions options)
		{
			this.view = view;
			this.options = options;
			points = options.InsertionPoints.ToList ();
			HelpPanel = CreateHelpPanel (options.Operation);
		}

		public IReadOnlyList<InsertionPoint> Points => points;

		public int CurrentIndex { get; private set; }

		public InsertionPoint Current => points[CurrentIndex];

		public Control HelpPanel { get; }

		public static InsertionMode Start (ModernTextEditorView view, InsertionModeOptions options)
		{
			if (options.InsertionPoints.Count == 0)
				return null;
			var mode = new InsertionMode (view, options);
			mode.CurrentIndex = mode.InitialIndex ();
			return mode;
		}

		int InitialIndex ()
		{
			if (options.FirstSelectedInsertionPoint >= 0)
				return Math.Min (options.FirstSelectedInsertionPoint, points.Count - 1);
			var caret = view.TextDocument.OffsetToLocation (view.CaretOffset);
			var index = 0;
			for (int i = 0; i < points.Count; i++) {
				index = i;
				if (!(points[i].Location < caret))
					break;
			}
			return index;
		}

		public void HandleKey (Key key)
		{
			switch (key) {
			case Key.Up:
				Move (-1);
				break;
			case Key.Down:
				Move (1);
				break;
			case Key.Return:
				Exit (true);
				break;
			case Key.Escape:
				Exit (false);
				break;
			}
		}

		void Move (int delta)
		{
			CurrentIndex = Math.Clamp (CurrentIndex + delta, 0, points.Count - 1);
			view.ShowInsertionPoint (Current);
		}

		public void Exit (bool success, bool notify = true)
		{
			if (exited)
				return;
			exited = true;
			view.OnInsertionModeExited (this);
			if (notify)
				options.ModeExitedAction?.Invoke (new InsertionCursorEventArgs (success, success ? Current : null));
		}

		static Border CreateHelpPanel (string operation)
		{
			var panel = new StackPanel { Spacing = 2 };
			panel.Children.Add (new TextBlock { Text = operation, FontWeight = FontWeight.Bold });
			panel.Children.Add (new TextBlock { Text = GettextCatalog.GetString ("Use Up and Down to choose where, Enter to insert, Esc to cancel.") });
			var border = new Border {
				Child = panel,
				Padding = new Thickness (8, 4),
				Margin = new Thickness (0, 4, 0, 0),
				CornerRadius = new CornerRadius (4),
				BorderThickness = new Thickness (1),
			};
			border.Bind (Border.BackgroundProperty, border.GetResourceObservable ("Brush.Surface.Popup"));
			border.Bind (Border.BorderBrushProperty, border.GetResourceObservable ("Brush.Border.Strong"));
			return border;
		}
	}

	sealed class InsertionCursorRenderer : IBackgroundRenderer
	{
		static readonly Color CursorFallback = Color.FromRgb (0x40, 0x80, 0xE0);

		readonly ModernTextEditorView owner;
		readonly MarkerColors colors;

		public InsertionCursorRenderer (ModernTextEditorView owner, MarkerColors colors)
		{
			this.owner = owner;
			this.colors = colors;
		}

		public KnownLayer Layer => KnownLayer.Caret;

		public void Draw (TextView textView, DrawingContext context)
		{
			var mode = owner.CurrentInsertionMode;
			if (mode == null || !textView.VisualLinesValid || textView.Document == null)
				return;
			var document = textView.Document;
			var location = mode.Current.Location;
			var y = location.Line > document.LineCount
				? textView.GetVisualTopByDocumentLine (document.LineCount) + textView.DefaultLineHeight
				: textView.GetVisualTopByDocumentLine (Math.Max (1, location.Line));
			y = Math.Round (y - textView.VerticalOffset) + 0.5;
			var x = IndentationX (textView, document, location.Line) - textView.HorizontalOffset;
			var brush = MarkerColors.Brush (colors.Get (EditorThemeColors.Foreground, CursorFallback));
			context.DrawLine (new Pen (brush, 1.5), new Point (x, y), new Point (textView.Bounds.Width, y));
			var arrow = textView.DefaultLineHeight / 2.5;
			var geometry = new StreamGeometry ();
			using (var stream = geometry.Open ()) {
				stream.BeginFigure (new Point (x, y), true);
				stream.LineTo (new Point (x - arrow, y - arrow));
				stream.LineTo (new Point (x - arrow, y + arrow));
				stream.EndFigure (true);
			}
			context.DrawGeometry (brush, null, geometry);
		}

		static double IndentationX (TextView textView, TextDocument document, int line)
		{
			var indentation = 0;
			foreach (var candidate in new[] { line, line - 1 }) {
				if (candidate < 1 || candidate > document.LineCount)
					continue;
				var documentLine = document.GetLineByNumber (candidate);
				var whitespace = TextUtilities.GetLeadingWhitespace (document, documentLine);
				if (whitespace.Length < documentLine.Length) {
					indentation = whitespace.Length;
					line = candidate;
					break;
				}
			}
			line = Math.Clamp (line, 1, document.LineCount);
			var position = textView.GetVisualPosition (new AvaloniaEdit.TextViewPosition (line, indentation + 1), VisualYPosition.LineTop);
			return Math.Max (textView.DefaultLineHeight / 2.5, position.X);
		}
	}
}
