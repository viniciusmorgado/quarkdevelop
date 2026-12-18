//
// XwtTimerTests.cs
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
using System.Threading.Tasks;
using Avalonia.Threading;
using NUnit.Framework;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class XwtTimerTests
	{
		static readonly TimeSpan Limit = TimeSpan.FromSeconds (10);

		static async Task SettleAsync ()
		{
			for (var i = 0; i < 5; i++)
				await Task.Delay (20);
		}

		[Test]
		public async Task ATimerStartedFromABackgroundThreadRunsOnTheUiThreadAsync ()
		{
			var onUiThread = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var done = new TaskCompletionSource<bool> ();
				await Task.Run (() => Xwt.Application.TimeoutInvoke (0, () => {
					done.TrySetResult (Dispatcher.UIThread.CheckAccess ());
					return false;
				}));
				return await done.Task.WaitAsync (Limit);
			});

			Assert.IsTrue (onUiThread);
		}

		[Test]
		public async Task ATimerDisposedBeforeItStartsNeverRunsAsync ()
		{
			var calls = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var count = 0;
				var timer = await Task.Run (() => Xwt.Application.TimeoutInvoke (5, () => {
					count++;
					return true;
				}));
				timer.Dispose ();
				await SettleAsync ();
				return count;
			});

			Assert.AreEqual (0, calls);
		}

		[Test]
		public async Task ATimerRepeatsWhileItsHandlerReturnsTrueAsync ()
		{
			var calls = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var count = 0;
				var done = new TaskCompletionSource ();
				await Task.Run (() => Xwt.Application.TimeoutInvoke (5, () => {
					count++;
					if (count < 3)
						return true;
					done.TrySetResult ();
					return false;
				}));
				await done.Task.WaitAsync (Limit);
				await SettleAsync ();
				return count;
			});

			Assert.AreEqual (3, calls);
		}

		[Test]
		public async Task AnActionInvokedFromABackgroundThreadRunsOnTheUiThreadAsync ()
		{
			var onUiThread = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				var done = new TaskCompletionSource<bool> ();
				await Task.Run (() => Xwt.Application.Invoke (() => done.TrySetResult (Dispatcher.UIThread.CheckAccess ())));
				return await done.Task.WaitAsync (Limit);
			});

			Assert.IsTrue (onUiThread);
		}
	}
}
