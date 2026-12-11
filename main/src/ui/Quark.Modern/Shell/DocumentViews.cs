//
// DocumentViews.cs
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
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using MonoDevelop.Components;
using MonoDevelop.Components.Commands;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Gui.Content;
using MonoDevelop.Ide.Gui.Documents;
using MonoDevelop.Ide.Gui.Shell;
using Quark.Modern.Hosting;

namespace Quark.Modern.Shell
{
	abstract class ShellViewItem : Border, IShellDocumentViewItem, ICommandDelegator, IDisposable
	{
		readonly CancellationTokenSource cancellation = new CancellationTokenSource ();
		object delegatedCommandTarget;
		Task loadTask;
		bool disposed;
		bool hadFocus;

		protected ShellViewItem ()
		{
			PropertyChanged += (sender, args) => {
				if (args.Property == IsKeyboardFocusWithinProperty)
					OnFocusWithinChanged ();
			};
		}

		public DocumentView Item { get; set; }

		public string Title { get; private set; }

		public Xwt.Drawing.Image Icon { get; private set; }

		public ShellViewContainer ParentContainer { get; set; }

		EventHandler viewGotFocus;

		EventHandler viewLostFocus;

		event EventHandler IShellDocumentViewItem.GotFocus {
			add => viewGotFocus += value;
			remove => viewGotFocus -= value;
		}

		event EventHandler IShellDocumentViewItem.LostFocus {
			add => viewLostFocus += value;
			remove => viewLostFocus -= value;
		}

		public event EventHandler TitleChanged;

		public void SetTitle (string label, Xwt.Drawing.Image icon, string accessibilityDescription)
		{
			Title = label;
			Icon = icon;
			TitleChanged?.Invoke (this, EventArgs.Empty);
		}

		public void SetDelegatedCommandTarget (object target) => delegatedCommandTarget = target;

		public object GetDelegatedCommandTarget () => delegatedCommandTarget;

		public void Dispose ()
		{
			if (disposed)
				return;
			disposed = true;
			cancellation.Cancel ();
			cancellation.Dispose ();
			Item?.DetachFromView ();
			Item = null;
			ModernLayout.Detach (this);
		}

		public virtual void GrabViewFocus ()
		{
			var target = FocusTarget ();
			(target ?? this).Focus ();
		}

		protected virtual InputElement FocusTarget () => null;

		void OnFocusWithinChanged ()
		{
			var focused = IsKeyboardFocusWithin;
			if (focused == hadFocus)
				return;
			hadFocus = focused;
			if (focused)
				viewGotFocus?.Invoke (this, EventArgs.Empty);
			else
				viewLostFocus?.Invoke (this, EventArgs.Empty);
		}

		public Task LoadAsync () => disposed ? Task.CompletedTask : loadTask ??= LoadSafelyAsync ();

		async Task LoadSafelyAsync ()
		{
			try {
				await OnLoadAsync (cancellation.Token);
			} catch (Exception ex) when (ex is not OperationCanceledException) {
				LoggingService.LogError ("View failed to load", ex);
			}
		}

		protected abstract Task OnLoadAsync (CancellationToken token);
	}

	sealed class ShellViewContent : ShellViewItem, IShellDocumentViewContent
	{
		readonly DockPanel layout = new DockPanel ();
		readonly Border contentHost = new Border ();
		Func<CancellationToken, Task<MonoDevelop.Components.Control>> contentLoader;
		Avalonia.Controls.Control view;
		ShellToolbar topToolbar;
		ShellToolbar bottomToolbar;

		public ShellViewContent ()
		{
			layout.LastChildFill = true;
			layout.Children.Add (contentHost);
			Child = layout;
		}

		public IPathedDocument PathedDocument { get; private set; }

		public event EventHandler ContentInserted;

		public event EventHandler PathChanged;

		public void SetContentLoader (Func<CancellationToken, Task<MonoDevelop.Components.Control>> contentLoader) => this.contentLoader = contentLoader;

		protected override async Task OnLoadAsync (CancellationToken token)
		{
			if (contentLoader == null)
				return;
			var control = await contentLoader (token);
			if (token.IsCancellationRequested)
				return;
			view = control?.ToAvalonia ();
			contentHost.Child = view;
			ContentInserted?.Invoke (this, EventArgs.Empty);
		}

		protected override InputElement FocusTarget () => view as InputElement;

		public void ReloadContent ()
		{
			view = null;
			contentHost.Child = null;
		}

		public IShellDocumentToolbar GetToolbar (DocumentToolbarKind kind)
		{
			if (kind == DocumentToolbarKind.Top)
				return topToolbar ??= AddToolbar (Dock.Top);
			return bottomToolbar ??= AddToolbar (Dock.Bottom);
		}

