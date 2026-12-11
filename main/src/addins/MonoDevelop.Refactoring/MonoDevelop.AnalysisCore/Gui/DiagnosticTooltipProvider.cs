//
// DiagnosticTooltipProvider.cs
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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using MonoDevelop.Core;
using MonoDevelop.Ide.Editor;

namespace MonoDevelop.AnalysisCore.Gui
{
	sealed class DiagnosticTooltipProvider : TooltipItemProvider
	{
		public override Task<TooltipItem> GetItem (TextEditor editor, DocumentContext ctx, int offset, CancellationToken token = default)
		{
			ArgumentNullException.ThrowIfNull (editor);
			return Task.FromResult (CreateItem (editor.GetTextSegmentMarkersAt (offset)));
		}

		internal static TooltipItem CreateItem (IEnumerable<ITextSegmentMarker> markers)
		{
			var shown = markers.Where (marker => marker.Tag is Result result && IsShown (result)).ToList ();
			if (shown.Count == 0)
				return null;
			var start = shown.Max (marker => marker.Offset);
			var end = shown.Min (marker => marker.EndOffset);
			var results = shown.Select (marker => (Result)marker.Tag).DistinctBy (result => (result.Level, result.Message, result.Region)).ToList ();
			return new TooltipItem (Describe (results), start, Math.Max (0, end - start));
		}

		static bool IsShown (Result result)
			=> result.Level != DiagnosticSeverity.Hidden || result.InspectionMark != IssueMarker.WavedLine;

		static string Describe (List<Result> results)
			=> results.Count == 1
				? results[0].Message
				: string.Join (Environment.NewLine, results.Select (result => SeverityLabel (result.Level) + ": " + result.Message));

		static string SeverityLabel (DiagnosticSeverity level) => level switch {
			DiagnosticSeverity.Error => GettextCatalog.GetString ("Error"),
			DiagnosticSeverity.Warning => GettextCatalog.GetString ("Warning"),
			DiagnosticSeverity.Info => GettextCatalog.GetString ("Info"),
			_ => GettextCatalog.GetString ("Hint"),
		};
	}
}
