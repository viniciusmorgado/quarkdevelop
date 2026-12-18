//
// UiTimer.cs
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
using Avalonia.Threading;

namespace Quark.Modern.Drawing
{
	sealed class UiTimer
	{
		readonly Func<bool> action;
		readonly TimeSpan interval;
		DispatcherTimer timer;
		volatile bool cancelled;

		UiTimer (Func<bool> action, TimeSpan interval)
		{
			this.action = action;
			this.interval = interval < TimeSpan.FromMilliseconds (1) ? TimeSpan.FromMilliseconds (1) : interval;
		}

		public static UiTimer Start (Func<bool> action, TimeSpan interval)
		{
			var uiTimer = new UiTimer (action, interval);
			OnUiThread (uiTimer.Begin);
			return uiTimer;
		}

		public void Cancel ()
		{
			cancelled = true;
			OnUiThread (Stop);
		}

		void Begin ()
		{
			if (cancelled)
				return;
			timer = new DispatcherTimer (DispatcherPriority.Normal) { Interval = interval };
			timer.Tick += OnTick;
			timer.Start ();
		}

		void OnTick (object sender, EventArgs e)
		{
			if (cancelled || !action ())
				Stop ();
		}

		void Stop ()
		{
			if (timer == null)
				return;
			timer.Stop ();
			timer.Tick -= OnTick;
			timer = null;
		}

		static void OnUiThread (Action action)
		{
			if (Dispatcher.UIThread.CheckAccess ())
				action ();
			else
				Dispatcher.UIThread.Post (action);
		}
	}
}
