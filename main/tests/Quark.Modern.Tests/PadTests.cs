//
// PadTests.cs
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
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using MonoDevelop.Ide.Codons;
using NUnit.Framework;
using Quark.Modern.Hosting;
using Quark.Modern.Pads;
using Quark.Modern.Shell;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class PadTests
	{
		static async Task SettleAsync ()
		{
			for (var i = 0; i < 5; i++)
				await Task.Delay (20);
		}

		static PadWindow CreatePad (string id, string label) => new PadWindow (new PadCodon (new OutputPad (id, label, 1), id, label, "bottom", "md-output-icon"));

		[Test]
		public async Task TheOutputPadShowsWhatIsAppendedAndCanBeClearedAsync ()
		{
			var texts = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new OutputPad ("Build", "Build Output", 1);
				var result = new List<string> ();
				pad.Append ("Restoring…\n");
				pad.Append ("");
				pad.Append ("Building…\n");
				result.Add (pad.Text);
				await SettleAsync ();
				result.Add (pad.Text);
				pad.Clear ();
				await SettleAsync ();
				result.Add (pad.Text);
				return result;
			});

			Assert.AreEqual ("Restoring…\nBuilding…\n", texts[0]);
			Assert.AreEqual ("Restoring…\nBuilding…\n", texts[1]);
			Assert.AreEqual ("", texts[2]);
		}

		[Test]
		public async Task AProgressMonitorWritesItsLogErrorsAndConsoleToThePadAsync ()
		{
			var result = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new OutputPad ("Run", "Application Output", 1);
				pad.Append ("old output");
				var monitor = pad.BeginProgress ("Run");
				var reusable = pad.AllowReuse;
				await monitor.Log.WriteLineAsync ("log line");
				await monitor.ErrorLog.WriteLineAsync ("error log line");
				monitor.ReportWarning ("a warning");
				monitor.ReportError ("an error", null);
				await SettleAsync ();
				await monitor.Console.Out.WriteAsync ("stdout ");
				await monitor.Console.Error.WriteAsync ("stderr ");
				await monitor.Console.Log.WriteAsync ("console log");
				var consoleIn = await monitor.Console.In.ReadToEndAsync ();
				monitor.Dispose ();
				await SettleAsync ();
				return (pad.Text, Reusable: reusable, ReusableAfter: pad.AllowReuse, Current: pad.CurrentMonitor == monitor, In: consoleIn);
			});

			var nl = Environment.NewLine;
			Assert.AreEqual ($"log line{nl}error log line{nl}a warning{nl}an error{nl}stdout stderr console log", result.Text);
			Assert.IsFalse (result.Reusable);
			Assert.IsTrue (result.ReusableAfter);
			Assert.IsTrue (result.Current);
			Assert.AreEqual ("", result.In);
		}

		[Test]
		public async Task TheOutputPadHasAClearButtonAsync ()
		{
			var text = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var pad = new OutputPad ("Build", "Build Output", 1);
				pad.Append ("something");
				await SettleAsync ();
				var root = pad.Control.ToAvalonia ();
				root.GetLogicalDescendants ().OfType<Button> ().Single ().RaiseEvent (new RoutedEventArgs (Button.ClickEvent));
				await SettleAsync ();
				return pad.Text;
			});

			Assert.AreEqual ("", text);
		}

		[Test]
		public async Task ADockShowsTheFirstPadAndSwitchesBetweenPadsAsync ()
		{
			var steps = await ModernTestSession.OnUiThreadAsync (() => {
				var frame = new DockFrame (DockSide.Bottom);
				var errors = CreatePad ("ErrorList", "Error List");
				var output = CreatePad ("BuildOutput", "Build Output");
				var shown = new List<string> ();
				foreach (var pad in new[] { errors, output }) {
					pad.PadContentShown += (sender, args) => shown.Add ("shown " + pad.Id);
					pad.PadContentHidden += (sender, args) => shown.Add ("hidden " + pad.Id);
				}
				var result = new List<string> ();
				frame.Add (errors);
				frame.Add (errors);
				result.Add ($"{frame.Current.Id} pads={frame.Pads.Count}");
				frame.Add (output);
				output.Activate (false);
				result.Add ($"{frame.Current.Id} visible={output.Visible} content={output.Content?.GetType ().Name} tab={errors.Tab.Parent != null}");
				frame.Remove (output);
				result.Add ($"{frame.Current.Id} pads={frame.Pads.Count}");
				frame.Remove (errors);
				result.Add ($"{frame.Current?.Id ?? "none"} pads={frame.Pads.Count}");
				result.Add (string.Join (", ", shown));
				return result;
			});

			Assert.AreEqual ("ErrorList pads=1", steps[0]);
			Assert.AreEqual ("BuildOutput visible=True content=OutputPad tab=True", steps[1]);
			Assert.AreEqual ("ErrorList pads=1", steps[2]);
			Assert.AreEqual ("none pads=0", steps[3]);
			Assert.AreEqual ("shown ErrorList, hidden ErrorList, shown BuildOutput, hidden BuildOutput, shown ErrorList, hidden ErrorList", steps[4]);
		}

		[Test]
		public async Task APadWindowRaisesItsVisibilityEventsAsync ()
		{
			var events = await ModernTestSession.OnUiThreadAsync (() => {
				var pad = CreatePad ("Structure", "Structure");
				var result = new List<string> ();
				pad.VisibleChanged += (sender, args) => result.Add ("changed");
				pad.PadShown += (sender, args) => result.Add ("shown");
				pad.PadHidden += (sender, args) => result.Add ("hidden");
				pad.PadDestroyed += (sender, args) => result.Add ("destroyed");
				pad.Title = "Outline";
				pad.Visible = true;
				pad.Visible = true;
				pad.Visible = false;
				pad.Destroy ();
				result.Add (pad.Title);
				result.Add (pad.ContentVisible.ToString ());
				return string.Join (", ", result);
			});

			Assert.AreEqual ("changed, shown, changed, hidden, destroyed, Outline, False", events);
		}

		[Test]
		public async Task ThePadContentIsTheCommandTargetOfItsHostAsync ()
		{
			var target = await ModernTestSession.OnUiThreadAsync (() => {
				var pad = CreatePad ("Output", "Output");
				var host = (PadContentHost)pad.EnsureContent ();
				return (Same: ReferenceEquals (host, pad.EnsureContent ()), Target: host.GetDelegatedCommandTarget ()?.GetType ().Name);
			});

			Assert.IsTrue (target.Same);
			Assert.AreEqual ("OutputPad", target.Target);
		}

		[Test]
		public async Task ACollapseButtonAsksTheDockToHideAsync ()
		{
			var requested = await ModernTestSession.OnUiThreadAsync (() => {
				var frame = new DockFrame (DockSide.Left);
				var count = 0;
				frame.CollapseRequested += (sender, args) => count++;
				frame.GetLogicalDescendants ().OfType<Button> ().Single ().RaiseEvent (new RoutedEventArgs (Button.ClickEvent));
				return count;
			});

			Assert.AreEqual (1, requested);
		}
	}
}
