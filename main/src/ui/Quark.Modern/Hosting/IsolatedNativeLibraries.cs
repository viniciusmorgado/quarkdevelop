//
// IsolatedNativeLibraries.cs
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
using System.IO;
using System.Runtime.InteropServices;
using MonoDevelop.Core;

namespace Quark.Modern.Hosting
{
	static class IsolatedNativeLibraries
	{
		const int RtldNow = 0x2;
		const int RtldDeepBind = 0x8;

		static readonly string[] libraries = { "libHarfBuzzSharp.so", "libSkiaSharp.so" };

		public static void Load ()
		{
			if (!OperatingSystem.IsLinux ())
				return;
			foreach (var library in libraries) {
				var path = Find (library);
				if (path == null) {
					LoggingService.LogWarning ("Native library {0} not found next to the IDE", library);
					continue;
				}
				if (dlopen (System.Text.Encoding.UTF8.GetBytes (path + "\0"), RtldNow | RtldDeepBind) == IntPtr.Zero)
					LoggingService.LogWarning ("Could not load {0}: {1}", path, Marshal.PtrToStringAnsi (dlerror ()));
			}
		}

		static string Find (string library)
		{
			var baseDirectory = AppContext.BaseDirectory;
			var candidates = new[] {
				Path.Combine (baseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", library),
				Path.Combine (baseDirectory, "runtimes", "linux-" + RuntimeInformation.ProcessArchitecture.ToString ().ToLowerInvariant (), "native", library),
				Path.Combine (baseDirectory, library),
			};
			return Array.Find (candidates, File.Exists);
		}

		[DllImport ("libc.so.6")]
		static extern IntPtr dlopen (byte[] nullTerminatedUtf8Path, int flags);

		[DllImport ("libc.so.6")]
		static extern IntPtr dlerror ();
	}
}
