//
// DiagnosticTooltipProviderTests.cs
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
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using MonoDevelop.AnalysisCore;
using MonoDevelop.AnalysisCore.Gui;
using MonoDevelop.Ide.Editor;
using NUnit.Framework;

namespace MonoDevelop.Refactoring.Tests
{
	[TestFixture]
	public class DiagnosticTooltipProviderTests
	{
		static FakeMarker Marker (int offset, int length, DiagnosticSeverity level, string message, IssueMarker mark = IssueMarker.WavedLine)
			=> new FakeMarker (offset, length, new Result (new TextSpan (offset, length), message, level, mark));

		[Test]
		public void AnErrorUnderTheMouseShowsItsMessage ()
		{
			var item = DiagnosticTooltipProvider.CreateItem (new[] { Marker (10, 5, DiagnosticSeverity.Error, "'JsonOptions' does not contain a definition for 'Serialiasazer'") });

			Assert.AreEqual ("'JsonOptions' does not contain a definition for 'Serialiasazer'", item.Item);
			Assert.AreEqual (10, item.Offset);
			Assert.AreEqual (5, item.Length);
		}

		[Test]
		public void OverlappingDiagnosticsAreListedWithTheirSeverity ()
		{
			var item = DiagnosticTooltipProvider.CreateItem (new[] {
				Marker (10, 10, DiagnosticSeverity.Error, "first"),
				Marker (12, 6, DiagnosticSeverity.Warning, "second"),
				Marker (11, 9, DiagnosticSeverity.Info, "third"),
			});

			Assert.AreEqual ("Error: first" + Environment.NewLine + "Warning: second" + Environment.NewLine + "Info: third", item.Item);
			Assert.AreEqual (12, item.Offset);
			Assert.AreEqual (6, item.Length);
		}

		[Test]
		public void TheSameDiagnosticMarkedTwiceIsShownOnce ()
		{
			var item = DiagnosticTooltipProvider.CreateItem (new[] {
				Marker (248, 3, DiagnosticSeverity.Error, "The name 'cls' does not exist in the current context"),
				Marker (248, 3, DiagnosticSeverity.Error, "The name 'cls' does not exist in the current context"),
			});

			Assert.AreEqual ("The name 'cls' does not exist in the current context", item.Item);
		}

		[Test]
		public void AHiddenUnderlinedDiagnosticShowsNothing ()
		{
			Assert.IsNull (DiagnosticTooltipProvider.CreateItem (new[] { Marker (10, 5, DiagnosticSeverity.Hidden, "Fix formatting") }));
		}

		[Test]
		public void AHiddenDiagnosticNextToAnErrorIsLeftOut ()
		{
			var item = DiagnosticTooltipProvider.CreateItem (new[] {
				Marker (10, 1, DiagnosticSeverity.Hidden, "Fix formatting"),
				Marker (10, 3, DiagnosticSeverity.Error, "The name 'cls' does not exist in the current context"),
			});

			Assert.AreEqual ("The name 'cls' does not exist in the current context", item.Item);
			Assert.AreEqual (3, item.Length);
		}

		[Test]
		public void AGrayedOutHiddenDiagnosticShowsItsMessage ()
		{
			var item = DiagnosticTooltipProvider.CreateItem (new[] { Marker (0, 13, DiagnosticSeverity.Hidden, "Unnecessary using directive", IssueMarker.GrayOut) });

			Assert.AreEqual ("Unnecessary using directive", item.Item);
		}

		[Test]
		public void MarkersThatAreNotDiagnosticsShowNothing ()
		{
			Assert.IsNull (DiagnosticTooltipProvider.CreateItem (new[] { new FakeMarker (0, 4, "a search result") }));
			Assert.IsNull (DiagnosticTooltipProvider.CreateItem (Enumerable.Empty<ITextSegmentMarker> ()));
		}

		sealed class FakeMarker : ITextSegmentMarker
		{
			public FakeMarker (int offset, int length, object tag)
			{
				Offset = offset;
				Length = length;
				Tag = tag;
			}

			public int Offset { get; }

			public int Length { get; }

			public int EndOffset => Offset + Length;

			public bool IsVisible { get; set; } = true;

			public object Tag { get; set; }

			public event EventHandler<TextMarkerMouseEventArgs> MousePressed { add { } remove { } }

			public event EventHandler<TextMarkerMouseEventArgs> MouseHover { add { } remove { } }
		}
	}
}
