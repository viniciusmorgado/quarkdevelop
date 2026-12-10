//
// ModernHosts.cs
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
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using MonoDevelop.Components;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Desktop;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Presentation;
using Quark.Modern.Drawing;
using Quark.Modern.Input;
using Quark.Modern.Pads;
using Quark.Modern.Shell;
using Quark.Modern.Styling;

namespace Quark.Modern.Hosting
{
	sealed class ModernNativeWidgetHost : INativeWidgetHost
	{
		public static readonly ModernNativeWidgetHost Instance = new ModernNativeWidgetHost ();

		public object CreateCommandRouter (object widget, MonoDevelop.Components.Control owner, EventHandler destroyed) => null;

		public MonoDevelop.Components.Control ToControl (object widget) => (widget as Avalonia.Controls.Control).ToControl ();

		public void AddDestroyedHandler (object widget, EventHandler handler)
		{
			if (widget is Avalonia.Controls.Window window)
				window.Closed += handler;
		}

		public void RemoveDestroyedHandler (object widget, EventHandler handler)
		{
			if (widget is Avalonia.Controls.Window window)
				window.Closed -= handler;
		}

		public bool Destroy (object widget)
		{
			switch (widget) {
			case Avalonia.Controls.Window window:
				window.Close ();
				return true;
			case Avalonia.Controls.Control control:
				ModernLayout.Detach (control);
				return true;
			}
			return false;
		}

		public void GrabFocus (object widget) => (widget as InputElement)?.Focus ();

		public bool HasFocus (object widget) => widget is InputElement element && (element.IsFocused || element.IsKeyboardFocusWithin);

		public Xwt.Widget ToXwtWidget (MonoDevelop.Components.Control control) => null;

		public bool? IsWindowRealized (object window) => window is Avalonia.Controls.Window ? true : null;

		public bool? IsWindowVisible (object window) => window is Avalonia.Controls.Window w ? w.IsVisible : null;

		public bool? WindowHasToplevelFocus (object window) => window is Avalonia.Controls.Window w ? w.IsActive : null;

		public bool TryGetWindowTitle (object window, out string title)
		{
			title = (window as Avalonia.Controls.Window)?.Title;
			return window is Avalonia.Controls.Window;
		}

		public bool SetWindowTitle (object window, string title)
		{
			if (window is not Avalonia.Controls.Window w)
				return false;
			w.Title = title;
			return true;
		}

		public bool PresentWindow (object window)
		{
			if (window is not Avalonia.Controls.Window w)
				return false;
			w.Show ();
			w.Activate ();
			return true;
		}

		public Xwt.WindowFrame ToXwtWindowFrame (MonoDevelop.Components.Window window) => null;
	}

	sealed class ModernKeyboardHost : IKeyboardHost
	{
		public static readonly ModernKeyboardHost Instance = new ModernKeyboardHost ();

		public uint KeyToUnicode (uint key) => KeyValueNames.ToUnicode (key);

		public string GetKeyName (uint key) => KeyValueNames.GetName (key);

		public uint KeyFromName (string name) => KeyValueNames.FromName (name);

		public bool TryParseKeyName (string name, out uint key) => KeyValueNames.TryParse (name, out key);

		public MonoDevelop.Components.KeyModifiers GetCurrentKeyModifiers ()
		{
			var result = MonoDevelop.Components.KeyModifiers.None;
			var modifiers = ModernInput.Modifiers;
			if (modifiers.HasFlag (Xwt.ModifierKeys.Shift))
				result |= MonoDevelop.Components.KeyModifiers.ShiftMask;
			if (modifiers.HasFlag (Xwt.ModifierKeys.Control))
				result |= MonoDevelop.Components.KeyModifiers.ControlMask;
			if (modifiers.HasFlag (Xwt.ModifierKeys.Alt))
				result |= MonoDevelop.Components.KeyModifiers.Mod1Mask;
			return result;
		}
	}

	sealed class ModernCommandHost : ICommandHost
	{
		public static readonly ModernCommandHost Instance = new ModernCommandHost ();

		public ICommandWindowTracker CreateWindowTracker (CommandManager manager) => new ModernWindowTracker (manager);

		public void StartAutomation (CommandManager manager, bool publishServer)
		{
		}

		public void NotifyAutomationEvent (string eventName)
		{
		}

		public Assembly ToolkitAssembly => typeof (Avalonia.Controls.Control).Assembly;

		public bool TryGetParentWidget (object target, out object parent)
		{
			if (target is StyledElement element) {
				parent = element.Parent;
				return true;
			}
			parent = null;
			return false;
		}

