//
// BreakpointGlyphs.cs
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

using System.Collections.Generic;
using Mono.Debugging.Client;
using MonoDevelop.Core;

namespace MonoDevelop.Debugger.Modern
{
	enum BreakpointGlyph
	{
		Enabled,
		Disabled,
		Invalid,
		Conditional,
		Tracepoint,
	}

	static class BreakpointGlyphs
	{
		public static Dictionary<int, BreakpointGlyph> ForFile (FilePath file)
		{
			var glyphs = new Dictionary<int, BreakpointGlyph> ();
			if (file.IsNullOrEmpty)
				return glyphs;
			foreach (var breakpoint in DebuggingService.Breakpoints.GetBreakpointsAtFile (file)) {
				if (breakpoint is RunToCursorBreakpoint)
					continue;
				glyphs[breakpoint.Line] = GlyphOf (breakpoint);
			}
			return glyphs;
		}

		static BreakpointGlyph GlyphOf (Breakpoint breakpoint)
		{
			if (!breakpoint.Enabled)
				return BreakpointGlyph.Disabled;
			if (DebuggingService.IsDebugging && IsInvalid (breakpoint.GetStatus (DebuggingService.DebuggerSession)))
				return BreakpointGlyph.Invalid;
			if (!breakpoint.HitAction.HasFlag (HitAction.Break) && (breakpoint.HitAction.HasFlag (HitAction.PrintExpression) || breakpoint.HitAction.HasFlag (HitAction.PrintTrace)))
				return BreakpointGlyph.Tracepoint;
			if (!string.IsNullOrEmpty (breakpoint.ConditionExpression) || breakpoint.HitCountMode != HitCountMode.None)
				return BreakpointGlyph.Conditional;
			return BreakpointGlyph.Enabled;
		}

		static bool IsInvalid (BreakEventStatus status) =>
			status == BreakEventStatus.Invalid || status == BreakEventStatus.NotBound || status == BreakEventStatus.BindError;
	}
}
