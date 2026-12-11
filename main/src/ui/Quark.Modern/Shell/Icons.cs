//
// Icons.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Quark.Modern.Shell
{
	static class Icons
	{
		const double Grid = 24;
		const string Rect = "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z";
		const string Circle10 = "M2 12a10 10 0 1 0 20 0a10 10 0 1 0-20 0z";
		const string FileBody = "M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7Z M14 2v4a2 2 0 0 0 2 2h4";

		static readonly Dictionary<string, string> paths = new Dictionary<string, string> {
			["close"] = "M18 6 6 18 M6 6l12 12",
			["minimize"] = "M5 12h14",
			["maximize"] = Rect,
			["restore"] = "M10 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H10a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2z M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2",
			["plus"] = "M5 12h14 M12 5v14",
			["chevron-down"] = "m6 9 6 6 6-6",
			["chevron-right"] = "m9 18 6-6-6-6",
			["chevron-up"] = "m18 15-6-6-6 6",
			["chevrons-left"] = "m11 17-5-5 5-5 M18 17l-5-5 5-5",
			["chevrons-right"] = "m6 17 5-5-5-5 M13 17l5-5-5-5",
			["chevrons-down"] = "m7 6 5 5 5-5 M7 13l5 5 5-5",
			["search"] = "M3 11a8 8 0 1 0 16 0a8 8 0 1 0-16 0z M21 21l-4.3-4.3",
			["file"] = FileBody,
			["file-text"] = FileBody + " M10 9H8 M16 13H8 M16 17H8",
			["file-new"] = FileBody + " M12 12v6 M9 15h6",
			["folder"] = "M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z",
			["folder-open"] = "m6 14 1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.54 6a2 2 0 0 1-1.95 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H18a2 2 0 0 1 2 2v2",
			["folder-new"] = "M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z M12 10v6 M9 13h6",
			["save"] = "M15.2 3a2 2 0 0 1 1.4.6l3.8 3.8a2 2 0 0 1 .6 1.4V19a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z M17 21v-7a1 1 0 0 0-1-1H8a1 1 0 0 0-1 1v7 M7 3v4a1 1 0 0 0 1 1h7",
			["undo"] = "M9 14 4 9l5-5 M4 9h10.5a5.5 5.5 0 0 1 5.5 5.5a5.5 5.5 0 0 1-5.5 5.5H11",
			["redo"] = "m15 14 5-5-5-5 M20 9H9.5A5.5 5.5 0 0 0 4 14.5A5.5 5.5 0 0 0 9.5 20H13",
			["build"] = "m15 12-8.373 8.373a1 1 0 1 1-3-3L12 9 M18 15l4-4 M21.5 11.5l-1.914-1.914A2 2 0 0 1 19 8.172V7l-2.26-2.26a6 6 0 0 0-4.202-1.756L9 2.96l.92.82A6.18 6.18 0 0 1 12 8.4V10l2 2h1.172a2 2 0 0 1 1.414.586L18.5 14.5",
			["rebuild"] = "M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8 M21 3v5h-5",
			["refresh"] = "M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8 M21 3v5h-5 M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16 M8 16H3v5",
			["clean"] = "m7 21-4.3-4.3c-1-1-1-2.5 0-3.4l9.6-9.6c1-1 2.5-1 3.4 0l5.6 5.6c1 1 1 2.5 0 3.4L13 21 M22 21H7 M5 11l9 9",
			["run"] = "M7 4.5v15a1 1 0 0 0 1.5.86l12.5-7.5a1 1 0 0 0 0-1.72L8.5 3.64A1 1 0 0 0 7 4.5z",
			["stop"] = "M7 5h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2z",
			["debug"] = "M8 2l1.88 1.88 M14.12 3.88L16 2 M9 7.13v-1a3.003 3.003 0 1 1 6 0v1 M12 20c-3.3 0-6-2.7-6-6v-3a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4v3c0 3.3-2.7 6-6 6 M12 20v-9 M6.53 9C4.6 8.8 3 7.1 3 5 M6 13H2 M3 21c0-2.1 1.7-3.9 3.8-4 M20.97 5c0 2.1-1.6 3.8-3.5 4 M22 13h-4 M17.2 17c2.1.1 3.8 1.9 3.8 4",
			["panel-left"] = Rect + " M9 3v18",
			["panel-bottom"] = Rect + " M3 15h18",
			["panel-right"] = Rect + " M15 3v18",
			["sun"] = "M8 12a4 4 0 1 0 8 0a4 4 0 1 0-8 0z M12 2v2 M12 20v2 M4.93 4.93l1.41 1.41 M17.66 17.66l1.41 1.41 M2 12h2 M20 12h2 M6.34 17.66l-1.41 1.41 M19.07 4.93l-1.41 1.41",
			["moon"] = "M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z",
			["filter"] = "M22 3H2l8 9.46V19l4 2v-8.54L22 3z",
			["locate"] = "M2 12h3 M19 12h3 M12 2v3 M12 19v3 M5 12a7 7 0 1 0 14 0a7 7 0 1 0-14 0z",
			["collapse"] = Rect + " M8 12h8",
			["solution"] = Rect + " M3 9h18 M7 13h4 M7 17h7",
			["dependencies"] = "M10 5a2 2 0 1 0 4 0a2 2 0 1 0-4 0z M3 19a2 2 0 1 0 4 0a2 2 0 1 0-4 0z M17 19a2 2 0 1 0 4 0a2 2 0 1 0-4 0z M12 7v4 M12 11l-6.5 6.3 M12 11l6.5 6.3",
			["type"] = "M9 2h6v6H9z M2 16h6v6H2z M16 16h6v6h-6z M5 16v-3a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v3 M12 12V8",
			["method"] = "M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z M3.3 7l8.7 5 8.7-5 M12 22V12",
			["field"] = "M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z M3.3 7l8.7 5 8.7-5 M12 22V12",
			["property"] = "M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z",
			["command"] = "M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z",
			["struct"] = "M4 5h16 M4 10h16 M4 15h16 M4 20h16",
			["enum"] = "M4 6h16 M4 12h10 M4 18h13",
			["namespace"] = "M8 3H7a2 2 0 0 0-2 2v5a2 2 0 0 1-2 2 2 2 0 0 1 2 2v5c0 1.1.9 2 2 2h1 M16 21h1a2 2 0 0 0 2-2v-5c0-1.1.9-2 2-2a2 2 0 0 1-2-2V5a2 2 0 0 0-2-2h-1",
			["event"] = "M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z",
			["error"] = Circle10 + " M15 9l-6 6 M9 9l6 6",
			["warning"] = "M21.73 18l-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3 M12 9v4 M12 17h.01",
			["info"] = Circle10 + " M12 16v-4 M12 8h.01",
			["success"] = Circle10 + " M9 12l2 2 4-4",
			["branch"] = "M6 3v12 M15 6a3 3 0 1 0 6 0a3 3 0 1 0-6 0z M3 18a3 3 0 1 0 6 0a3 3 0 1 0-6 0z M18 9a9 9 0 0 1-9 9",
			["settings"] = "M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M9 12a3 3 0 1 0 6 0a3 3 0 1 0-6 0z",
			["markup"] = Rect + " M15 9l-6 6 M9 9l6 6",
			["reference"] = "M21 8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16Z M3.3 7l8.7 5 8.7-5 M12 22V12",
			["output"] = Rect + " M7 8l3 3-3 3 M12 15h5",
			["list"] = "M8 6h13 M8 12h13 M8 18h13 M3 6h.01 M3 12h.01 M3 18h.01",
			["arrow-up"] = "M12 19V5 M5 12l7-7 7 7",
			["arrow-down"] = "M12 5v14 M19 12l-7 7-7-7",
			["continue"] = "M6 4v16 M10 4l10 8-10 8z",
			["pause"] = "M6 4h4v16H6z M14 4h4v16h-4z",
			["step-over"] = "M4 13a8 8 0 0 1 15-4 M20 4v5h-5 M12 19m-2 0a2 2 0 1 0 4 0a2 2 0 1 0-4 0z",
			["step-into"] = "M12 3v10 M8 9l4 4 4-4 M12 20m-2 0a2 2 0 1 0 4 0a2 2 0 1 0-4 0z",
			["step-out"] = "M12 14V4 M8 8l4-4 4 4 M12 20m-2 0a2 2 0 1 0 4 0a2 2 0 1 0-4 0z",
			["breakpoint"] = "M12 12m-6 0a6 6 0 1 0 12 0a6 6 0 1 0-12 0z",
			["dot"] = "M12 12m-4 0a4 4 0 1 0 8 0a4 4 0 1 0-8 0z",
		};

		static readonly HashSet<string> filled = new HashSet<string> { "run", "stop", "dot" };

		public static Control Create (string name, double size = 16, string colorToken = null)
		{
			if (!paths.TryGetValue (name, out var data))
				data = paths["file"];
			var geometry = Geometry.Parse (data);
			geometry.Transform = new ScaleTransform (size / Grid, size / Grid);
			var path = new Path {
				Data = geometry,
				Width = size,
				Height = size,
				Stretch = Stretch.None,
				StrokeThickness = 1.4,
				StrokeLineCap = PenLineCap.Round,
				StrokeJoin = PenLineJoin.Round,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				IsHitTestVisible = false,
			};
			var isFilled = filled.Contains (name);
			if (colorToken != null) {
				path.Bind (isFilled ? Shape.FillProperty : Shape.StrokeProperty, path.GetResourceObservable ("Brush." + colorToken));
			} else {
				path.Bind (isFilled ? Shape.FillProperty : Shape.StrokeProperty, path.GetObservable (TextElementForeground));
			}
			return path;
		}

		static readonly AvaloniaProperty<IBrush> TextElementForeground = Avalonia.Controls.Documents.TextElement.ForegroundProperty;

		public static Control Badge (string text, string colorToken)
		{
			var block = new TextBlock {
				Text = text,
				FontSize = 10,
				FontWeight = FontWeight.Bold,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center,
				Width = 16,
				TextAlignment = TextAlignment.Center,
			};
			block.Bind (TextBlock.FontFamilyProperty, block.GetResourceObservable ("Font.Code"));
			block.Bind (TextBlock.ForegroundProperty, block.GetResourceObservable ("Brush." + colorToken));
			return block;
		}

		public static Control ForFile (string fileName)
		{
			var extension = System.IO.Path.GetExtension (fileName ?? "").ToLowerInvariant ();
			switch (extension) {
			case ".cs":
				return Badge ("C#", "Syntax.Type");
			case ".fs":
			case ".fsi":
			case ".fsx":
				return Badge ("F#", "Syntax.Number");
			case ".axaml":
			case ".xaml":
				return Create ("markup", 16, "Syntax.Keyword");
			case ".csproj":
			case ".fsproj":
			case ".props":
			case ".targets":
			case ".sln":
			case ".slnx":
				return Create (extension == ".sln" || extension == ".slnx" ? "file-text" : "settings", 16, "Text.Secondary");
			default:
				return Create ("file-text", 16, "Text.Secondary");
			}
		}

		public static Control Logo ()
		{
			var mark = new Border {
				Width = 22,
				Height = 22,
				CornerRadius = new CornerRadius (6),
				Child = new Path {
					Data = Geometry.Parse ("M11 5.5a5.5 5.5 0 1 0 0 11a5.5 5.5 0 1 0 0-11z M11 8.5a2.5 2.5 0 1 0 0 5a2.5 2.5 0 1 0 0-5z M14.5 14.5l2.5 2.5"),
					Stroke = Brushes.White,
					StrokeThickness = 1.6,
					StrokeLineCap = PenLineCap.Round,
					Stretch = Stretch.None,
				},
			};
			mark.Bind (Border.BackgroundProperty, mark.GetResourceObservable ("Brush.Accent.Fill"));
			return mark;
		}
	}
}
