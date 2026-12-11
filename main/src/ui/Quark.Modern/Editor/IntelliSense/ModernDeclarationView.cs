//
// ModernDeclarationView.cs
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

#pragma warning disable CS0612, CS0618

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using MonoDevelop.Core;
using MonoDevelop.Ide.CodeCompletion;

namespace Quark.Modern.Editor
{
	sealed class ModernDeclarationView : IDeclarationView
	{
		readonly List<TooltipInformation> overloads = new List<TooltipInformation> ();
		readonly TooltipInformationView content = new TooltipInformationView ();
		readonly EditorPopup popup;
		int current;

		public ModernDeclarationView ()
		{
			popup = new EditorPopup (content);
		}

		internal TooltipInformationView Content => content;

		public bool Visible => popup.IsOpen;

		public int CurrentOverload {
			get => current;
			set {
				current = overloads.Count == 0 ? 0 : Math.Clamp (value, 0, overloads.Count - 1);
				Refresh ();
			}
		}

		public int Overloads => overloads.Count;

		public bool Multiple => overloads.Count > 1;

		public bool ShowArrow { get; set; }

		public async Task AddOverload (CompletionData data, CancellationToken cancelToken)
		{
			TooltipInformation information;
			try {
				information = await data.CreateTooltipInformation (false, cancelToken);
			} catch (OperationCanceledException) {
				return;
			} catch (Exception ex) {
				LoggingService.LogError ("Could not create the tooltip of a completion item", ex);
				return;
			}
			if (cancelToken.IsCancellationRequested || information == null || information.IsEmpty)
				return;
			overloads.Add (information);
			Refresh ();
		}

		public void Clear ()
		{
			overloads.Clear ();
			current = 0;
			Refresh ();
		}

		public void OverloadLeft ()
		{
			if (overloads.Count == 0)
				return;
			current = (current + overloads.Count - 1) % overloads.Count;
			Refresh ();
		}

		public void OverloadRight ()
		{
			if (overloads.Count == 0)
				return;
			current = (current + 1) % overloads.Count;
			Refresh ();
		}

		public void SetDefaultScheme ()
		{
		}

		public void ApplyCompletionBackground ()
		{
		}

		public void Hide () => popup.Hide ();

		public void Destroy () => popup.Detach ();

		internal void ShowNextTo (ModernTextEditorView editor, Control row)
		{
			popup.Attach (editor);
			popup.PlaceRightOf (row);
			if (overloads.Count > 0)
				popup.Show ();
		}

		void Refresh ()
		{
			if (overloads.Count == 0) {
				content.Show (null);
				popup.Hide ();
				return;
			}
			content.Show (overloads[current], current, overloads.Count);
			if (popup.Editor != null && popup.Popup.PlacementTarget != null)
				popup.Show ();
		}
	}
}
