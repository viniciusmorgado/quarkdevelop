//
// SlnxFile.cs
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
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace MonoDevelop.Projects.MSBuild
{
	static class SlnxFile
	{
		public const string Extension = ".slnx";

		public const string SlnVersion = "12.00";

		public static bool IsSlnx (string file) => string.Equals (Path.GetExtension (file), Extension, StringComparison.OrdinalIgnoreCase);

		public static async Task<SlnFile> ReadAsync (string file, CancellationToken token = default)
		{
			var model = await SolutionSerializers.SlnXml.OpenAsync (file, token).ConfigureAwait (false);
			using var stream = new MemoryStream ();
			await SolutionSerializers.SlnFileV12.SaveAsync (stream, model, token).ConfigureAwait (false);
			stream.Position = 0;
			using var reader = new StreamReader (stream, Encoding.UTF8);
			var sln = new SlnFile ();
			sln.Read (reader);
			sln.FileName = file;
			return sln;
		}

		public static async Task WriteAsync (SlnFile sln, string file, CancellationToken token = default)
		{
			var text = new StringWriter ();
			sln.Write (text);
			using var stream = new MemoryStream (Encoding.UTF8.GetBytes (text.ToString ()));
			var model = await SolutionSerializers.SlnFileV12.OpenAsync (stream, token).ConfigureAwait (false);
			await SolutionSerializers.SlnXml.SaveAsync (file, model, token).ConfigureAwait (false);
			sln.FileName = file;
		}
	}
}