		public bool ScanToplevels (MonoDevelop.Components.Window lastFocused, ref MonoDevelop.Components.Window activeWindow, out MonoDevelop.Components.Window focusedWindow, out bool lastFocusedVisible)
		{
			lastFocusedVisible = false;
			focusedWindow = null;
			var hasFocus = false;
			foreach (var window in ModernWindows.All) {
				if (!window.IsVisible)
					continue;
				if (window.IsActive) {
					hasFocus = true;
					focusedWindow = window.ToWindow ();
					if (activeWindow == null && !ModernWindows.IsDialog (window))
						activeWindow = focusedWindow;
				}
				lastFocusedVisible |= lastFocused?.nativeWidget == window;
			}
			if (activeWindow == null && ModernWindows.Main != null && ModernWindows.Main.IsVisible)
				activeWindow = ModernWindows.Main.ToWindow ();
			return hasFocus;
		}

		public MonoDevelop.Components.Control GetFocusedChild (MonoDevelop.Components.Control widget)
		{
			if (widget?.nativeWidget is not TopLevel topLevel)
				return widget;
			var focused = ModernControls.FocusedElement (topLevel);
			return focused != null ? focused.ToControl () : widget;
		}

		public void GetPointerPosition (out int x, out int y)
		{
			x = ModernInput.PointerScreenPosition.X;
			y = ModernInput.PointerScreenPosition.Y;
		}

		public bool ShowContextMenu (CommandManager manager, MonoDevelop.Components.Control parent, int x, int y, CommandEntrySet entrySet, object initialCommandTarget)
		{
			var anchor = parent?.ToAvalonia () ?? ModernWindows.Main;
			CommandMenus.ShowContextMenu (manager, anchor, new Point (x, y), entrySet, initialCommandTarget ?? parent);
			return true;
		}

		public bool ShowContextMenu (CommandManager manager, Xwt.Widget parent, int x, int y, CommandEntrySet entrySet, object initialCommandTarget)
		{
			CommandMenus.ShowContextMenu (manager, ModernWindows.Main, new Point (x, y), entrySet, initialCommandTarget);
			return true;
		}

		public bool IsWidgetType (Type type) => typeof (Avalonia.Controls.Control).IsAssignableFrom (type);
	}

	sealed class ModernWindowTracker : ICommandWindowTracker
	{
		readonly CommandManager manager;

		public ModernWindowTracker (CommandManager manager)
		{
			this.manager = manager;
		}

		public MonoDevelop.Components.Window RootWindow { get; private set; }

		public void InitializeRootWindow (MonoDevelop.Components.Window root) => RootWindow = root;

		public void SetRootWindow (MonoDevelop.Components.Window root) => RootWindow = root;

		public void TrackWindow (MonoDevelop.Components.Window window)
		{
			if (window.ToAvaloniaWindow () is Avalonia.Controls.Window w)
				ModernWindows.Track (w, manager);
		}

		public void TrackUserInteraction (MonoDevelop.Components.Window window)
		{
		}

		public void UntrackUserInteraction (MonoDevelop.Components.Window window)
		{
		}
	}

	sealed class ModernDesktopHost : IDesktopHost
	{
		public static readonly ModernDesktopHost Instance = new ModernDesktopHost ();

		public Xwt.Rectangle GetUsableMonitorGeometry (int screenNumber, int monitorNumber)
		{
			var screens = ModernWindows.Main?.Screens.All;
			if (screens == null || screens.Count == 0)
				return new Xwt.Rectangle (0, 0, 1920, 1080);
			var screen = screens[Math.Clamp (monitorNumber, 0, screens.Count - 1)];
			var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
			var area = screen.WorkingArea;
			return new Xwt.Rectangle (area.X / scale, area.Y / scale, area.Width / scale, area.Height / scale);
		}

		public MonoDevelop.Components.Window FindFocusedModalWindow () => ModernWindows.ActiveModal?.ToWindow ();

		public MonoDevelop.Components.Window GetFocusedTopLevelWindow () => (ModernWindows.All.FirstOrDefault (w => w.IsActive) ?? ModernWindows.Main)?.ToWindow ();

		public bool GetIsFullscreen (MonoDevelop.Components.Window window) => window.ToAvaloniaWindow ()?.WindowState == WindowState.FullScreen;

		public bool IsModalDialogRunning () => ModernWindows.ActiveModal != null;

		public void SetIsFullscreen (PlatformService platform, MonoDevelop.Components.Window window, bool isFullscreen)
		{
			if (window.ToAvaloniaWindow () is Avalonia.Controls.Window w)
				w.WindowState = isFullscreen ? WindowState.FullScreen : WindowState.Normal;
		}

		public void RemoveWindowShadow (PlatformService platform, MonoDevelop.Components.Window window)
		{
		}

