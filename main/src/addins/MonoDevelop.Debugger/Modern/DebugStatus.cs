//
// DebugStatus.cs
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
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;

namespace MonoDevelop.Debugger.Modern
{
	sealed class DebugStatusStartup : CommandHandler
	{
		protected override void Run ()
		{
			DebuggingService.DebugSessionStarted += OnChanged;
			DebuggingService.PausedEvent += OnChanged;
			DebuggingService.ResumedEvent += OnChanged;
			DebuggingService.StoppedEvent += OnStopped;
		}

		static void OnChanged (object sender, EventArgs e) => Dispatcher.UIThread.Post (DebugStatus.Refresh);

		static void OnStopped (object sender, EventArgs e) => Dispatcher.UIThread.Post (() => {
			ExceptionCard.Hide ();
			DebugStatus.Refresh ();
		});
	}

	static class DebugStatus
	{
		public static string Current { get; private set; } = "";

		public static void Refresh ()
		{
			var statusBar = IdeApp.Workbench?.StatusBar;
			if (!DebuggingService.IsDebugging) {
				if (Current.Length > 0)
					statusBar?.ShowReady ();
				Current = "";
				return;
			}
			Current = DebuggingService.IsPaused ? GettextCatalog.GetString ("Paused") : GettextCatalog.GetString ("Debugging");
			statusBar?.ShowMessage (Current);
		}
	}
}
