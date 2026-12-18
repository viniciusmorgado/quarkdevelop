//
// ModernTextEditorView.Markers.cs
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
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using MonoDevelop.Components;
using MonoDevelop.Core;
using KeyModifiers = Avalonia.Input.KeyModifiers;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.Editor.Highlighting;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView
	{
		readonly ModernTextMarkerFactory markerFactory = new ModernTextMarkerFactory ();
		readonly List<ModernLineMarker> lineMarkers = new List<ModernLineMarker> ();
		readonly List<ITextSegmentMarker> segmentMarkers = new List<ITextSegmentMarker> ();
		readonly List<ITooltipProvider> tooltipProviders = new List<ITooltipProvider> ();
		MarkerRenderer markerRenderer;
		GrayOutTransformer grayOut;
		ModernSegmentMarker hoveredMarker;

		internal ModernLinkMarker HoveredLink => hoveredMarker as ModernLinkMarker;

		internal MonoDevelop.Ide.Editor.Highlighting.EditorTheme EditorTheme => colorizer.ColorTheme;

		void InitializeMarkers ()
		{
			markerRenderer = new MarkerRenderer (this, new MarkerColors (() => colorizer.ColorTheme));
			grayOut = new GrayOutTransformer (this);
			var view = surface.TextArea.TextView;
			view.BackgroundRenderers.Add (markerRenderer);
			view.LineTransformers.Add (grayOut);
			surface.TextArea.AddHandler (InputElement.PointerPressedEvent, OnMarkerPointerPressed, RoutingStrategies.Tunnel);
			surface.TextArea.PointerMoved += OnMarkerPointerMoved;
			surface.TextArea.PointerExited += OnMarkerPointerExited;
			InitializeMessageBubbles ();
		}

		int? OffsetAt (Avalonia.Point point)
		{
			var view = surface.TextArea.TextView;
			if (!view.VisualLinesValid)
				return null;
			var position = view.GetPosition (point + view.ScrollOffset);
			if (position == null)
				return null;
			return surface.Document.GetOffset (position.Value.Location);
		}

		ModernSegmentMarker InteractiveMarkerAt (int offset)
			=> segmentMarkers.OfType<ModernSegmentMarker> ().LastOrDefault (marker => marker.IsVisible && marker.Offset <= offset && offset < marker.EndOffset);

		ModernUrlLineMarker UrlAt (int offset)
		{
			var line = document.GetLineByOffset (offset);
			if (line == null)
				return null;
			var column = offset - line.Offset;
			return lineMarkers.OfType<ModernUrlLineMarker> ().FirstOrDefault (url => url.IsVisible && url.Line?.LineNumber == line.LineNumber && url.StartColumn <= column && column < url.EndColumn);
		}

		void OnMarkerPointerPressed (object sender, PointerPressedEventArgs e)
		{
			var point = e.GetCurrentPoint (surface.TextArea.TextView);
			var offset = OffsetAt (point.Position);
			if (offset == null)
				return;
			var args = new ModernTextMarkerMouseEventArgs (point.Position, point.Properties.IsRightButtonPressed);
			var marker = InteractiveMarkerAt (offset.Value);
			marker?.RaiseMousePressed (args);
			if (!point.Properties.IsLeftButtonPressed || e.ClickCount != 1)
				return;
			var control = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
			if (marker is ModernLinkMarker link && (control || !link.OnlyShowLinkOnHover)) {
				link.ActivateLink?.Invoke (control ? LinkRequest.RequestNewView : LinkRequest.SameView);
				e.Handled = true;
				return;
			}
			if (control && UrlAt (offset.Value) is { } url) {
				OpenUrl (url);
				e.Handled = true;
				return;
			}
			if (control && IsIdentifierAt (offset.Value)) {
				e.Handled = true;
				Dispatcher.UIThread.Post (() => GoToDeclarationAt (offset.Value));
			}
		}

		internal bool GoToDeclarationAt (int offset)
		{
			surface.CaretOffset = offset;
			var commands = MonoDevelop.Ide.IdeApp.CommandService;
			return EditorExtension != null && commands?.GetCommand (GotoDeclarationCommand) != null
				&& commands.DispatchCommand (GotoDeclarationCommand, null, EditorExtension, MonoDevelop.Components.Commands.CommandSource.Keybinding);
		}

		const string GotoDeclarationCommand = "MonoDevelop.Refactoring.RefactoryCommands.GotoDeclaration";

		bool IsIdentifierAt (int offset)
		{
			var text = surface.Document;
			return offset < text.TextLength && IsIdentifierChar (text.GetCharAt (offset)) || offset > 0 && IsIdentifierChar (text.GetCharAt (offset - 1));
		}

		static bool IsIdentifierChar (char c) => char.IsLetterOrDigit (c) || c == '_';


		static void OpenUrl (ModernUrlLineMarker url)
		{
			var target = url.UrlType == UrlType.Email && !url.Url.StartsWith ("mailto:", StringComparison.OrdinalIgnoreCase) ? "mailto:" + url.Url : url.Url;
			try {
				MonoDevelop.Ide.IdeServices.DesktopService.ShowUrl (target);
			} catch (Exception ex) {
				LoggingService.LogError ("Could not open " + target, ex);
			}
		}

		void OnMarkerPointerMoved (object sender, PointerEventArgs e)
		{
			var position = e.GetPosition (surface.TextArea.TextView);
			var offset = OffsetAt (position);
			var marker = offset == null ? null : InteractiveMarkerAt (offset.Value);
			var control = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
			marker?.RaiseMouseHover (new ModernTextMarkerMouseEventArgs (position, false));
			var overLink = marker is ModernLinkMarker || (control && offset != null && UrlAt (offset.Value) != null);
			ShowLinkCursor (overLink);
			SetHoveredMarker (marker);
		}

		void ShowLinkCursor (bool overLink)
		{
			var textView = surface.TextArea.TextView;
			if (overLink)
				textView.Cursor = LinkCursor;
			else
				textView.ClearValue (InputElement.CursorProperty);
		}

		static readonly Cursor LinkCursor = new Cursor (StandardCursorType.Hand);

		void OnMarkerPointerExited (object sender, PointerEventArgs e) => SetHoveredMarker (null);

		void SetHoveredMarker (ModernSegmentMarker marker)
		{
			if (hoveredMarker == marker)
				return;
			var wasLink = hoveredMarker is ModernLinkMarker;
			hoveredMarker = marker;
			if (wasLink || marker is ModernLinkMarker)
				surface.TextArea.TextView.InvalidateLayer (KnownLayer.Selection);
		}

		internal BraceMatchingResult? BraceMatch { get; private set; }

		internal IReadOnlyList<ITextSegmentMarker> SegmentMarkers => segmentMarkers;

		internal IReadOnlyList<ModernLineMarker> LineMarkers => lineMarkers;

		public void AddMarker (IDocumentLine line, ITextLineMarker lineMarker)
		{
			if (line == null || lineMarker is not ModernLineMarker marker || lineMarkers.Contains (marker))
				return;
			marker.Attach (this, line);
			lineMarkers.Add (marker);
			MarkersChanged ();
		}

		public void RemoveMarker (ITextLineMarker lineMarker)
		{
			if (lineMarker is not ModernLineMarker marker || !lineMarkers.Remove (marker))
				return;
			marker.Detach ();
			MarkersChanged ();
		}

		public IEnumerable<ITextLineMarker> GetLineMarkers (IDocumentLine line)
		{
			if (line == null)
				return Enumerable.Empty<ITextLineMarker> ();
			return lineMarkers.Where (marker => marker.Line?.LineNumber == line.LineNumber).ToList ();
		}

		public void AddMarker (ITextSegmentMarker marker)
		{
			if (marker == null || segmentMarkers.Contains (marker))
				return;
			(marker as ModernSegmentMarker)?.Track (TextBuffer.CurrentSnapshot);
			segmentMarkers.Add (marker);
			MarkersChanged (marker);
		}

		public bool RemoveMarker (ITextSegmentMarker marker)
		{
			if (!segmentMarkers.Remove (marker))
				return false;
			if (hoveredMarker == marker)
				hoveredMarker = null;
			MarkersChanged (marker);
			return true;
		}

		public IEnumerable<ITextSegmentMarker> GetTextSegmentMarkersAt (ISegment segment)
			=> segmentMarkers.Where (marker => marker.Offset <= segment.EndOffset && segment.Offset <= marker.EndOffset).ToList ();

		public IEnumerable<ITextSegmentMarker> GetTextSegmentMarkersAt (int offset)
			=> segmentMarkers.Where (marker => marker.Offset <= offset && offset <= marker.EndOffset).ToList ();

		public void UpdateBraceMatchingResult (BraceMatchingResult? result)
		{
			BraceMatch = result;
			MarkersChanged ();
		}

		void MarkersChanged () => surface.TextArea.TextView.InvalidateLayer (KnownLayer.Selection);

		void MarkersChanged (ITextSegmentMarker marker)
		{
			if (marker is ModernGenericSegmentMarker { Effect: TextSegmentMarkerEffect.GrayOut })
				surface.TextArea.TextView.Redraw ();
			else
				MarkersChanged ();
		}

		void DisposeMarkers ()
		{
			surface.TextArea.RemoveHandler (InputElement.PointerPressedEvent, OnMarkerPointerPressed);
			surface.TextArea.PointerMoved -= OnMarkerPointerMoved;
			surface.TextArea.PointerExited -= OnMarkerPointerExited;
			DisposeMessageBubbles ();
			hoveredMarker = null;
			foreach (var marker in lineMarkers)
				marker.Detach ();
			lineMarkers.Clear ();
			segmentMarkers.Clear ();
			ClearTooltipProviders ();
		}

		public IEnumerable<ITooltipProvider> TooltipProvider => tooltipProviders;

		public void ClearTooltipProviders ()
		{
			foreach (var provider in tooltipProviders)
				provider.Dispose ();
			tooltipProviders.Clear ();
		}

		public void AddTooltipProvider (ITooltipProvider provider)
		{
			if (provider != null && !tooltipProviders.Contains (provider))
				tooltipProviders.Add (provider);
		}

		public void RemoveTooltipProvider (ITooltipProvider provider) => tooltipProviders.Remove (provider);

		public void ShowTooltipWindow (Window window, TooltipWindowOptions options) => ShowTooltipControl (window);

		public void HideTooltipWindow () => HideTooltipControl ();

		public string GetPangoMarkup (int offset, int length, bool fitIdeStyle = false)
			=> GetMarkup (offset, length, new MarkupOptions (MarkupFormat.Pango, fitIdeStyle));

		public Task<string> GetMarkupAsync (int offset, int length, MarkupOptions options, CancellationToken cancellationToken)
			=> Task.FromResult (GetMarkup (offset, length, options));

		public string GetMarkup (int offset, int length, MarkupOptions options)
		{
			offset = Math.Clamp (offset, 0, document.Length);
			length = Math.Clamp (length, 0, document.Length - offset);
			var format = options?.MarkupFormat ?? MarkupFormat.Pango;
			var runs = StyledRuns (offset, length).ToList ();
			return format switch {
				MarkupFormat.Html => HtmlMarkup (runs),
				MarkupFormat.RichText => RichTextMarkup (runs),
				_ => PangoMarkup (runs),
			};
		}

		IEnumerable<(string Text, ChunkStyle Style)> StyledRuns (int offset, int length)
		{
			var end = offset + length;
			var position = offset;
			while (position < end) {
				var line = document.GetLineByOffset (position);
				var lineEnd = Math.Min (end, line.EndOffsetIncludingDelimiter);
				var chunks = colorizer.GetChunks (line)
					.Where (chunk => chunk.Offset + chunk.Length > position && chunk.Offset < lineEnd)
					.OrderBy (chunk => chunk.Offset)
					.ToList ();
				foreach (var (chunkOffset, chunkLength, style) in chunks) {
					var start = Math.Max (position, chunkOffset);
					var stop = Math.Min (lineEnd, chunkOffset + chunkLength);
					if (start > position)
						yield return (document.GetTextBetween (position, start), null);
					if (stop > start) {
						yield return (document.GetTextBetween (start, stop), style);
						position = stop;
					}
				}
				if (lineEnd > position)
					yield return (document.GetTextBetween (position, lineEnd), null);
				position = lineEnd;
				if (lineEnd == line.Offset)
					break;
			}
		}

		static string PangoMarkup (IEnumerable<(string Text, ChunkStyle Style)> runs)
		{
			var result = new StringBuilder ();
			foreach (var (text, style) in runs) {
				var escaped = Escape (text);
				if (style == null || style.TransparentForeground) {
					result.Append (escaped);
					continue;
				}
				result.Append ("<span foreground=\"").Append (style.Foreground.ToPangoString ()).Append ('"');
				if (style.FontWeight == Xwt.Drawing.FontWeight.Bold)
					result.Append (" weight=\"bold\"");
				if (style.FontStyle == Xwt.Drawing.FontStyle.Italic)
					result.Append (" style=\"italic\"");
				result.Append ('>').Append (escaped).Append ("</span>");
			}
			return result.ToString ();
		}

		static string HtmlMarkup (IEnumerable<(string Text, ChunkStyle Style)> runs)
		{
			var result = new StringBuilder ("<pre>");
			foreach (var (text, style) in runs) {
				var escaped = Escape (text);
				if (style == null || style.TransparentForeground) {
					result.Append (escaped);
					continue;
				}
				result.Append ("<span style=\"color:").Append (style.Foreground.ToPangoString ());
				if (style.FontWeight == Xwt.Drawing.FontWeight.Bold)
					result.Append (";font-weight:bold");
				if (style.FontStyle == Xwt.Drawing.FontStyle.Italic)
					result.Append (";font-style:italic");
				result.Append ("\">").Append (escaped).Append ("</span>");
			}
			return result.Append ("</pre>").ToString ();
		}

		static string RichTextMarkup (IEnumerable<(string Text, ChunkStyle Style)> runs)
		{
			var colors = new List<HslColor> ();
			var body = new StringBuilder ();
			foreach (var (text, style) in runs) {
				var index = 0;
				if (style != null && !style.TransparentForeground) {
					index = colors.IndexOf (style.Foreground);
					if (index < 0) {
						colors.Add (style.Foreground);
						index = colors.Count - 1;
					}
					index++;
				}
				body.Append ("\\cf").Append (index).Append (' ');
				foreach (var c in text) {
					switch (c) {
					case '\\':
					case '{':
					case '}':
						body.Append ('\\').Append (c);
						break;
					case '\n':
						body.Append ("\\par ");
						break;
					case '\r':
						break;
					default:
						if (c > 127)
							body.Append ("\\u").Append ((int)c).Append ('?');
						else
							body.Append (c);
						break;
					}
				}
			}
			var result = new StringBuilder ("{\\rtf1\\ansi{\\colortbl ;");
			foreach (var color in colors) {
				Xwt.Drawing.Color rgb = color;
				result.Append ("\\red").Append ((int)(rgb.Red * 255)).Append ("\\green").Append ((int)(rgb.Green * 255)).Append ("\\blue").Append ((int)(rgb.Blue * 255)).Append (';');
			}
			return result.Append ('}').Append (body).Append ('}').ToString ();
		}

		static string Escape (string text) => text.Replace ("&", "&amp;").Replace ("<", "&lt;").Replace (">", "&gt;");
	}
}
