//
// ImmediatePad.cs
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
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Hosting;

namespace MonoDevelop.Debugger.Modern
{
	sealed class ImmediatePad : PadContent
	{
		const int MaxChildren = 100;

		readonly DockPanel root = new DockPanel ();
		readonly TextBox output = new TextBox ();
		readonly TextBox input = new TextBox ();
		readonly List<string> history = new List<string> ();
		int historyIndex;

		public ImmediatePad ()
		{
			input.Bind (TextBox.FontFamilyProperty, input.GetResourceObservable ("Font.Code"));
			input.PlaceholderText = GettextCatalog.GetString ("Type an expression and press Enter");
			input.Margin = new Thickness (6);
			input.KeyDown += OnInputKeyDown;
			DockPanel.SetDock (input, Dock.Bottom);
			output.Bind (TextBox.FontFamilyProperty, output.GetResourceObservable ("Font.Code"));
			output.IsReadOnly = true;
			output.AcceptsReturn = true;
			output.TextWrapping = TextWrapping.Wrap;
			output.BorderThickness = new Thickness (0);
			output.Background = Brushes.Transparent;
			root.Children.Add (input);
			root.Children.Add (output);
		}

		public override MonoDevelop.Components.Control Control => root.ToControl ();

		public string Output => output.Text ?? "";

		protected override void Initialize (IPadWindow window)
		{
			base.Initialize (window);
			window.Title = GettextCatalog.GetString ("Immediate");
		}

		public void Focus (string expression)
		{
			input.Text = expression ?? "";
			input.Focus ();
			input.CaretIndex = input.Text.Length;
		}

		void OnInputKeyDown (object sender, KeyEventArgs e)
		{
			switch (e.Key) {
			case Key.Enter:
				var expression = input.Text?.Trim ();
				input.Text = "";
				if (!string.IsNullOrEmpty (expression))
					EvaluateAsync (expression).Ignore ();
				break;
			case Key.Up when history.Count > 0:
				historyIndex = Math.Max (0, historyIndex - 1);
				input.Text = history[historyIndex];
				break;
			case Key.Down when history.Count > 0:
				historyIndex = Math.Min (history.Count, historyIndex + 1);
				input.Text = historyIndex < history.Count ? history[historyIndex] : "";
				break;
			default:
				return;
			}
			e.Handled = true;
		}

		public async Task EvaluateAsync (string expression)
		{
			history.Remove (expression);
			history.Add (expression);
			historyIndex = history.Count;
			Write ("> " + expression);
			var result = await Task.Run (() => Evaluate (expression));
			await Dispatcher.UIThread.InvokeAsync (() => Write (result));
			DebuggingService.NotifyVariableChanged ();
		}

		void Write (string text)
		{
			var current = output.Text ?? "";
			output.Text = current.Length == 0 ? text : current + Environment.NewLine + text;
			output.CaretIndex = output.Text.Length;
		}

		static string Evaluate (string expression)
		{
			if (!DebuggingService.IsDebugging)
				return GettextCatalog.GetString ("Debug session not started.");
			var frame = DebuggingService.CurrentFrame;
			if (DebuggingService.IsRunning || frame == null)
				return GettextCatalog.GetString ("The expression can't be evaluated while the application is running.");
			var options = Options (false);
			try {
				var validation = frame.ValidateExpression (expression, options);
				if (!validation)
					return validation.Message;
				var value = frame.GetExpressionValue (expression, options);
				return Format (value, Options (true));
			} catch (Exception e) {
				LoggingService.LogError ("Immediate evaluation failed", e);
				return e.Message;
			}
		}

		internal static EvaluationOptions Options (bool members)
		{
			var options = DebuggingService.GetUserOptions ().EvaluationOptions;
			if (!members) {
				options.AllowMethodEvaluation = true;
				options.AllowToStringCalls = true;
				options.AllowTargetInvoke = true;
			}
			options.EvaluationTimeout = 20000;
			options.EllipsizeStrings = false;
			options.MemberEvaluationTimeout = 20000;
			options.GroupPrivateMembers = false;
			return options;
		}

		internal static string Format (ObjectValue value, EvaluationOptions options)
		{
			WaitFor (value);
			if (IsFailure (value))
				return ErrorText (value);
			var text = new StringBuilder (value.Value);
			ObjectValue[] children;
			try {
				children = value.HasChildren ? value.GetAllChildren (options) : Array.Empty<ObjectValue> ();
			} catch (Exception) {
				children = Array.Empty<ObjectValue> ();
			}
			var hasMore = false;
			if (children.Length > 0 && children[0].Name == "[0..99]") {
				children = children[0].GetAllChildren (options);
				hasMore = true;
			}
			foreach (var child in children) {
				WaitFor (child);
				if (child.IsNotSupported)
					continue;
				text.AppendLine ();
				text.Append ('\t');
				text.Append (child.IsError || child.IsUnknown ? ErrorText (child) : child.Name + ": " + child.Value);
			}
			if (hasMore) {
				text.AppendLine ();
				text.Append ('\t');
				text.Append (GettextCatalog.GetString ("< More... (The first {0} items were displayed.) >", MaxChildren));
			}
			return text.ToString ();
		}

		static void WaitFor (ObjectValue value)
		{
			if (value.IsEvaluating)
				value.WaitHandle.WaitOne (20000);
		}

		static bool IsFailure (ObjectValue value) =>
			string.IsNullOrEmpty (value.Value) || value.IsError || value.IsUnknown || value.IsNotSupported;

		static string ErrorText (ObjectValue value)
		{
			if (value.IsNotSupported)
				return string.IsNullOrEmpty (value.Value) ? GettextCatalog.GetString ("Expression not supported.") : value.Value;
			return string.IsNullOrEmpty (value.Value) ? GettextCatalog.GetString ("Evaluation failed.") : value.Value;
		}
	}
}
