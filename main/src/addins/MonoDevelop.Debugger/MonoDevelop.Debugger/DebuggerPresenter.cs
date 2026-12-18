//
// DebuggerPresenter.cs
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

using System.Linq;
using System.Threading.Tasks;
using Mono.Addins;
using Mono.Debugging.Client;
using MonoDevelop.Core;

namespace MonoDevelop.Debugger
{
	static class DebuggerPresenter
	{
		const string PresentersPath = "/MonoDevelop/Debugging/Presenters";

		static IDebuggerPresenter current;

		public static IDebuggerPresenter Current => current ??= Load ();

		static IDebuggerPresenter Load ()
		{
			AddinManager.AddExtensionNodeHandler (PresentersPath, (sender, args) => current = null);
			return AddinManager.GetExtensionObjects<IDebuggerPresenter> (PresentersPath, true).FirstOrDefault () ?? new LoggingDebuggerPresenter ();
		}
	}

	sealed class LoggingDebuggerPresenter : IDebuggerPresenter
	{
		public void ShowExceptionCaught (ExceptionInfo exception, FilePath file, int line, int column) =>
			LoggingService.LogInfo ("Debugger: exception {0} at {1}:{2}", exception.Type, file, line);

		public void HideExceptionCaught ()
		{
		}

		public void UpdateBusyState (BusyStateEventArgs args)
		{
		}

		public bool IsBusyEvaluatorVisible => false;

		public void ShowBusyEvaluator ()
		{
		}

		public bool HasValueVisualizers (ObjectValue value) => false;

		public bool ShowValueVisualizer (ObjectValue value) => false;

		public bool ShowBreakpointProperties (ref BreakEvent breakEvent, BreakpointType breakpointType) => false;

		public void ShowExpressionEvaluator (string expression)
		{
		}

		public void AddWatch (string expression) => LoggingService.LogInfo ("Debugger: watch {0}", expression);

		public void Announce (string message)
		{
		}

		public void DebugApplication ()
		{
		}

		public void AttachToProcess ()
		{
		}

		public Task ShowNoSourceAsync (DebuggerSessionOptions options, StackFrame frame, bool disassemblySupported)
		{
			LoggingService.LogInfo ("Debugger: no source for {0}", frame.SourceLocation.MethodName);
			return Task.CompletedTask;
		}

		public bool HasDisassembly => false;

		public bool IsDisassemblyActive => false;

		public void ShowDisassembly ()
		{
		}

		public void SelectDisassembly ()
		{
		}

		public void UpdateDisassembly ()
		{
		}

		public void CloseDisassembly ()
		{
		}
	}
}
