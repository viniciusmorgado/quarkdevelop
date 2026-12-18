//
// ExecutionLocation.cs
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

using Mono.Debugging.Client;
using MonoDevelop.Core;

namespace MonoDevelop.Debugger.Modern
{
	readonly record struct ExecutionPoint (int Line, int Column, int EndLine, int EndColumn, bool IsCurrentFrame);

	static class ExecutionLocation
	{
		public static ExecutionPoint? In (FilePath file)
		{
			if (file.IsNullOrEmpty || !DebuggingService.IsPaused)
				return null;
			var location = InFile (DebuggingService.NextStatementLocation, file)
				?? InFile (DebuggingService.CurrentFrame?.SourceLocation, file)
				?? InFile (DebuggingService.GetCurrentVisibleFrame ()?.SourceLocation, file);
			if (location == null || location.Line <= 0)
				return null;
			return new ExecutionPoint (location.Line, location.Column, location.EndLine, location.EndColumn, DebuggingService.CurrentFrameIndex == 0);
		}

		static SourceLocation InFile (SourceLocation location, FilePath file)
		{
			if (location == null || string.IsNullOrEmpty (location.FileName))
				return null;
			return new FilePath (location.FileName).FullPath == file.FullPath ? location : null;
		}
	}
}
