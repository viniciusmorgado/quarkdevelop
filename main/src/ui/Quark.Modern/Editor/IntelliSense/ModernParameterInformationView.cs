//
// ModernParameterInformationView.cs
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
using System.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Editor.Extension;

namespace Quark.Modern.Editor
{
	sealed class ModernParameterInformationView : IParameterInformationView
	{
		readonly TooltipInformationView content = new TooltipInformationView ();
		readonly EditorPopup popup;
		ParameterHintingResult lastProvider;
		int lastOverload = -1;
		int lastParameter = -2;
		int request;

		public ModernParameterInformationView ()
		{
			popup = new EditorPopup (content);
			content.SizeChanged += (sender, e) => BoundsChanged?.Invoke (this, EventArgs.Empty);
			popup.Closed += (sender, e) => Hidden?.Invoke (this, EventArgs.Empty);
		}

		public event EventHandler BoundsChanged;

		public event EventHandler Hidden;

		internal TooltipInformationView Content => content;

		internal TooltipInformation Information { get; private set; }

		public CompletionTextEditorExtension Ext { get; set; }

		public ICompletionWidget Widget { get; set; }

		public bool Visible => popup.IsOpen;

		public Xwt.Size Size => new Xwt.Size (Width, Height);

		public double Width => content.Bounds.Width;

		public double Height => content.Bounds.Height;

		public Xwt.Screen Screen => Xwt.Desktop.PrimaryScreen;

		public void ShowParameterInfo (ParameterHintingResult provider, int overload, int currentParameter, int maxSize)
			=> ShowParameterInfoAsync (provider, overload, currentParameter).Ignore ();

		async System.Threading.Tasks.Task ShowParameterInfoAsync (ParameterHintingResult provider, int overload, int currentParameter)
		{
			ArgumentNullException.ThrowIfNull (provider);
			if (overload < 0 || overload >= provider.Count)
				return;
			var parameterCount = Math.Max (0, provider[overload].ParameterCount);
			var parameter = Math.Min (currentParameter, parameterCount - 1);
			if (parameterCount > 0 && parameter < 0)
				parameter = 0;
			if (provider == lastProvider && overload == lastOverload && parameter == lastParameter && Information != null) {
				Show ();
				return;
			}
			lastProvider = provider;
			lastOverload = overload;
			lastParameter = parameter;
			var current = ++request;
			var ext = Ext;
			if (ext == null)
				return;
			TooltipInformation information;
			try {
				information = await provider[overload].CreateTooltipInformation (ext.Editor, ext.DocumentContext, parameter, false, CancellationToken.None);
			} catch (OperationCanceledException) {
				return;
			} catch (Exception ex) {
				LoggingService.LogError ("Could not create the parameter information", ex);
				return;
			}
			if (current != request)
				return;
			Information = information;
			content.Show (information, overload, provider.Count);
			Show ();
		}

		void Show ()
		{
			var editor = Widget as ModernTextEditorView ?? Ext?.Editor?.GetContent<ModernTextEditorView> ();
			if (editor == null)
				return;
			popup.Attach (editor);
			UpdateParameterInfoLocation ();
			popup.Show ();
		}

		public void UpdateParameterInfoLocation ()
		{
			var editor = popup.Editor;
			var method = ParameterInformationWindowManager.CurrentMethodGroup;
			if (editor == null || method?.CompletionContext == null)
				return;
			var anchor = editor.CaretRect (method.CompletionContext.TriggerOffset);
			if (anchor == null)
				return;
			if (CompletionWindowManager.IsVisible)
				popup.PlaceAbove (anchor.Value);
			else
				popup.PlaceBelow (anchor.Value);
		}

		public void ChangeOverload ()
		{
			lastParameter = -2;
		}

		public void HideParameterInfo ()
		{
			request++;
			lastProvider = null;
			lastOverload = -1;
			lastParameter = -2;
			Information = null;
			popup.Hide ();
		}

		public void Destroy ()
		{
			HideParameterInfo ();
			popup.Detach ();
		}
	}
}
