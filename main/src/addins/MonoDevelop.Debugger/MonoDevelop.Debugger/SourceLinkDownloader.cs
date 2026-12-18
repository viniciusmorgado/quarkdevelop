//
// SourceLinkDownloader.cs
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
using System.Threading.Tasks;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Core.Web;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Documents;

namespace MonoDevelop.Debugger
{
	public static class SourceLinkDownloader
	{
		public static async Task<Document> DownloadAndOpenAsync (StackFrame frame)
		{
			var symbolCachePath = UserProfile.Current.CacheDir.Combine ("Symbols");
			var sourceLink = frame.SourceLocation.SourceLink;

			var pm = IdeApp.Workbench.ProgressMonitors.GetStatusProgressMonitor (
				GettextCatalog.GetString ("Downloading {0}", sourceLink.Uri),
				Stock.StatusDownload,
				true
			);

			Document doc = null;
			try {
				var downloadLocation = sourceLink.GetDownloadLocation (symbolCachePath);
				Directory.CreateDirectory (Path.GetDirectoryName (downloadLocation));
				DocumentRegistry.SkipNextChange (downloadLocation);

				var client = HttpClientProvider.CreateHttpClient (sourceLink.Uri);

				using (var stream = await client.GetStreamAsync (sourceLink.Uri).ConfigureAwait (false)) {
					using (var fs = new FileStream (downloadLocation, FileMode.Create))
						await stream.CopyToAsync (fs).ConfigureAwait (false);
				}

				frame.UpdateSourceFile (downloadLocation);

				int line = frame.SourceLocation.Line;

				doc = await Runtime.RunInMainThread (() => IdeApp.Workbench.OpenDocument (downloadLocation, null, line, 1, OpenDocumentOptions.Debugger));
			} catch (Exception ex) {
				LoggingService.LogInternalError ("Error downloading SourceLink file", ex);
			} finally {
				pm.Dispose ();
			}

			return doc;
		}
	}
}
