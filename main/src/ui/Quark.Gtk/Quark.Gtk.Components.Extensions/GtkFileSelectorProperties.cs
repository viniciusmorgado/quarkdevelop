// 
// GtkFileSelectorProperties.cs
//  
// Author:
//       Lluis Sanchez Gual <lluis@novell.com>
// 
// Copyright (c) 2010 Novell, Inc (http://www.novell.com)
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
using System.Linq;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Components.Extensions;
using MonoDevelop.Core;

namespace Quark.Gtk.Components.Extensions
{
	using Gtk = global::Gtk;

	static class GtkFileSelectorProperties
	{
		sealed class DefaultFilterCapture
		{
			readonly SelectFileDialogData data;

			public DefaultFilterCapture (SelectFileDialogData data)
			{
				this.data = data;
			}

			[GLib.ConnectBefore]
			public void CaptureDefaultFilter (object sender, EventArgs e)
			{
				FileSelector fsel = (FileSelector)sender;
				if (fsel.Filter == null)
					return;
				var name = fsel.Filter.Name;
				foreach (var filter in data.Filters) {
					if (filter.Name == name) {
						data.DefaultFilter = filter;
						return;
					}
				}
			}
		}

		static void SetGtkFileFilters (FileSelector fdiag, SelectFileDialogData data)
		{
			var list = new List<Gtk.FileFilter> ();
			Gtk.FileFilter defaultGtkFilter = null;

			foreach (var filter in data.Filters) {
				var gf = new Gtk.FileFilter ();
				if (!string.IsNullOrEmpty (filter.Name))
					gf.Name = filter.Name;
				if (filter.Patterns != null)
					foreach (var pattern in filter.Patterns)
						gf.AddPattern (pattern);
				if (filter.MimeTypes != null)
					foreach (var mimetype in filter.MimeTypes)
						gf.AddMimeType (mimetype);
				list.Add (gf);
				if (filter == data.DefaultFilter)
					defaultGtkFilter = gf;
			}

			foreach (var filter in list)
				fdiag.AddFilter (filter);

			if (defaultGtkFilter != null)
				fdiag.Filter = defaultGtkFilter;

			fdiag.Destroyed += new DefaultFilterCapture (data).CaptureDefaultFilter;
		}

		public static void SetDefaultProperties (FileSelector fdiag, SelectFileDialogData data)
		{
			fdiag.Title = data.Title;
			fdiag.Action = data.Action.ToGtkAction ();
			fdiag.LocalOnly = true;
			fdiag.SelectMultiple = data.SelectMultiple;
			fdiag.TransientFor = data.TransientFor.ToGtkWindow ();

			if (!data.CurrentFolder.IsNullOrEmpty)
				fdiag.SetCurrentFolder (data.CurrentFolder);
			if (!string.IsNullOrEmpty (data.InitialFileName))
				fdiag.CurrentName = data.InitialFileName;

			if (!data.CurrentFolder.IsNullOrEmpty && !string.IsNullOrEmpty (data.InitialFileName)) {
				var checkName = data.CurrentFolder.Combine (data.InitialFileName);
				if (System.IO.File.Exists (checkName))
					fdiag.SetFilename (checkName);
			}

			SetGtkFileFilters (fdiag, data);
		}

		public static void GetDefaultProperties (FileSelector fdiag, SelectFileDialogData data)
		{
			data.SelectedFiles = fdiag.Filenames.ToFilePathArray ();
			var currentFilter = fdiag.Filter;
			if (currentFilter != null) {
				var name = fdiag.Filter.Name;
				var def = data.Filters.FirstOrDefault (f => f.Name == name);
				if (def != null)
					data.DefaultFilter = def;
			}
		}
	}
}
