//
// SearchTests.cs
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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MonoDevelop.Ide.FindInFiles;
using NUnit.Framework;
using Quark.Modern.Pads;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class SearchTests
	{
		DirectoryInfo directory;
		string first;
		string second;

		static readonly string[] ExpectedRows = {
			"file First.cs 2",
			"3:17 [int total = ][Count][ () + Count ();]",
			"3:28 [int total = Count () + ][Count][ ();]",
			"file Second.cs 1",
			"3:6 [int ][Count][ () => 1;]",
		};

		[SetUp]
		public async Task CreateFilesAsync ()
		{
			directory = Directory.CreateTempSubdirectory ("quark-search.");
			first = Path.Combine (directory.FullName, "First.cs");
			second = Path.Combine (directory.FullName, "Second.cs");
			await File.WriteAllTextAsync (first, "class First\n{\n    int total = Count () + Count ();\n}\n");
			await File.WriteAllTextAsync (second, "class Second\r\n{\r\n\tint Count () => 1;\r\n}\r\n");
		}

		[TearDown]
		public void DeleteFiles () => directory.Delete (true);

		static SearchResult At (string file, string text, string match, int occurrence = 0)
		{
			var offset = -1;
			for (var i = 0; i <= occurrence; i++)
				offset = text.IndexOf (match, offset + 1, StringComparison.Ordinal);
			return new SearchResult (new FileProvider (file), offset, match.Length);
		}

		static async Task SettleAsync ()
		{
			for (var i = 0; i < 5; i++)
				await Task.Delay (20);
		}

		[Test]
		public async Task ResultsAreGroupedByFileWithTheirLineAndHighlightedTextAsync ()
		{
			var firstText = await File.ReadAllTextAsync (first);
			var secondText = await File.ReadAllTextAsync (second);
			var rows = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new SearchResultsPad ();
				pad.BeginProgress ("Search");
				var searching = pad.IsSearching;
				pad.ReportResults (new[] { At (first, firstText, "Count", 1), At (second, secondText, "Count") });
				pad.ReportResult (At (first, firstText, "Count"));
				pad.ReportResult (null);
				pad.ReportStatus ("2 matches" + Environment.NewLine + "in 2 files");
				pad.WriteText ("ignored");
				await SettleAsync ();
				pad.EndProgress ();
				return (Searching: searching, pad.IsSearching, pad.StatusText, Rows: pad.Rows.Select (Describe).ToList ());
			});

			Assert.IsTrue (rows.Searching);
			Assert.IsFalse (rows.IsSearching);
			Assert.AreEqual ("2 matches in 2 files", rows.StatusText);
			Assert.AreEqual (ExpectedRows, rows.Rows);
		}

		static string Describe (SearchResultRow row) => row switch {
			SearchFileRow file => $"file {Path.GetFileName (file.FileName)} {file.Count}",
			SearchMatchRow match => $"{match.Line}:{match.Column} [{match.Before}][{match.Match}][{match.After}]",
			_ => "?",
		};

		[Test]
		public async Task ThePathModeDecidesHowFilesAreShownAsync ()
		{
			var firstText = await File.ReadAllTextAsync (first);
			var names = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new SearchResultsPad ();
				pad.BeginProgress ("Search");
				pad.ReportResult (At (first, firstText, "First"));
				await SettleAsync ();
				var absolute = pad.Rows.OfType<SearchFileRow> ().Single ().Display;
				pad.PathMode = PathMode.Hidden;
				var hidden = pad.Rows.OfType<SearchFileRow> ().Single ().Display;
				pad.Clear ();
				return (absolute, hidden, pad.Rows.Count, pad.StatusText);
			});

			Assert.AreEqual (first, names.absolute);
			Assert.AreEqual ("First.cs", names.hidden);
			Assert.AreEqual (0, names.Count);
			Assert.AreEqual ("", names.StatusText);
		}

		[Test]
		public async Task AResultOfAMissingFileIsLeftOutAsync ()
		{
			var count = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new SearchResultsPad ();
				pad.BeginProgress ("Search");
				pad.ReportResult (new SearchResult (new FileProvider (Path.Combine (directory.FullName, "Gone.cs")), 0, 1));
				await SettleAsync ();
				return pad.Rows.Count;
			});

			Assert.AreEqual (0, count);
		}

		[Test]
		public async Task TheStopButtonCancelsTheSearchAsync ()
		{
			var cancelled = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new SearchResultsPad ();
				using var source = new System.Threading.CancellationTokenSource ();
				pad.BeginProgress ("Search");
				pad.CancellationTokenSource = source;
				var root = pad.Control.ToAvalonia ();
				var stop = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants (root).OfType<Avalonia.Controls.Button> ().First ();
				stop.RaiseEvent (new Avalonia.Interactivity.RoutedEventArgs (Avalonia.Controls.Button.ClickEvent));
				await SettleAsync ();
				return source.IsCancellationRequested;
			});

			Assert.IsTrue (cancelled);
		}

		[Test]
		public void TheRequestCreatesTheScopeOfItsKind ()
		{
			Scope Create (SearchScopeKind kind) => new FindInFilesRequest { Pattern = "x", Scope = kind, Directory = directory.FullName }.CreateScope ();

			Assert.IsInstanceOf<AllOpenFilesScope> (Create (SearchScopeKind.OpenFiles));
			Assert.IsInstanceOf<DocumentScope> (Create (SearchScopeKind.Document));
			Assert.IsInstanceOf<DirectoryScope> (Create (SearchScopeKind.Directory));
		}
	}
}