		ShellToolbar AddToolbar (Dock dock)
		{
			var toolbar = new ShellToolbar ();
			DockPanel.SetDock (toolbar.Root, dock);
			layout.Children.Insert (0, toolbar.Root);
			return toolbar;
		}

		public void ShowPathBar (IPathedDocument pathedDocument)
		{
			if (PathedDocument != null)
				PathedDocument.PathChanged -= OnPathChanged;
			PathedDocument = pathedDocument;
			if (PathedDocument != null)
				PathedDocument.PathChanged += OnPathChanged;
			PathChanged?.Invoke (this, EventArgs.Empty);
		}

		public void HidePathBar () => ShowPathBar (null);

		void OnPathChanged (object sender, DocumentPathChangedEventArgs e) => PathChanged?.Invoke (this, EventArgs.Empty);
	}

	sealed class ShellViewContainer : ShellViewItem, IShellDocumentViewContainer
	{
		readonly List<ShellViewItem> views = new List<ShellViewItem> ();
		ShellViewItem activeView;

		public event EventHandler ActiveViewChanged;

		public event EventHandler CurrentModeChanged {
			add { }
			remove { }
		}

		public DocumentViewContainerMode CurrentMode { get; set; } = DocumentViewContainerMode.Tabs;

		public IReadOnlyList<ShellViewItem> Views => views;

		public IShellDocumentViewItem ActiveView {
			get => activeView;
			set => Activate (value as ShellViewItem);
		}

		void Activate (ShellViewItem view)
		{
			if (view == activeView)
				return;
			activeView = view;
			Child = view;
			view?.LoadAsync ().Ignore ();
			ActiveViewChanged?.Invoke (this, EventArgs.Empty);
		}

		public void InsertView (int position, IShellDocumentViewItem view)
		{
			var item = (ShellViewItem)view;
			item.ParentContainer = this;
			views.Insert (Math.Clamp (position, 0, views.Count), item);
			if (activeView == null)
				Activate (item);
		}

		public void ReplaceView (int position, IShellDocumentViewItem view)
		{
			var wasActive = views[position] == activeView;
			views[position] = (ShellViewItem)view;
			((ShellViewItem)view).ParentContainer = this;
			if (wasActive) {
				activeView = null;
				Activate ((ShellViewItem)view);
			}
		}

		public void RemoveView (int tabPos)
		{
			var removed = views[tabPos];
			views.RemoveAt (tabPos);
			if (removed == activeView) {
				activeView = null;
				Activate (views.FirstOrDefault ());
			}
		}

		public void ReorderView (int currentIndex, int newIndex)
		{
			var item = views[currentIndex];
			views.RemoveAt (currentIndex);
			views.Insert (newIndex, item);
		}

		public void SetSupportedModes (DocumentViewContainerMode supportedModes)
		{
		}

		public void RemoveAllViews ()
		{
			views.Clear ();
			activeView = null;
			Child = null;
		}

		public double[] GetRelativeSplitSizes () => views.Select (v => 1.0 / Math.Max (1, views.Count)).ToArray ();

		public void SetRelativeSplitSizes (double[] sizes)
		{
		}

		public override void GrabViewFocus () => activeView?.GrabViewFocus ();

		protected override InputElement FocusTarget () => activeView;

		protected override Task OnLoadAsync (CancellationToken token) => activeView?.LoadAsync () ?? Task.CompletedTask;
	}

	sealed class ShellToolbar : IShellDocumentToolbar
	{
		readonly StackPanel panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness (8, 2) };
		readonly List<MonoDevelop.Components.Control> children = new List<MonoDevelop.Components.Control> ();

		public ShellToolbar ()
		{
			Root = new Border { Child = panel };
		}

		public Border Root { get; }

		public void Add (MonoDevelop.Components.Control control, bool fill, int padding)
		{
			children.Add (control);
			if (control.ToAvalonia () is Avalonia.Controls.Control native)
				panel.Children.Add (native);
		}

		public void AddSpace () => panel.Children.Add (new Border { Width = 8 });

		public void Insert (MonoDevelop.Components.Control w, int index)
		{
			children.Insert (Math.Min (index, children.Count), w);
			if (w.ToAvalonia () is Avalonia.Controls.Control native)
				panel.Children.Insert (Math.Min (index, panel.Children.Count), native);
		}

		public void Remove (MonoDevelop.Components.Control widget)
		{
			children.Remove (widget);
			if (widget.ToAvalonia () is Avalonia.Controls.Control native)
				panel.Children.Remove (native);
		}

		public bool Visible {
			get => Root.IsVisible;
			set => Root.IsVisible = value;
		}

		public void ShowAll () => Root.IsVisible = true;

		public bool Sensitive {
			get => Root.IsEnabled;
			set => Root.IsEnabled = value;
		}

		public MonoDevelop.Components.Control[] Children => children.ToArray ();
	}
}
