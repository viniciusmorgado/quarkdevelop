//
// ModernDebuggerPresenter.cs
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
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using Quark.Modern.Hosting;

namespace MonoDevelop.Debugger.Modern
{
	sealed class ModernDebuggerPresenter : IDebuggerPresenter
	{
		bool busy;

		public void ShowExceptionCaught (ExceptionInfo exception, FilePath file, int line, int column) =>
			ExceptionCard.Show (exception, file, line);

		public void HideExceptionCaught () => ExceptionCard.Hide ();

		public void UpdateBusyState (BusyStateEventArgs args)
		{
			if (args.IsBusy) {
				busy = true;
				IdeApp.Workbench.StatusBar.ShowWarning (GettextCatalog.GetString ("The debugger is evaluating an expression. You can wait for it or stop debugging."));
			} else if (busy) {
				busy = false;
				DebugStatus.Refresh ();
			}
		}

		public bool IsBusyEvaluatorVisible => busy;

		public void ShowBusyEvaluator () =>
			IdeApp.Workbench.StatusBar.ShowWarning (GettextCatalog.GetString ("The debugger is evaluating an expression. You can wait for it or stop debugging."));

		public bool HasValueVisualizers (ObjectValue value) => false;

		public bool ShowValueVisualizer (ObjectValue value)
		{
			Unavailable.Notify (GettextCatalog.GetString ("Value visualizers"));
			return false;
		}

		public bool ShowBreakpointProperties (ref BreakEvent breakEvent, BreakpointType breakpointType)
		{
			Unavailable.Notify (GettextCatalog.GetString ("Breakpoint properties"));
			return false;
		}

		public void ShowExpressionEvaluator (string expression) => DebugPads.Immediate (expression);

		public void AddWatch (string expression) => DebugPads.AddWatch (expression);

		public void Announce (string message) => IdeApp.Workbench.StatusBar.ShowMessage (message);

		public void DebugApplication () => Unavailable.Notify (GettextCatalog.GetString ("Debug Application"));

		public void AttachToProcess () => Unavailable.Notify (GettextCatalog.GetString ("Attach to Process"));

		public Task ShowNoSourceAsync (DebuggerSessionOptions options, StackFrame frame, bool disassemblySupported)
		{
			var method = string.IsNullOrEmpty (frame.SourceLocation.MethodName) ? frame.AddressSpace : frame.SourceLocation.MethodName;
			IdeApp.Workbench.StatusBar.ShowWarning (GettextCatalog.GetString ("No source available for {0}", method));
			return Task.CompletedTask;
		}

		public bool HasDisassembly => false;

		public bool IsDisassemblyActive => false;

		public void ShowDisassembly () => Unavailable.Notify (GettextCatalog.GetString ("Disassembly"));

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
