//
// DeclarationViewGtk.cs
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

namespace Quark.Gtk.CodeCompletion
{
	using MonoDevelop.Ide.CodeCompletion;
	using MonoDevelop.Ide;

	[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
	sealed class DeclarationViewGtk : IDeclarationView
	{
		public DeclarationViewGtk (TooltipInformationWindow window)
		{
			Window = window;
		}

		public TooltipInformationWindow Window { get; }

		public bool Visible => Window.Visible;

		public int CurrentOverload {
			get => Window.CurrentOverload;
			set => Window.CurrentOverload = value;
		}

		public int Overloads => Window.Overloads;

		public bool Multiple => Window.Multiple;

		public bool ShowArrow {
			get => Window.ShowArrow;
			set => Window.ShowArrow = value;
		}

		public Task AddOverload (CompletionData data, CancellationToken cancelToken) => Window.AddOverload (data, cancelToken);

		public void Clear () => Window.Clear ();

		public void OverloadLeft () => Window.OverloadLeft ();

		public void OverloadRight () => Window.OverloadRight ();

		public void SetDefaultScheme () => Window.SetDefaultScheme ();

		public void ApplyCompletionBackground () => Window.Theme.SetBackgroundColor (MonoDevelop.Ide.Gui.Styles.CodeCompletion.BackgroundColor);

		public void Hide () => Window.Hide ();

		public void Destroy () => Window.Destroy ();
	}
}
