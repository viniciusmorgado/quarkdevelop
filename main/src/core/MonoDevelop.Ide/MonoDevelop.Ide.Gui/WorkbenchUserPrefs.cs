// 
// WorkbenchUserPrefs.cs
//  
// Author:
//       Lluis Sanchez Gual <lluis@novell.com>
//       Mike Krüeger <mkrueger@novell.com>
// 
// Copyright (c) 2009 Novell, Inc (http://www.novell.com)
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
using System.Collections.Generic;
using System.Drawing;
using System.Xml;

using MonoDevelop.Core;
using MonoDevelop.Core.Serialization;

namespace MonoDevelop.Ide.Gui
{
	class DocumentUserPrefsFilenameComparer : IEqualityComparer<DocumentUserPrefs>
	{
		public bool Equals (DocumentUserPrefs x, DocumentUserPrefs y)
		{
			if (x == null)
				return y == null;
			if (y == null)
				return false;
			return x.FileName == y.FileName;
		}

		public int GetHashCode (DocumentUserPrefs obj)
		{
			return obj == null || obj.FileName == null ? 0 : obj.FileName.GetHashCode ();
		}
	}

	[DataItem ("File")]
	class DocumentUserPrefs
	{
		[ItemProperty]
		public string FileName;

		[ItemProperty (DefaultValue = 0)]
		public int Line;

		[ItemProperty (DefaultValue = 0)]
		public int Column;

		[ItemProperty (DefaultValue = 0)]
		public int NotebookId;

		[ItemProperty (DefaultValue = false)]
		public bool IsPinned;
	}

	[DataItem ("Pad")]
	class PadUserPrefs
	{
		[ItemProperty]
		public string Id;

		[ItemProperty]
		public XmlElement State;
	}

	[DataItem ("FloatingWindow")]
	class FloatingWindowUserPrefs
	{
		[ItemProperty (DefaultValue = 0)]
		public int WindowId;

		[ItemProperty]
		public int X;

		[ItemProperty]
		public int Y;

		[ItemProperty]
		public int Width;

		[ItemProperty]
		public int Height;

		[ItemProperty]
		public List<DocumentUserPrefs> Files = new List<DocumentUserPrefs> ();
	}

	[DataItem ("Notebook")]
	class NotebookUserPrefs
	{
		[ItemProperty (DefaultValue = 0)]
		public int NotebookId;

		[ItemProperty]
		public string ActiveDocument;
	}

	[DataItem ("Workbench")]
	class WorkbenchUserPrefs
	{
		[ItemProperty]
		public string ActiveConfiguration;

		[ItemProperty]
		public string ActiveDocument;

		[ItemProperty]
		public List<DocumentUserPrefs> Files = new List<DocumentUserPrefs> ();

		[ItemProperty]
		public List<FloatingWindowUserPrefs> FloatingWindows = new List<FloatingWindowUserPrefs> ();

		[ItemProperty]
		public List<PadUserPrefs> Pads = new List<PadUserPrefs> ();
	}
}
