//
// ModernTextEditorView.MessageBubbles.cs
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
using System.Linq;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Tasks;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView
	{
		readonly List<ModernMessageBubbleMarker> messageBubbles = new List<ModernMessageBubbleMarker> ();
		TaskService taskService;

		internal IReadOnlyList<ModernMessageBubbleMarker> MessageBubbles => messageBubbles;

		void InitializeMessageBubbles ()
		{
			taskService = Runtime.PeekService<TaskService> ();
			if (taskService != null) {
				taskService.Errors.TasksAdded += OnErrorTasksChanged;
				taskService.Errors.TasksRemoved += OnErrorTasksChanged;
				taskService.Errors.TasksChanged += OnErrorTasksChanged;
			}
			if (IdeApp.Preferences != null)
				IdeApp.Preferences.ShowMessageBubbles.Changed += OnMessageBubblePreferenceChanged;
			ContentNameChanged += OnMessageBubblePreferenceChanged;
		}

		void DisposeMessageBubbles ()
		{
			if (taskService != null) {
				taskService.Errors.TasksAdded -= OnErrorTasksChanged;
				taskService.Errors.TasksRemoved -= OnErrorTasksChanged;
				taskService.Errors.TasksChanged -= OnErrorTasksChanged;
				taskService = null;
			}
			if (IdeApp.Preferences != null)
				IdeApp.Preferences.ShowMessageBubbles.Changed -= OnMessageBubblePreferenceChanged;
			ContentNameChanged -= OnMessageBubblePreferenceChanged;
			RemoveMessageBubbles ();
		}

		void OnErrorTasksChanged (object sender, TaskEventArgs e) => Runtime.RunInMainThread (UpdateMessageBubbles).Ignore ();

		void OnMessageBubblePreferenceChanged (object sender, EventArgs e) => Runtime.RunInMainThread (UpdateMessageBubbles).Ignore ();

		internal void UpdateMessageBubbles ()
		{
			if (disposed)
				return;
			if (taskService == null || string.IsNullOrEmpty (ContentName)) {
				RemoveMessageBubbles ();
				return;
			}
			var mode = IdeApp.Preferences?.ShowMessageBubbles.Value ?? ShowMessageBubbles.ForErrorsAndWarnings;
			SetMessageBubbles (taskService.Errors.GetFileTasks (ContentName), mode);
		}

		internal void SetMessageBubbles (IEnumerable<TaskListEntry> fileTasks, ShowMessageBubbles mode)
		{
			RemoveMessageBubbles ();
			if (mode == ShowMessageBubbles.Never)
				return;
			var tasks = fileTasks
				.Where (task => task.Severity == TaskSeverity.Error || (task.Severity == TaskSeverity.Warning && mode != ShowMessageBubbles.ForErrors))
				.OrderBy (task => task.Severity == TaskSeverity.Error ? 0 : 1);
			var byLine = new Dictionary<int, ModernMessageBubbleMarker> ();
			foreach (var task in tasks) {
				if (task.Line < 1 || task.Line > document.LineCount)
					continue;
				if (!byLine.TryGetValue (task.Line, out var bubble)) {
					bubble = new ModernMessageBubbleMarker ();
					byLine.Add (task.Line, bubble);
					bubble.Attach (this, document.GetLine (task.Line));
					lineMarkers.Add (bubble);
					messageBubbles.Add (bubble);
				}
				bubble.AddTask (task);
			}
			MarkersChanged ();
		}

		void RemoveMessageBubbles ()
		{
			if (messageBubbles.Count == 0)
				return;
			foreach (var bubble in messageBubbles) {
				lineMarkers.Remove (bubble);
				bubble.Detach ();
			}
			messageBubbles.Clear ();
			MarkersChanged ();
		}
	}
}
