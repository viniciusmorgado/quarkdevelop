//
// OpenDocumentMetadata.cs
//
// Author:
//   Lluis Sanchez Gual
//
// Copyright (C) 2005 Novell, Inc (http://www.novell.com)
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

using MonoDevelop.Core.Instrumentation;

namespace MonoDevelop.Ide.Gui
{
	class OpenDocumentMetadata : CounterMetadata
	{
		public OpenDocumentMetadata ()
		{
		}

		// CounterMetadata already has a Result property which isn't a string
		// but we can overwrite the property directly in the dictionary
		public string ResultString {
			get => (string)Properties["Result"];
			set => Properties["Result"] = value;
		}

		public string EditorType {
			get => GetProperty<string> ();
			set => SetProperty (value);
		}

		public string OwnerProjectGuid {
			get => GetProperty<string> ();
			set => SetProperty (value);
		}

		public string Extension {
			get => GetProperty<string> ();
			set => SetProperty (value);
		}
	}
}
