//
// MainLoopTests.cs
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
using System.Threading.Tasks;
using Avalonia.Threading;
using NUnit.Framework;
using Quark.Modern.Hosting;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class MainLoopTests
	{
		static readonly TimeSpan Limit = TimeSpan.FromSeconds (10);

		static async Task SettleAsync ()
		{
			for (var i = 0; i < 5; i++)
				await Task.Delay (20);
		}

		[Test]
		public async Task AnIdleHandlerRunsUntilItReturnsFalseAsync ()
		{
			var calls = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var count = 0;
				var done = new TaskCompletionSource ();
				loop.Idle (() => {
					count++;
					if (count < 3)
						return true;
					done.SetResult ();
					return false;
				});
				await done.Task.WaitAsync (Limit);
				await SettleAsync ();
				return count;
			});

			Assert.AreEqual (3, calls);
		}

		[Test]
		public async Task ARemovedIdleSourceStopsRunningAsync ()
		{
			var calls = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var count = 0;
				var started = new TaskCompletionSource ();
				uint id = 0;
				id = loop.Idle (() => {
					count++;
					started.TrySetResult ();
					return true;
				});
				await started.Task.WaitAsync (Limit);
				loop.RemoveSource (id);
				var afterRemoval = count;
				await SettleAsync ();
				return count - afterRemoval;
			});

			Assert.AreEqual (0, calls);
		}

		[Test]
		public async Task ATimeoutAddedFromABackgroundThreadRunsOnTheUiThreadAsync ()
		{
			var onUiThread = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var done = new TaskCompletionSource<bool> ();
				await Task.Run (() => loop.Timeout (5, () => {
					done.TrySetResult (Dispatcher.UIThread.CheckAccess ());
					return false;
				}));
				return await done.Task.WaitAsync (Limit);
			});

			Assert.IsTrue (onUiThread);
		}

		[Test]
		public async Task ATimeoutRemovedBeforeItStartsNeverRunsAsync ()
		{
			var calls = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var count = 0;
				var id = await Task.Run (() => loop.Timeout (5, () => {
					count++;
					return true;
				}));
				loop.RemoveSource (id);
				await SettleAsync ();
				return count;
			});

			Assert.AreEqual (0, calls);
		}

		[Test]
		public async Task ATimeoutRepeatsWhileItsHandlerReturnsTrueAsync ()
		{
			var calls = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var count = 0;
				var done = new TaskCompletionSource ();
				loop.Timeout (5, () => {
					count++;
					if (count < 2)
						return true;
					done.SetResult ();
					return false;
				});
				await done.Task.WaitAsync (Limit);
				await SettleAsync ();
				return count;
			});

			Assert.AreEqual (2, calls);
		}

		[Test]
		public async Task ARemovedTimeoutNeverFiresAsync ()
		{
			var fired = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var count = 0;
				var id = loop.Timeout (10, () => {
					count++;
					return true;
				});
				loop.RemoveSource (id);
				loop.RemoveSource (id);
				await SettleAsync ();
				return count;
			});

			Assert.AreEqual (0, fired);
		}

		[Test]
		public async Task InvokedActionsRunInOrderOnTheUserInterfaceThreadAsync ()
		{
			var order = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				using var loop = new ModernMainLoop ();
				var result = new List<string> ();
				var done = new TaskCompletionSource ();
				await Task.Run (() => {
					loop.Invoke (() => result.Add ("first " + Dispatcher.UIThread.CheckAccess ()));
					loop.Invoke (() => result.Add ("second " + Dispatcher.UIThread.CheckAccess ()));
					loop.Invoke (done.SetResult);
				});
				await done.Task.WaitAsync (Limit);
				return string.Join (", ", result);
			});

			Assert.AreEqual ("first True, second True", order);
		}

		[Test]
		public async Task RunPendingEventsRunsWhatWasPostedAsync ()
		{
			var ran = await ModernTestSession.OnUiThreadAsync (() => {
				using var loop = new ModernMainLoop ();
				var value = false;
				loop.Invoke (() => value = true);
				loop.RunPendingEvents (0);
				return value;
			});

			Assert.IsTrue (ran);
		}

		[Test]
		public void QuitCancelsTheQuitToken ()
		{
			using var loop = new ModernMainLoop ();
			var before = loop.QuitToken.IsCancellationRequested;

			loop.Quit ();

			Assert.IsFalse (before);
			Assert.IsTrue (loop.QuitToken.IsCancellationRequested);
		}
	}
}
