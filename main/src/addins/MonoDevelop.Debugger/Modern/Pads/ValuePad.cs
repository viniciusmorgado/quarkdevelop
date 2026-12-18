//
// ValuePad.cs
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
using Avalonia.Threading;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Hosting;

namespace MonoDevelop.Debugger.Modern
{
	abstract class ValuePad : PadContent
	{
		readonly string title;
		StackFrame lastFrame;
		bool initialResume;

		protected ValuePad (string title, bool allowWatchExpressions)
		{
			this.title = title;
			Controller = new ObjectValueTreeViewController (allowWatchExpressions) { AllowEditing = true };
			List = new ObjectValueList (Controller) { AllowEditing = true };
			initialResume = !DebuggingService.IsDebugging;
			DebuggingService.CurrentFrameChanged += OnFrameChanged;
			DebuggingService.ResumedEvent += OnResumed;
			DebuggingService.StoppedEvent += OnStopped;
			DebuggingService.EvaluationOptionsChanged += OnEvaluationOptionsChanged;
			DebuggingService.VariableChanged += OnVariableChanged;
		}

		protected ObjectValueTreeViewController Controller { get; }

		public ObjectValueList List { get; }

		public override MonoDevelop.Components.Control Control => List.ToControl ();

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			window.Title = title;
			if (DebuggingService.IsPaused)
				UpdateFrame ();
		}

		public void UpdateFrame ()
		{
			var frame = DebuggingService.CurrentFrame;
			if (frame != lastFrame)
				Controller.SetStackFrame (frame);
			lastFrame = frame;
			OnFrameUpdated (frame);
		}

		protected abstract void OnFrameUpdated (StackFrame frame);

		protected virtual void OnValuesChanged ()
		{
		}

		void OnFrameChanged (object sender, EventArgs e) => Dispatcher.UIThread.Post (UpdateFrame);

		void OnVariableChanged (object sender, EventArgs e) => Dispatcher.UIThread.Post (OnValuesChanged);

		void OnResumed (object sender, EventArgs e) => Dispatcher.UIThread.Post (() => {
			if (!initialResume)
				Controller.ChangeCheckpoint ();
			Controller.ClearValues ();
			initialResume = false;
		});

		void OnStopped (object sender, EventArgs e) => Dispatcher.UIThread.Post (() => {
			if (DebuggingService.IsDebugging)
				return;
			Controller.ResetChangeTracking ();
			Controller.ClearAll ();
			lastFrame = null;
			initialResume = true;
			OnSessionEnded ();
		});

		protected virtual void OnSessionEnded ()
		{
		}

		void OnEvaluationOptionsChanged (object sender, EventArgs e) => Dispatcher.UIThread.Post (() => {
			if (DebuggingService.IsRunning)
				return;
			lastFrame = null;
			UpdateFrame ();
		});

		public override void Dispose ()
		{
			DebuggingService.CurrentFrameChanged -= OnFrameChanged;
			DebuggingService.ResumedEvent -= OnResumed;
			DebuggingService.StoppedEvent -= OnStopped;
			DebuggingService.EvaluationOptionsChanged -= OnEvaluationOptionsChanged;
			DebuggingService.VariableChanged -= OnVariableChanged;
			base.Dispose ();
		}
	}

	sealed class LocalsPad : ValuePad
	{
		public LocalsPad () : base (GettextCatalog.GetString ("Locals"), false)
		{
		}

		protected override void OnFrameUpdated (StackFrame frame) => Reload (frame);

		protected override void OnValuesChanged () => Reload (DebuggingService.CurrentFrame);

		void Reload (StackFrame frame)
		{
			if (frame == null)
				return;
			ObjectValue[] locals;
			try {
				locals = frame.GetAllLocals ();
			} catch (Exception e) {
				LoggingService.LogError ("Could not read the local variables", e);
				locals = Array.Empty<ObjectValue> ();
			}
			Controller.ClearValues ();
			Controller.AddValues (locals);
		}
	}
}
