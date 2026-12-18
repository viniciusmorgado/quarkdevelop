//
// ModernControls.cs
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
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Quark.Modern.Hosting
{
	static class ModernControls
	{
		public static MonoDevelop.Components.Control ToControl (this Control control)
		{
			if (control == null)
				return null;
			if (control is Window window)
				return ToWindow (window);
			return MonoDevelop.Components.Control.GetImplicit<MonoDevelop.Components.Control, object> (control)
				?? MonoDevelop.Components.Control.CreateForNativeWidget (control);
		}

		public static MonoDevelop.Components.Window ToWindow (this Window window)
		{
			if (window == null)
				return null;
			return MonoDevelop.Components.Control.GetImplicit<MonoDevelop.Components.Window, object> (window)
				?? MonoDevelop.Components.Window.CreateForNativeWindow (window);
		}

		public static Control ToAvalonia (this MonoDevelop.Components.Control control)
		{
			if (control == null)
				return null;
			if (control.nativeWidget is Control native)
				return native;
			return control.GetNativeWidget<Control> ();
		}

		public static Window ToAvaloniaWindow (this MonoDevelop.Components.Window window) => window?.nativeWidget as Window;

		public static Control FocusedElement (TopLevel topLevel) => topLevel?.FocusManager?.GetFocusedElement () as Control;

		public static bool IsWithin (this Control control, Control ancestor)
		{
			for (var current = control as Avalonia.Visual; current != null; current = current.GetVisualParent ()) {
				if (current == ancestor)
					return true;
			}
			return false;
		}
	}
}
