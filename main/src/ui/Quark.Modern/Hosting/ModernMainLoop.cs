//
// ModernMainLoop.cs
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
using System.Diagnostics;
using System.Threading;
using Avalonia.Threading;
using MonoDevelop.Ide.Presentation;

namespace Quark.Modern.Hosting
{
	sealed class ModernMainLoop : IMainLoop, IDisposable
	{
		readonly Dictionary<uint, Action> sources = new Dictionary<uint, Action> ();
		readonly CancellationTokenSource quit = new CancellationTokenSource ();
		uint lastId;

		public ModernMainLoop ()
		{
			SynchronizationContext = new AvaloniaSynchronizationContext ();
		}

		public SynchronizationContext SynchronizationContext { get; }

		public CancellationToken QuitToken => quit.Token;

		public void Dispose () => quit.Dispose ();

		public void Invoke (Action action) => Dispatcher.UIThread.Post (action, DispatcherPriority.Normal);

		public uint Timeout (uint milliseconds, Func<bool> handler)
		{
			DispatcherTimer timer = null;
			var cancelled = false;
			var id = Register (() => {
				cancelled = true;
				timer?.Stop ();
			});
			void Start ()
			{
				if (cancelled)
					return;
				timer = new DispatcherTimer (DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds (Math.Max (1, milliseconds)) };
				timer.Tick += (sender, args) => {
					if (!handler ())
						RemoveSource (id);
				};
				timer.Start ();
			}
			if (Dispatcher.UIThread.CheckAccess ())
				Start ();
			else
				Dispatcher.UIThread.Post (Start);
			return id;
		}

		public uint Idle (Func<bool> handler)
		{
			var active = true;
			var id = Register (() => active = false);
			void Run ()
			{
				if (!active)
					return;
				if (handler ())
					Dispatcher.UIThread.Post (Run, DispatcherPriority.Background);
				else
					RemoveSource (id);
			}
			Dispatcher.UIThread.Post (Run, DispatcherPriority.Background);
			return id;
		}

		uint Register (Action cancel)
		{
			lock (sources) {
				var id = ++lastId;
				sources[id] = cancel;
				return id;
			}
		}

		public void RemoveSource (uint id)
		{
			Action cancel;
			lock (sources) {
				if (!sources.Remove (id, out cancel))
					return;
			}
			if (Dispatcher.UIThread.CheckAccess ())
				cancel ();
			else
				Dispatcher.UIThread.Post (cancel);
		}

		public void RunPendingEvents (int minRunInterval)
		{
			var watch = Stopwatch.StartNew ();
			do {
				Dispatcher.UIThread.RunJobs ();
			} while (minRunInterval > 0 && watch.ElapsedMilliseconds < minRunInterval);
		}

		public void Quit () => quit.Cancel ();
	}
}
