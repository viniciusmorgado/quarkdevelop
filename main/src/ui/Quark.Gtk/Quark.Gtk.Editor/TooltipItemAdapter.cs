//
// TooltipItemAdapter.cs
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
using System.Threading;
using System.Threading.Tasks;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Editor;
using Quark.Gtk.CodeCompletion;
using Window = MonoDevelop.Components.Window;

namespace Quark.Gtk.Editor
{
	[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense IAsyncQuickInfo* APIs")]
	public sealed class TooltipItemAdapter : TooltipProvider
	{
		public TooltipItemAdapter (TooltipItemProvider provider)
		{
			ArgumentNullException.ThrowIfNull (provider);
			Provider = provider;
		}

		public TooltipItemProvider Provider { get; }

		public static TooltipProvider For (ITooltipProvider provider) => provider as TooltipProvider ?? new TooltipItemAdapter ((TooltipItemProvider)provider);

		public static ITooltipProvider Unwrap (TooltipProvider provider) => provider is TooltipItemAdapter adapter ? adapter.Provider : provider;

		public override Task<TooltipItem> GetItem (TextEditor editor, DocumentContext ctx, int offset, CancellationToken token = default) => Provider.GetItem (editor, ctx, offset, token);

		public override Window CreateTooltipWindow (TextEditor editor, DocumentContext ctx, TooltipItem item, int offset, Xwt.ModifierKeys modifierState)
		{
			if (ctx == null || item?.Item is not TooltipInformation information)
				return null;
			var window = new TooltipInformationWindow { ShowArrow = true };
			window.AddOverload (information);
			window.RepositionWindow ();
			return window;
		}

		public override void GetRequiredPosition (TextEditor editor, Window tipWindow, out int requiredWidth, out double xalign)
		{
			var window = (TooltipInformationWindow)tipWindow;
			requiredWidth = (int)window.Width;
			xalign = 0.5;
		}

		public override void Dispose ()
		{
			if (IsDisposed)
				return;
			Provider.Dispose ();
			base.Dispose ();
		}
	}
}
