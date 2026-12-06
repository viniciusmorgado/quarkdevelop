//
// SearchResult.cs
//
// Author:
//   Mike Krüger <mkrueger@novell.com>
//
// Copyright (C) 2008 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Highlighting;
using System.Collections.Generic;
using MonoDevelop.Projects;
using System;
using MonoDevelop.Components;
using MonoDevelop.Ide.TypeSystem;
using System.Text;
using MonoDevelop.Core;
using System.Threading;
using System.Threading.Tasks;

namespace MonoDevelop.Ide.FindInFiles
{
	public class SearchResult
	{
		public virtual FileProvider FileProvider { get; private set; }

		public int Offset { get; set; }
		public int Length { get; set; }

		public virtual string FileName {
			get {
				return FileProvider.FileName;
			}
		}

		#region Cached data
		private List<Project> projects;
		public List<Project> Projects {
			get {
				if (projects == null) {
					projects = new List<Project> (IdeApp.Workspace.GetProjectsContainingFile (FileName));
				}
				return projects;
			}
		}

		internal DocumentLocation? location;
		internal string copyData;
		internal string markup, selectedMarkup;

		internal const int maximumMarkupLength = 475;

		internal static string FormatMarkup (string str, bool trimeStart, bool trimEnd, int tabSize)
		{
			var result = StringBuilderCache.Allocate ();
			var tab = new string (' ', tabSize);
			if (trimeStart)
				result.Append ('…');
			foreach (var ch in str) {
				if (ch == '\n' || ch == '\r')
					continue;
				if (ch == '\t') {
					result.Append (tab);
					continue;
				}
				result.Append (ch);
			}
			if (trimEnd)
				result.Append ('…');
			return StringBuilderCache.ReturnAndFree (result);
		}

		internal static int TranslateIndexToUTF8 (string text, int index)
		{
			byte [] bytes = Encoding.UTF8.GetBytes (text);
			return Encoding.UTF8.GetCharCount (bytes, 0, index);
		}
		#endregion

		protected SearchResult (int offset, int length)
		{
			Offset = offset;
			Length = length;
		}

		public SearchResult (FileProvider fileProvider, int offset, int length)
		{
			FileProvider = fileProvider;
			Offset = offset;
			Length = length;
		}

		public override string ToString ()
		{
			return string.Format("[SearchResult: FileProvider={0}, Offset={1}, Length={2}]", FileProvider, Offset, Length);
		}

		public virtual Components.HslColor GetBackgroundMarkerColor (EditorTheme style)
		{
			return SyntaxHighlightingService.GetColor (style, EditorThemeColors.FindHighlight);;
		}

		static TextEditor cachedEditor;
		static FileProvider cachedEditorFileProvider;

		internal TextEditor GetDocument ()
		{
			var fileProvider = FileProvider;
			if (cachedEditor == null || cachedEditor.IsDisposed || cachedEditor.FileName != FileName || cachedEditorFileProvider != fileProvider) {
				if (fileProvider == null)
					throw new InvalidOperationException ("FileProvider == null");
				var content = FileProvider.ReadString ();
				if (content == null)
					throw new InvalidOperationException ("FileProvider.ReadString () == null");
				cachedEditor?.Dispose ();
				cachedEditor = TextEditorFactory.CreateNewEditor (TextEditorFactory.CreateNewReadonlyDocument (new Core.Text.StringTextSource (content.ReadToEnd ()), FileName, IdeServices.DesktopService.GetMimeTypeForUri (FileName)));
				cachedEditorFileProvider = FileProvider;
			}
			return cachedEditor;
		}

	}
}