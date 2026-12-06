// DispatchService.cs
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
//

using System;
using System.Threading;
using System.Collections;
using System.Diagnostics;

using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MonoDevelop.Ide.Presentation;

namespace MonoDevelop.Ide
{
	public static class DispatchService
	{
		static GuiSyncContext guiContext;
		static IMainLoop mainLoop;

		internal static void Initialize (IMainLoop loop)
		{
			if (guiContext != null)
				return;

			guiContext = new GuiSyncContext ();
			mainLoop = loop;
			SynchronizationContext = loop.SynchronizationContext;
		}

		public static SynchronizationContext SynchronizationContext { get; private set; }

		public static void Invoke (Action action) => mainLoop.Invoke (action);

		public static uint Timeout (uint milliseconds, Func<bool> handler) => mainLoop.Timeout (milliseconds, handler);

		public static uint Idle (Func<bool> handler) => mainLoop.Idle (handler);

		public static void RemoveSource (uint id) => mainLoop.RemoveSource (id);

		internal static void QuitMainLoop () => mainLoop.Quit ();

		internal static void RunPendingEvents ()
		{
			RunPendingEvents (500);
		}

		internal static void RunPendingEvents (int minRunInterval) => mainLoop.RunPendingEvents (minRunInterval);

		/// <summary>
		/// This method executes an async method on the main thread, but does not
		/// technically block the calling thread. It does however "loop" and pumps
		/// events in the mean time. This is a workaround for times when some of our
		/// model (which is aync) is called by an external party (i.e. Roslyn) which
		/// does not support async methods and potentially causes a deadlock. 
		/// </summary>
		/// <param name="asyncMethod"></param>
		/// <remarks>See: https://github.com/mono/monodevelop/pull/7823</remarks>
		internal static void PumpingWait (Func<Task> asyncMethod)
		{
			// This method can be called by Roslyn or the editor in a context which is not the GTK UI context
			// that MonoDevelop uses. In that case, before starting async an operation that may queue
			// task continuations into the current context, we switch to the GTK context, so that
			// whatever is queued will be dispatched when we run RunPendingEvents.
			var oldContext = SynchronizationContext.Current;
			try {
				SynchronizationContext.SetSynchronizationContext (Runtime.MainSynchronizationContext);
				Task task = asyncMethod (); 
				// Can't wait for the task to finish synchronously since doing so would deadlock the UI thread.
				while (task != null && !task.IsCompleted) {
					DispatchService.RunPendingEvents (30);
				}
			} finally {
				SynchronizationContext.SetSynchronizationContext (oldContext);
			}
		}

		#region Animations

		/// <summary>
		/// Runs a delegate at regular intervals 
		/// </summary>
		/// <returns>
		/// An animation object. It can be disposed to stop the animation.
		/// </returns>
		/// <param name='animation'>
		/// The delegate to run. The return value if the number of milliseconds to wait until the delegate is run again.
		/// The execution will stop if the deletgate returns 0
		/// </param>
		public static IDisposable RunAnimation (Func<int> animation)
		{
			var ainfo = new AnimationInfo () {
				AnimationFunc = animation,
				NextDueTime = DateTime.Now
			};

			activeAnimations.Add (ainfo);
			
			// Don't immediately run the animation if we are going to do it in less than 20ms
			if (animationHandle == 0 || currentAnimationSpan > 20)
				ProcessAnimations ();
			return ainfo;
		}
		
		static List<AnimationInfo> activeAnimations = new List<AnimationInfo> ();
		static uint animationHandle;
		static int currentAnimationSpan;

		class AnimationInfo: IDisposable {
			public Func<int> AnimationFunc;
			public DateTime NextDueTime;

			public void Dispose ()
			{
				DispatchService.StopAnimation (this);
			}
		}

		static bool ProcessAnimations ()
		{
			DateTime now = DateTime.Now;

			foreach (var a in activeAnimations.Where (an => an.NextDueTime <= now).ToArray ()) {
				int ms = a.AnimationFunc ();
				if (ms <= 0) {
					activeAnimations.Remove (a);
				} else
					a.NextDueTime = DateTime.Now + TimeSpan.FromMilliseconds (ms);
			}

			if (activeAnimations.Count == 0) {
				// No more animations
				animationHandle = 0;
				return false;
			}

			var nextDueTime = activeAnimations.Min (a => a.NextDueTime);

			int nms = (int) (nextDueTime - DateTime.Now).TotalMilliseconds;
			if (nms < 20)
				nms = 20;

			// Don't re-schedule if the current time span is more or less the same as the previous one
			if (animationHandle != 0 && Math.Abs (nms - currentAnimationSpan) <= 3)
				return true;

			currentAnimationSpan = nms;
			animationHandle = Timeout ((uint)currentAnimationSpan, ProcessAnimations);
			return false;
		}

		static void StopAnimation (AnimationInfo a)
		{
			activeAnimations.Remove (a);
			if (activeAnimations.Count == 0 && animationHandle != 0) {
				RemoveSource (animationHandle);
				animationHandle = 0;
			}
		}

		#endregion
	}
}