		public void SetMainWindowDecorations (PlatformService platform, MonoDevelop.Components.Window window)
		{
		}

		public string ToolkitVersion => "Avalonia " + typeof (Avalonia.Application).Assembly.GetName ().Version;

		public string ToolkitThemeName => "Quark Modern";

		public bool IsRunFromBundle () => false;
	}

	sealed class ModernCompletionHost : ICompletionHost
	{
		public static readonly ModernCompletionHost Instance = new ModernCompletionHost ();

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
		public ICompletionView CreateCompletionView () => LastCompletionView = new Quark.Modern.Editor.ModernCompletionListView ();

		internal Quark.Modern.Editor.ModernCompletionListView LastCompletionView { get; private set; }

		internal Quark.Modern.Editor.ModernParameterInformationView LastParameterView { get; private set; }

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
		public ICompletionView CreateDialogCompletionView () => new Quark.Modern.Editor.ModernCompletionListView ();

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
		public IParameterInformationView CreateParameterInformationView () => LastParameterView = new Quark.Modern.Editor.ModernParameterInformationView ();

		public void TrackMainWindow (Action destroyed, Action stateChanged)
		{
			TrackMainWindowDestroyed (destroyed);
			if (ModernWindows.Main != null)
				ModernWindows.Main.PropertyChanged += (sender, args) => {
					if (args.Property == Avalonia.Controls.Window.WindowStateProperty)
						stateChanged ();
				};
		}

		public void TrackMainWindowDestroyed (Action destroyed)
		{
			if (ModernWindows.Main != null)
				ModernWindows.Main.Closed += (sender, args) => destroyed ();
		}
	}

	sealed class ModernEditorHost : IEditorHost
	{
		public static readonly ModernEditorHost Instance = new ModernEditorHost ();

		[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense IAsyncQuickInfo* APIs")]
		public ITooltipProvider CreateProjectedTooltipProvider (MonoDevelop.Ide.Editor.Projection.Projection projection, ITooltipProvider projectedProvider) => projectedProvider;
	}

	sealed class ModernWelcomePageHost : IWelcomePageHost
	{
		public static readonly ModernWelcomePageHost Instance = new ModernWelcomePageHost ();

		public object CreateWelcomePage () => new StartPage ();

		public void ShowWelcomePage (object page, bool animate) => ModernWorkbench.Instance?.ShowStartPage ((StartPage)page);

		public void HideWelcomePage (bool animate) => ModernWorkbench.Instance?.HideStartPage ();

		public void OnMainWindowHidden (Action handler)
		{
			if (ModernWindows.Main != null)
				ModernWindows.Main.Closed += (sender, args) => handler ();
		}
	}

	sealed class ModernImageHost : IImageHost
	{
		public static readonly ModernImageHost Instance = new ModernImageHost ();

		static readonly Dictionary<StockIconSize, int> sizes = new Dictionary<StockIconSize, int> {
			[StockIconSize.Menu] = 16,
			[StockIconSize.SmallToolbar] = 16,
			[StockIconSize.LargeToolbar] = 24,
			[StockIconSize.Button] = 16,
			[StockIconSize.Dnd] = 32,
			[StockIconSize.Dialog] = 48,
		};

		public void RegisterIconFactory ()
		{
		}

		public bool LookupIconSize (StockIconSize size, out int width, out int height)
		{
			if (!sizes.TryGetValue (size, out width))
				width = 16;
			height = width;
			return true;
		}

		public Xwt.Drawing.Image WithSize (Xwt.Drawing.Image image, StockIconSize size)
		{
			LookupIconSize (size, out var width, out var height);
			return image.WithSize (width, height);
		}

		public Xwt.Drawing.Image CreateColorBlock (string name)
		{
			var color = Xwt.Drawing.Color.FromName (name);
			using var builder = new Xwt.Drawing.ImageBuilder (16, 16);
			builder.Context.Rectangle (0, 0, 16, 16);
			builder.Context.SetColor (color);
			builder.Context.Fill ();
			return builder.ToVectorImage ();
		}

		public Xwt.Drawing.Image GetThemeIcon (string name) => null;
	}

	sealed class ModernThemeHost : IThemeHost
	{
		public static readonly ModernThemeHost Instance = new ModernThemeHost ();

		public double ScaleFactor => ModernWindows.Main?.RenderScaling ?? 1;

		public Theme DetectUserInterfaceTheme ()
		{
			return ModernTheme.IsDark ? Theme.Dark : Theme.Light;
		}

		public void LoadWidgetStyle () => ModernTheme.ApplyToIdeStyles ();
	}

	sealed class ModernSolutionPadHost : ISolutionPadHost
	{
		public PadContent CreateSolutionPad (string padId) => new SolutionExplorerPad ();
	}
}
