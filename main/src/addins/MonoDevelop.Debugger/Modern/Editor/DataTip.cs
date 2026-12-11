//
// DataTip.cs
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
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using Quark.Modern.Editor;

namespace MonoDevelop.Debugger.Modern
{
	sealed class DataTip : IDisposable
	{
		const double CloseDistance = 24;

		readonly ICodeEditorHost editor;
		readonly Popup popup = new Popup { IsLightDismissEnabled = true, Placement = PlacementMode.Pointer };
		Point anchor;
		int request;

		public DataTip (ICodeEditorHost editor)
		{
			this.editor = editor;
			popup.PlacementTarget = editor.TextArea.TextView;
			editor.Children.Add (popup);
		}

		public string Expression { get; private set; }

		public ObjectValueList List { get; private set; }

		public bool IsOpen => popup.IsOpen;

		public async Task ShowAsync (string expression, Point at)
		{
			if (IsOpen && expression == Expression)
				return;
			var frame = DebuggingService.CurrentFrame;
			if (frame == null || !DebuggingService.IsPaused)
				return;
			var current = ++request;
			var options = DebuggingService.GetUserOptions ().EvaluationOptions;
			ObjectValue value;
			try {
				value = await Task.Run (() => frame.GetExpressionValue (expression, options));
			} catch (Exception e) {
				LoggingService.LogError ("Could not evaluate " + expression, e);
				return;
			}
			if (current != request || frame != DebuggingService.CurrentFrame || !DebuggingService.IsPaused)
				return;
			if (value == null || value.IsError || value.IsNotSupported || value.IsUnknown)
				return;
			Show (expression, value, frame, at);
		}

		internal void Show (string expression, ObjectValue value, StackFrame frame, Point at)
		{
			var controller = new ObjectValueTreeViewController { AllowEditing = true };
			if (frame != null)
				controller.SetStackFrame (frame);
			List = new ObjectValueList (controller) { AllowEditing = true, Width = 560, MaxHeight = 320 };
			controller.AddValues (new[] { value });
			popup.Child = new Border { Classes = { "popup" }, Padding = new Thickness (2), Child = List };
			Expression = expression;
			anchor = at;
			popup.IsOpen = true;
		}

		public void OnPointerMoved (Point at)
		{
			if (!IsOpen || popup.Child?.IsPointerOver == true)
				return;
			if (Math.Abs (at.X - anchor.X) > CloseDistance || Math.Abs (at.Y - anchor.Y) > CloseDistance)
				Close ();
		}

		public void Close ()
		{
			request++;
			popup.IsOpen = false;
			popup.Child = null;
			List = null;
			Expression = null;
		}

		public void Dispose ()
		{
			Close ();
			editor.Children.Remove (popup);
		}
	}
}
