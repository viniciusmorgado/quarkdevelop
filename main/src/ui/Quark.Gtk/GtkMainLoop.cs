// GtkMainLoop.cs
//
// Author:
//   Todd Berman  <tberman@off.net>
//   Lluis Sanchez Gual <lluis@novell.com>
//
// Copyright (c) 2005 Todd Berman  <tberman@off.net>
// Copyright (c) 2005 Novell, Inc (http://www.novell.com)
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
//

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide.Presentation;

namespace Quark.Gtk
{
	using Gtk = global::Gtk;

	sealed class GtkMainLoop : IMainLoop
	{
		class GtkSynchronizationContext : SynchronizationContext
		{
			[UnmanagedFunctionPointer (CallingConvention.Cdecl)]
			internal delegate bool GSourceFuncInternal (IntPtr ptr);

			internal class TimeoutProxy
			{
				internal SendOrPostCallback d;
				object state;
				ManualResetEventSlim resetEvent;

				public TimeoutProxy (SendOrPostCallback d, object state) : this (d, state, null)
				{
				}

				public TimeoutProxy (SendOrPostCallback d, object state, ManualResetEventSlim lockObject)
				{
					this.d = d;
					this.state = state;
					this.resetEvent = lockObject;
				}

				internal static readonly GSourceFuncInternal SourceHandler = HandlerInternal;

				static bool HandlerInternal (IntPtr data)
				{
					var proxy = (TimeoutProxy)((GCHandle)data).Target;

					try {
						proxy.d (proxy.state);
					} catch (Exception e) {
						GLib.ExceptionManager.RaiseUnhandledException (e, false);
					} finally {
						proxy.resetEvent?.Set ();
					}
					return false;
				}
			}

			const int defaultPriority = 0;

			[DllImport ("libglib-2.0-0.dll", CallingConvention = CallingConvention.Cdecl)]
			static extern uint g_timeout_add_full (int priority, uint interval, GSourceFuncInternal d, IntPtr data, GLib.DestroyNotify notify);

			class ExceptionWithStackTraceWithoutThrowing : Exception
			{
				readonly string stacktrace;

				public ExceptionWithStackTraceWithoutThrowing (string message) : base (message)
				{
					stacktrace = Environment.StackTrace;
				}

				public override string StackTrace => stacktrace;
			}

			static void AddTimeout (TimeoutProxy proxy)
			{
				if (proxy.d == null) {
					// Create an exception without throwing it, as throwing is expensive and these exceptions can be
					// hit a lot of times.

					const string exceptionMessage = "Unexpected null delegate sent to synchronization context";
					LoggingService.LogInternalError (exceptionMessage,
													 new ExceptionWithStackTraceWithoutThrowing (exceptionMessage));

					// Return here without queueing the UI operation. Async calls which await on the given callback
					// will continue immediately, but at least we won't crash.
					// Having a null continuation won't do anything anyway.
					return;
				}

				var gch = GCHandle.Alloc (proxy);

				g_timeout_add_full (defaultPriority, 0, TimeoutProxy.SourceHandler, (IntPtr)gch, GLib.DestroyHelper.NotifyHandler);
			}

			public override void Post (SendOrPostCallback d, object state)
			{
				var proxy = new TimeoutProxy (d, state);
				AddTimeout (proxy);
			}

			public override void Send (SendOrPostCallback d, object state)
			{
				if (Runtime.IsMainThread) {
					d (state);
					return;
				}

				using (var ob = new ManualResetEventSlim (false)) {
					var proxy = new TimeoutProxy (d, state, ob);

					AddTimeout (proxy);
					ob.Wait ();
				}
			}

			public override SynchronizationContext CreateCopy ()
			{
				return new GtkSynchronizationContext ();
			}
		}

		public SynchronizationContext SynchronizationContext { get; } = new GtkSynchronizationContext ();

		public void Invoke (Action action)
		{
			Gtk.Application.Invoke ((sender, args) => action ());
		}

		public uint Timeout (uint milliseconds, Func<bool> handler)
		{
			return GLib.Timeout.Add (milliseconds, () => handler ());
		}

		public uint Idle (Func<bool> handler)
		{
			return GLib.Idle.Add (() => handler ());
		}

		public void RemoveSource (uint id)
		{
			GLib.Source.Remove (id);
		}

		public void Quit ()
		{
			Gtk.Application.Quit ();
		}

		DateTime lastPendingEvents;

		public void RunPendingEvents (int minRunInterval)
		{
			// The loop is limited to 1000 iterations as a workaround for an issue that some users
			// have experienced. Sometimes EventsPending starts return 'true' for all iterations,
			// causing the loop to never end.
			//
			// The loop is also by default limited to running at most twice a second as some of the classes
			// inheriting from BaseProgressMonitor call RunPendingEvents for every method invocation.
			// This means we pump the main loop dozens of times a second resulting in many screen
			// redraws and significantly slow down the running task.

			int maxLength = 20;
			Gdk.Threads.Enter ();
			Stopwatch sw = new Stopwatch ();
			sw.Start ();

			// Check for less than zero in case there's a system time change
			var diff = DateTime.UtcNow - lastPendingEvents;
			if (diff > TimeSpan.FromMilliseconds (minRunInterval) || diff < TimeSpan.Zero) {
				lastPendingEvents = DateTime.UtcNow;
				while (Gtk.Application.EventsPending () && sw.ElapsedMilliseconds < maxLength) {
					Gtk.Application.RunIteration (false);
				}
			}

			sw.Stop ();

			Gdk.Threads.Leave ();
		}
	}
}
