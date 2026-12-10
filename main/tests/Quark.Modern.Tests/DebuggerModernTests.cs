//
// DebuggerModernTests.cs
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

#pragma warning disable CS0618

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Mono.Addins;
using Mono.Debugging.Backend;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Debugger;
using MonoDevelop.Debugger.Modern;
using NUnit.Framework;
using Quark.Modern.Editor;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class DebuggerModernTests
	{
		[OneTimeSetUp]
		public void Compose () => ModernEditorComposition.EnsureComposed ();

		const string Code = "class C\n{\n    void M ()\n    {\n        int x = 1;\n    }\n}\n";

		static async Task<T> WithEditorAsync<T> (Func<ICodeEditorHost, DebuggerEditorExtension, T> action)
		{
			return await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var view = new ModernTextEditorView (new MonoDevelop.Ide.Editor.BufferTextDocument (Code, "/tmp/quark-modern-tests/Debugged.cs", "text/x-csharp"), true);
				var editor = new MonoDevelop.Ide.Editor.TextEditor (view, MonoDevelop.Ide.Editor.TextEditorType.Default);
				var window = new Window { Width = 800, Height = 600, Content = (Control)view.CreateNativeControl () };
				window.Show ();
				window.UpdateLayout ();
				try {
					await Task.Delay (20);
					return action (view, view.HostExtensions.OfType<DebuggerEditorExtension> ().Single ());
				} finally {
					DebuggingService.Breakpoints.Clear ();
					window.Close ();
					editor.Dispose ();
				}
			});
		}

		[Test]
		public async Task TheEditorGetsTheBreakpointMarginAndTheDebugLineRendererAsync ()
		{
			var parts = await WithEditorAsync ((editor, extension) => (
				first: editor.TextArea.LeftMargins.FirstOrDefault () == extension.Margin,
				renderers: editor.TextArea.TextView.BackgroundRenderers.OfType<DebugLineRenderer> ().Count ()));

			Assert.IsTrue (parts.first);
			Assert.AreEqual (1, parts.renderers);
		}

		[Test]
		public async Task ClickingALineTogglesABreakpointAtItsFirstColumnAsync ()
		{
			var states = await WithEditorAsync ((editor, extension) => {
				var added = extension.ToggleBreakpointAt (5);
				var atLine = DebuggingService.Breakpoints.GetBreakpointsAtFileLine (editor.FileName, 5).Select (b => (b.Line, b.Column)).ToList ();
				var glyphs = BreakpointGlyphs.ForFile (editor.FileName);
				extension.ToggleBreakpointAt (5);
				var after = DebuggingService.Breakpoints.GetBreakpointsAtFileLine (editor.FileName, 5).Count;
				return (added: added != null, atLine, glyph: glyphs.GetValueOrDefault (5, BreakpointGlyph.Invalid), after);
			});

			Assert.IsTrue (states.added);
			CollectionAssert.AreEqual (new[] { (5, 9) }, states.atLine);
			Assert.AreEqual (BreakpointGlyph.Enabled, states.glyph);
			Assert.AreEqual (0, states.after);
		}

		[Test]
		public async Task TheGlyphFollowsTheBreakpointStateAsync ()
		{
			var glyphs = await WithEditorAsync ((editor, extension) => {
				var breakpoint = extension.ToggleBreakpointAt (5);
				var states = new List<BreakpointGlyph> ();
				breakpoint.Enabled = false;
				states.Add (BreakpointGlyphs.ForFile (editor.FileName)[5]);
				breakpoint.Enabled = true;
				breakpoint.ConditionExpression = "x > 0";
				states.Add (BreakpointGlyphs.ForFile (editor.FileName)[5]);
				breakpoint.ConditionExpression = null;
				breakpoint.HitAction = HitAction.PrintExpression;
				states.Add (BreakpointGlyphs.ForFile (editor.FileName)[5]);
				return states;
			});

			CollectionAssert.AreEqual (new[] { BreakpointGlyph.Disabled, BreakpointGlyph.Conditional, BreakpointGlyph.Tracepoint }, glyphs);
		}

		[Test]
		public async Task NoExecutionLineIsShownWithoutADebugSessionAsync ()
		{
			var point = await WithEditorAsync ((editor, extension) => ExecutionLocation.In (editor.FileName));

			Assert.IsNull (point);
		}

		[TestCase ("var total = order.Lines.Count;", 19, "order.Lines")]
		[TestCase ("var total = order.Lines.Count;", 5, "total")]
		[TestCase ("var total = order.Lines.Count;", 11, null)]
		[TestCase ("var ratio = 1.5;", 14, null)]
		[TestCase ("Use (@class);", 6, "@class")]
		public void TheExpressionAtTheCaretIsAnIdentifierOrAMemberChain (string text, int offset, string expected)
		{
			Assert.AreEqual (expected, ExpressionText.At (text, offset));
		}

		const string DataTipCode = "class C\n{\n    int count;\n    void M (Order order, int[] items)\n    {\n        var total = order.Lines.Count + this.count;\n        Log (order.Customer.Name);\n        foreach (var item in items)\n            items[0]++;\n    }\n}\n";

		[TestCase ("order.Lines.Count", 13, "order.Lines.Count")]
		[TestCase ("order.Lines", 9, "order.Lines")]
		[TestCase ("order.Lines", 0, "order")]
		[TestCase ("total", 1, "total")]
		[TestCase ("this.count", 6, "this.count")]
		[TestCase ("this.count", 1, "this")]
		[TestCase ("order.Customer.Name", 16, "order.Customer.Name")]
		[TestCase ("order.Customer.Name", 9, "order.Customer")]
		[TestCase ("Log (", 1, null)]
		[TestCase ("Order order", 2, null)]
		[TestCase ("Order order", 7, "order")]
		[TestCase ("var item", 5, "item")]
		[TestCase ("var total", 1, null)]
		[TestCase ("int count", 5, "count")]
		public void TheDataTipEvaluatesTheVariableOrMemberChainUnderThePointer (string anchor, int delta, string expected)
		{
			var offset = DataTipCode.IndexOf (anchor, StringComparison.Ordinal) + delta;

			Assert.AreEqual (expected, DataTipExpression.At (DataTipCode, offset, "/tmp/Order.cs"));
		}

		[Test]
		public void OutsideCSharpTheDataTipUsesTheIdentifierChain ()
		{
			Assert.AreEqual ("person.Name", DataTipExpression.At ("let x = person.Name", 16, "/tmp/Script.fs"));
		}

		[Test]
		public async Task TheDataTipShowsTheValueInAValueListAsync ()
		{
			var rows = await WithEditorAsync ((editor, extension) => {
				var value = ObjectValue.CreatePrimitive (null, new ObjectPath ("total"), "int", new EvaluationResult ("42"), ObjectValueFlags.None);
				extension.DataTip.Show ("total", value, null, new Avalonia.Point (10, 10));
				var shown = (extension.DataTip.IsOpen, extension.DataTip.Expression, Describe (extension.DataTip.List));
				extension.DataTip.Close ();
				return (shown, closed: extension.DataTip.IsOpen);
			});

			Assert.AreEqual ((true, "total", "0 total 42"), rows.shown);
			Assert.IsFalse (rows.closed);
		}

		[Test]
		public async Task ExpandingAndCollapsingANodeShowsAndHidesItsChildrenAsync ()
		{
			var rows = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var controller = new ObjectValueTreeViewController ();
				var list = new ObjectValueList (controller);
				var order = new TestNode ("order", "{Order}", new TestNode ("Id", "7"), new TestNode ("Total", "12.5"));
				controller.AddValue (order);
				var snapshots = new List<string> { Describe (list) };
				list.Toggle (order);
				await WaitForAsync (() => list.Rows.Count == 3);
				snapshots.Add (Describe (list));
				list.Toggle (order);
				snapshots.Add (Describe (list));
				return snapshots;
			});

			Assert.AreEqual ("0 order {Order}", rows[0]);
			Assert.AreEqual ("0 order {Order} | 1 Id 7 | 1 Total 12.5", rows[1]);
			Assert.AreEqual ("0 order {Order}", rows[2]);
		}

		[Test]
		public async Task ALongEnumerableIsPagedBehindShowMoreAsync ()
		{
			var counts = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var controller = new ObjectValueTreeViewController ();
				var list = new ObjectValueList (controller);
				var items = new TestNode ("items", "Count = 30", Enumerable.Range (0, 30).Select (i => new TestNode ($"[{i}]", i.ToString (System.Globalization.CultureInfo.InvariantCulture))).ToArray ()) { Enumerable = true };
				controller.AddValue (items);
				list.Toggle (items);
				await WaitForAsync (() => list.Rows.Count > 1);
				var firstPage = (rows: list.Rows.Count (r => r.Kind == ValueRowKind.Value), more: list.Rows.Any (r => r.Kind == ValueRowKind.ShowMore));
				list.LoadMore (items);
				await WaitForAsync (() => !list.Rows.Any (r => r.Kind == ValueRowKind.ShowMore));
				return (firstPage, all: list.Rows.Count (r => r.Kind == ValueRowKind.Value));
			});

			Assert.AreEqual ((1 + ObjectValueTreeViewController.MaxEnumerableChildrenToFetch, true), counts.firstPage);
			Assert.AreEqual (31, counts.all);
		}

		[Test]
		public async Task EditingAValueSetsItThroughTheControllerAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var controller = new ObjectValueTreeViewController { AllowEditing = true };
				var list = new ObjectValueList (controller) { AllowEditing = true };
				var count = new TestNode ("count", "1") { Editable = true };
				var name = new TestNode ("name", "\"a\"");
				controller.AddValue (count);
				controller.AddValue (name);
				var readOnly = list.BeginEditValue (name);
				var started = list.BeginEditValue (count);
				var changed = list.CommitValue (count, "42");
				return (readOnly, started, changed, count.Value);
			});

			Assert.AreEqual ((false, true, true, "42"), result);
		}

		[Test]
		public async Task TheWatchListEndsWithARowToAddAnExpressionAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var controller = new ObjectValueTreeViewController (true);
				var list = new ObjectValueList (controller);
				var added = new List<string> ();
				controller.ExpressionAdded += (sender, args) => added.Add (args.Expression);
				var empty = list.Rows.Select (r => r.Kind).ToList ();
				list.AddExpression ("  total * 2 ");
				return (empty: string.Join (",", empty), added: string.Join (",", added), names: string.Join (",", list.Rows.Where (r => r.Kind == ValueRowKind.Value).Select (r => r.Node.Name)), last: list.Rows[^1].Kind);
			});

			Assert.AreEqual (("AddExpression", "total * 2", "total * 2", ValueRowKind.AddExpression), result);
		}

		[Test]
		public void TheMainThreadIsNamedAndTheActiveOneIsMarked ()
		{
			var main = new ThreadInfo (1, 1, null, "Program.Main ()");
			var worker = new ThreadInfo (1, 9, "Worker", "Job.Run ()");

			Assert.AreEqual (new ThreadRow (main, 1, "Main Thread", "Program.Main ()", true), ThreadsPad.RowOf (main, main));
			Assert.AreEqual (new ThreadRow (worker, 9, "Worker", "Job.Run ()", false), ThreadsPad.RowOf (worker, main));
		}

		[Test]
		public void BreakpointRowsDescribeTheirLocation ()
		{
			var line = new Breakpoint ("/src/App/Program.cs", 12);
			var function = new FunctionBreakpoint ("App.Program.Main", "C#");
			var catchpoint = new Catchpoint ("System.InvalidOperationException");

			Assert.AreEqual (("Line 12", "Program.cs"), (BreakpointsPad.LocationOf (line), BreakpointsPad.FileOf (line)));
			Assert.AreEqual (("App.Program.Main", ""), (BreakpointsPad.LocationOf (function), BreakpointsPad.FileOf (function)));
			Assert.AreEqual ("When System.InvalidOperationException is thrown", BreakpointsPad.LocationOf (catchpoint));
		}

		[Test]
		public void TheImmediatePadPrintsTheValueOrTheError ()
		{
			var options = EvaluationOptions.DefaultOptions;
			var value = ObjectValue.CreatePrimitive (null, new ObjectPath ("x"), "int", new EvaluationResult ("42"), ObjectValueFlags.None);
			var error = ObjectValue.CreateError (null, new ObjectPath ("y"), "", "The name 'y' does not exist", ObjectValueFlags.None);

			Assert.AreEqual ("42", ImmediatePad.Format (value, options));
			Assert.AreEqual ("The name 'y' does not exist", ImmediatePad.Format (error, options));
		}

		[Test]
		public void TheModernPresenterIsRegistered ()
		{
			var presenters = AddinManager.GetExtensionObjects<IDebuggerPresenter> ("/MonoDevelop/Debugging/Presenters", true);

			Assert.IsInstanceOf<ModernDebuggerPresenter> (presenters.FirstOrDefault ());
		}

		static string Describe (ObjectValueList list) =>
			string.Join (" | ", list.Rows.Select (r => $"{r.Depth} {r.Node.Name} {r.Node.Value}"));

		static async Task WaitForAsync (Func<bool> condition)
		{
			for (var i = 0; i < 200 && !condition (); i++)
				await Task.Delay (10);
		}

		sealed class TestNode : ObjectValueNode
		{
			readonly TestNode[] children;
			string value;

			public TestNode (string name, string value, params TestNode[] children) : base (name)
			{
				this.value = value;
				this.children = children;
			}

			public bool Enumerable { get; init; }

			public bool Editable { get; init; }

			public override string Value => value;

			public override string DisplayValue => value;

			public override bool HasChildren => children.Length > 0;

			public override bool IsEnumerable => Enumerable;

			public override bool CanEdit => Editable;

			public override void SetValue (string newValue) => value = newValue;

			protected override Task<IList<ObjectValueNode>> OnLoadChildrenAsync (CancellationToken cancellationToken) =>
				Task.FromResult<IList<ObjectValueNode>> (children);

			protected override Task<Tuple<IList<ObjectValueNode>, bool>> OnLoadChildrenAsync (int index, int count, CancellationToken cancellationToken)
			{
				var page = children.Skip (index).Take (count).ToList<ObjectValueNode> ();
				return Task.FromResult (Tuple.Create<IList<ObjectValueNode>, bool> (page, index + page.Count >= children.Length));
			}
		}
	}
}
