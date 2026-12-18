//
// IDebuggerPresenter.cs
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

using System.Threading.Tasks;
using Mono.Debugging.Client;
using MonoDevelop.Core;

namespace MonoDevelop.Debugger
{
	public interface IDebuggerPresenter
	{
		void ShowExceptionCaught (ExceptionInfo exception, FilePath file, int line, int column);

		void HideExceptionCaught ();

		void UpdateBusyState (BusyStateEventArgs args);

		bool IsBusyEvaluatorVisible { get; }

		void ShowBusyEvaluator ();

		bool HasValueVisualizers (ObjectValue value);

		bool ShowValueVisualizer (ObjectValue value);

		bool ShowBreakpointProperties (ref BreakEvent breakEvent, BreakpointType breakpointType);

		void ShowExpressionEvaluator (string expression);

		void AddWatch (string expression);

		void Announce (string message);

		void DebugApplication ();

		void AttachToProcess ();

		Task ShowNoSourceAsync (DebuggerSessionOptions options, StackFrame frame, bool disassemblySupported);

		bool HasDisassembly { get; }

		bool IsDisassemblyActive { get; }

		void ShowDisassembly ();

		void SelectDisassembly ();

		void UpdateDisassembly ();

		void CloseDisassembly ();
	}
}
