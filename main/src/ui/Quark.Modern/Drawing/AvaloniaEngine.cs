//
// AvaloniaEngine.cs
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
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Xwt;
using Xwt.Backends;

namespace Quark.Modern.Drawing
{
	public sealed class AvaloniaEngine : ToolkitEngineBackend
	{
		public override void InitializeBackends ()
		{
			RegisterBackend<ContextBackendHandler, SkiaContextBackendHandler> ();
			RegisterBackend<DrawingPathBackendHandler, SkiaPathBackendHandler> ();
			RegisterBackend<ImageBuilderBackendHandler, SkiaImageBuilderBackendHandler> ();
			RegisterBackend<ImageBackendHandler, SkiaImageBackendHandler> ();
			RegisterBackend<TextLayoutBackendHandler, SkiaTextLayoutBackendHandler> ();
			RegisterBackend<FontBackendHandler, SkiaFontBackendHandler> ();
			RegisterBackend<DesktopBackend, AvaloniaDesktopBackend> ();
			RegisterBackend<KeyboardHandler, AvaloniaKeyboardHandler> ();
		}

		public override void RunApplication ()
		{
		}

		public override void ExitApplication ()
		{
		}

		public override void InvokeAsync (Action action) => Dispatcher.UIThread.Post (action);

		public override object TimerInvoke (Func<bool> action, TimeSpan timeSpan)
		{
			var timer = new DispatcherTimer { Interval = timeSpan };
			timer.Tick += (sender, args) => {
				if (!action ())
					timer.Stop ();
			};
			timer.Start ();
			return timer;
		}

		public override void CancelTimerInvoke (object id) => ((DispatcherTimer)id).Stop ();

		public override object GetNativeWidget (Widget w) => throw new NotSupportedException ("Xwt widgets are not hosted by the Modern presentation.");

		public override void DispatchPendingEvents () => Dispatcher.UIThread.RunJobs ();

		public override IWindowFrameBackend GetBackendForWindow (object nativeWindow) => null;

		public override object GetNativeWindow (IWindowFrameBackend backend) => null;

		public override bool HasNativeParent (Widget w) => false;
	}

	sealed class AvaloniaKeyboardHandler : KeyboardHandler
	{
		public override ModifierKeys CurrentModifiers => ModernInput.Modifiers;
	}

	static class ModernInput
	{
		public static ModifierKeys Modifiers { get; private set; }

		public static Avalonia.PixelPoint PointerScreenPosition { get; private set; }

		public static void Track (KeyModifiers modifiers)
		{
			var result = ModifierKeys.None;
			if (modifiers.HasFlag (KeyModifiers.Control))
				result |= ModifierKeys.Control;
			if (modifiers.HasFlag (KeyModifiers.Shift))
				result |= ModifierKeys.Shift;
			if (modifiers.HasFlag (KeyModifiers.Alt))
				result |= ModifierKeys.Alt;
			if (modifiers.HasFlag (KeyModifiers.Meta))
				result |= ModifierKeys.Command;
			Modifiers = result;
		}

		public static void TrackPointer (Avalonia.PixelPoint position) => PointerScreenPosition = position;
	}

	sealed class AvaloniaDesktopBackend : DesktopBackend
	{
		static readonly Rectangle FallbackBounds = new Rectangle (0, 0, 1920, 1080);

		public static TopLevel ScreenSource { get; set; }

		static IReadOnlyList<Avalonia.Platform.Screen> Screens () => (ScreenSource as Avalonia.Controls.Window)?.Screens.All ?? Array.Empty<Avalonia.Platform.Screen> ();

		public override Point GetMouseLocation () => new Point (ModernInput.PointerScreenPosition.X, ModernInput.PointerScreenPosition.Y);

		public override IEnumerable<object> GetScreens ()
		{
			var screens = Screens ();
			if (screens.Count == 0)
				return new object[] { FallbackBounds };
			return screens;
		}

		public override bool IsPrimaryScreen (object backend) => backend is not Avalonia.Platform.Screen screen || screen.IsPrimary;

		public override Rectangle GetScreenBounds (object backend) => backend is Avalonia.Platform.Screen screen ? ToLogical (screen, screen.Bounds) : FallbackBounds;

		public override Rectangle GetScreenVisibleBounds (object backend) => backend is Avalonia.Platform.Screen screen ? ToLogical (screen, screen.WorkingArea) : FallbackBounds;

		public override string GetScreenDeviceName (object backend) => (backend as Avalonia.Platform.Screen)?.DisplayName ?? "screen";

		public override double GetScaleFactor (object backend) => (backend as Avalonia.Platform.Screen)?.Scaling ?? 1;

		public override void OpenUrl (string url) => Launch (url);

		public override void OpenFile (string filename) => Launch (filename);

		public override void OpenFolder (string folderPath) => Launch (folderPath);

		static void Launch (string target)
		{
			using var process = Process.Start (new ProcessStartInfo ("xdg-open", target) { UseShellExecute = false });
		}

		static Rectangle ToLogical (Avalonia.Platform.Screen screen, Avalonia.PixelRect rect)
		{
			var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
			return new Rectangle (rect.X / scale, rect.Y / scale, rect.Width / scale, rect.Height / scale);
		}
	}
}
