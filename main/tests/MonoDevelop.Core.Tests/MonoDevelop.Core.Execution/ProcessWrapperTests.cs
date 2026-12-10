//
// ProcessWrapperTests.cs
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
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace MonoDevelop.Core.Execution
{
	[TestFixture]
	public class ProcessWrapperTests
	{
		static readonly TimeSpan Limit = TimeSpan.FromSeconds (20);

		sealed class Running
		{
			readonly StringBuilder output = new StringBuilder ();

			public Running (string script, TimeSpan? gracePeriod = null)
			{
				Process = new ProcessWrapper ();
				if (gracePeriod != null)
					Process.StopGracePeriod = gracePeriod.Value;
				Process.StartInfo = new ProcessStartInfo ("/bin/sh") {
					ArgumentList = { "-c", script },
					RedirectStandardOutput = true,
					UseShellExecute = false,
				};
				Process.OutputStreamChanged += (sender, message) => {
					lock (output)
						output.Append (message);
				};
				Process.Start ();
			}

			public ProcessWrapper Process { get; }

			public string Output {
				get {
					lock (output)
						return output.ToString ();
				}
			}

			public async Task WaitForOutputAsync (string text)
			{
				var deadline = DateTime.UtcNow + Limit;
				while (!Output.Contains (text)) {
					if (DateTime.UtcNow > deadline)
						Assert.Fail ($"'{text}' was never written; output: {Output}");
					await Task.Delay (20);
				}
			}
		}

		const string StopsOnTerm = "trap 'echo stopping gracefully; exit 3' TERM; echo ready; while true; do sleep 0.05; done";

		const string IgnoresTerm = "trap '' TERM; echo ready; while true; do sleep 0.05; done";

		[Test]
		public async Task CancellingAsksTheProcessToStopSoItCanWriteItsShutdownAsync ()
		{
			var running = new Running (StopsOnTerm);
			using (running.Process) {
				await running.WaitForOutputAsync ("ready");

				running.Process.ProcessAsyncOperation.Cancel ();
				await running.Process.Task.WaitAsync (Limit);

				StringAssert.Contains ("stopping gracefully", running.Output);
				Assert.AreEqual (3, running.Process.ProcessAsyncOperation.ExitCode);
			}
		}

		[Test]
		public async Task TheOperationFinishesOnlyAfterTheShutdownOutputWasReadAsync ()
		{
			var running = new Running ("trap 'echo bye; exit 0' TERM; echo ready; while true; do sleep 0.05; done");
			using (running.Process) {
				await running.WaitForOutputAsync ("ready");

				running.Process.ProcessAsyncOperation.Cancel ();
				await running.Process.Task.WaitAsync (Limit);

				StringAssert.EndsWith ("bye\n", running.Output);
			}
		}

		[Test]
		public async Task AProcessThatIgnoresTheStopRequestIsKilledAfterTheGracePeriodAsync ()
		{
			var running = new Running (IgnoresTerm, TimeSpan.FromMilliseconds (300));
			using (running.Process) {
				await running.WaitForOutputAsync ("ready");
				var watch = Stopwatch.StartNew ();

				running.Process.ProcessAsyncOperation.Cancel ();
				await running.Process.Task.WaitAsync (Limit);

				Assert.IsTrue (running.Process.HasExited);
				Assert.GreaterOrEqual (watch.ElapsedMilliseconds, 250);
			}
		}

		[Test]
		public async Task DisposingKillsTheProcessAtOnceAsync ()
		{
			var running = new Running (IgnoresTerm, TimeSpan.FromSeconds (30));
			await running.WaitForOutputAsync ("ready");
			var id = running.Process.Id;

			running.Process.Dispose ();

			var deadline = DateTime.UtcNow + TimeSpan.FromSeconds (5);
			while (IsAlive (id) && DateTime.UtcNow < deadline)
				await Task.Delay (20);
			Assert.IsFalse (IsAlive (id));
		}

		static bool IsAlive (int id)
		{
			try {
				using var process = Process.GetProcessById (id);
				return !process.HasExited;
			} catch (ArgumentException) {
				return false;
			} catch (InvalidOperationException) {
				return false;
			}
		}

		[Test]
		public async Task CancellingAFinishedProcessKeepsItsExitCodeAsync ()
		{
			var running = new Running ("echo done; exit 7");
			using (running.Process) {
				await running.Process.Task.WaitAsync (Limit);
				running.Process.ProcessAsyncOperation.Cancel ();

				Assert.AreEqual (7, running.Process.ProcessAsyncOperation.ExitCode);
				Assert.AreEqual ("done\n", running.Output);
			}
		}
	}
}
