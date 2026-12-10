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
using MonoDevelop.Components;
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
			MarkersChanged ();
		}

		public bool RemoveMarker (ITextSegmentMarker marker)
		{
			if (!segmentMarkers.Remove (marker))
				return false;
			MarkersChanged ();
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

		void MarkersChanged () => surface.TextArea.TextView.InvalidateLayer (AvaloniaEdit.Rendering.KnownLayer.Selection);

		void DisposeMarkers ()
		{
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

		public void ShowTooltipWindow (Window window, TooltipWindowOptions options)
			=> throw new NotSupportedException ("The Modern editor shows no tooltip windows yet (ADR 0033, IntelliSense windows).");

		public void HideTooltipWindow ()
		{
		}

		public void StartInsertionMode (InsertionModeOptions insertionModeOptions)
			=> throw new NotSupportedException ("The Modern editor has no insertion mode yet (ADR 0033, edit modes).");

		public void StartTextLinkMode (TextLinkModeOptions textLinkModeOptions)
			=> throw new NotSupportedException ("The Modern editor has no text link mode yet (ADR 0033, edit modes).");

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
