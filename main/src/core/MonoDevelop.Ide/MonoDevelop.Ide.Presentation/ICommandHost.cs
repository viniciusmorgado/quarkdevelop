//
// ICommandHost.cs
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
using System.Reflection;
using MonoDevelop.Components;
using MonoDevelop.Components.Commands;

namespace MonoDevelop.Ide.Presentation
{
	public interface ICommandHost
	{
		ICommandWindowTracker CreateWindowTracker (CommandManager manager);

		void StartAutomation (CommandManager manager, bool publishServer);

		void NotifyAutomationEvent (string eventName);

		Assembly ToolkitAssembly { get; }

		bool TryGetParentWidget (object target, out object parent);

		bool ScanToplevels (Window lastFocused, ref Window activeWindow, out Window focusedWindow, out bool lastFocusedVisible);

		Control GetFocusedChild (Control widget);

		void GetPointerPosition (out int x, out int y);

		bool ShowContextMenu (CommandManager manager, Control parent, int x, int y, CommandEntrySet entrySet, object initialCommandTarget);

		bool ShowContextMenu (CommandManager manager, Xwt.Widget parent, int x, int y, CommandEntrySet entrySet, object initialCommandTarget);

		bool IsWidgetType (Type type);
	}

	public interface ICommandWindowTracker
	{
		Window RootWindow { get; }

		void InitializeRootWindow (Window root);

		void SetRootWindow (Window root);

		void TrackWindow (Window window);

		void TrackUserInteraction (Window window);

		void UntrackUserInteraction (Window window);
	}
}
