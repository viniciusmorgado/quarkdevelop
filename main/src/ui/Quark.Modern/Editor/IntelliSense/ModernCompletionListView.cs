//
// ModernCompletionListView.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MonoDevelop.Core;
using MonoDevelop.Ide.CodeCompletion;
using MonoDevelop.Ide.Editor.Extension;
using Quark.Modern.Drawing;

namespace Quark.Modern.Editor
{
	sealed class CompletionRow
	{
		public CompletionRow (int item, string header)
		{
			Item = item;
			Header = header;
		}

		public int Item { get; }

		public string Header { get; }

		public bool IsHeader => Header != null;
	}

	sealed class ModernCompletionListView : ICompletionView
	{
		const double ListWidth = 400;
		const double RowHeight = 22;
		const int VisibleRows = 10;
		const int PageRows = 8;

		readonly ListBox list;
		readonly TextBlock loading;
		readonly TextBox previewEntry;
		readonly EditorPopup popup;
		readonly List<CompletionRow> rows = new List<CompletionRow> ();
		IListDataProvider provider;
		ICompletionViewEventSink eventSink;
		CompletionListFilterResult filterResult;
		int selection;
		bool inCategoryMode;
		bool selectionEnabled = true;
		ModernDeclarationView declarationView;

		public ModernCompletionListView ()
		{
			list = new ListBox {
				Width = ListWidth,
				MaxHeight = RowHeight * VisibleRows + 4,
				Focusable = false,
				SelectionMode = SelectionMode.Single,
				ItemTemplate = new FuncDataTemplate<CompletionRow> ((row, _) => BuildRow (row)),
			};
			list.Styles.Add (new Style (selector => selector.OfType<ListBoxItem> ()) {
				Setters = {
					new Setter (ListBoxItem.PaddingProperty, new Thickness (4, 1)),
					new Setter (ListBoxItem.MinHeightProperty, RowHeight),
					new Setter (InputElement.FocusableProperty, false),
				},
			});
			list.AddHandler (InputElement.PointerPressedEvent, OnListPointerPressed, RoutingStrategies.Tunnel);
			list.AddHandler (ScrollViewer.ScrollChangedEvent, (sender, e) => eventSink?.OnListScrolled ());
			loading = new TextBlock { Text = GettextCatalog.GetString ("Updating..."), Margin = new Thickness (6, 3), IsVisible = false };
			loading.Bind (TextBlock.ForegroundProperty, loading.GetResourceObservable ("Brush.Text.Secondary"));
			previewEntry = new TextBox { IsVisible = false, Margin = new Thickness (2) };
			previewEntry.TextChanged += (sender, e) => eventSink?.OnPreviewCompletionEntryChanged (previewEntry.Text ?? "");
			previewEntry.KeyDown += OnPreviewEntryKeyDown;
			previewEntry.LostFocus += (sender, e) => eventSink?.OnPreviewCompletionEntryLostFocus ();
			var panel = new DockPanel ();
			DockPanel.SetDock (previewEntry, Dock.Top);
			DockPanel.SetDock (loading, Dock.Bottom);
			panel.Children.Add (previewEntry);
			panel.Children.Add (loading);
			panel.Children.Add (list);
			var frame = new Border {
				Child = panel,
				BorderThickness = new Thickness (1),
				CornerRadius = new CornerRadius (4),
			};
			frame.Bind (Border.BackgroundProperty, frame.GetResourceObservable ("Brush.Surface.Popup"));
			frame.Bind (Border.BorderBrushProperty, frame.GetResourceObservable ("Brush.Border.Default"));
			frame.Bind (TextBlock.FontFamilyProperty, frame.GetResourceObservable ("Font.Code"));
			frame.SizeChanged += (sender, e) => eventSink?.OnAllocationChanged ();
			popup = new EditorPopup (frame);
		}

		internal ListBox List => list;

		internal IReadOnlyList<CompletionRow> Rows => rows;

		internal IReadOnlyList<string> ItemTexts => rows.Where (row => !row.IsHeader && provider != null).Select (row => provider.GetText (row.Item)).ToList ();

		internal ModernTextEditorView Editor => popup.Editor;

		internal Control Frame => (Control)popup.Popup.Child;

		public void Initialize (IListDataProvider provider, ICompletionViewEventSink eventSink)
		{
			this.provider = provider;
			this.eventSink = eventSink;
		}

		public void ShowFilteredItems (CompletionListFilterResult filterResult)
		{
			this.filterResult = filterResult;
			RebuildRows ();
		}

		void RebuildRows ()
		{
			rows.Clear ();
			if (filterResult != null) {
				var categories = filterResult.CategorizedItems;
				if (inCategoryMode && categories != null && categories.Count > 0) {
					foreach (var category in categories) {
						if (category.CompletionCategory != null)
							rows.Add (new CompletionRow (-1, category.CompletionCategory.DisplayText ?? ""));
						rows.AddRange (category.Items.Select (item => new CompletionRow (item, null)));
					}
				} else {
					rows.AddRange (filterResult.FilteredItems.Select (item => new CompletionRow (item, null)));
				}
			}
			list.ItemsSource = rows.ToList ();
			SyncListSelection ();
		}

		List<int> Items () => rows.Where (row => !row.IsHeader).Select (row => row.Item).ToList ();

		public void MoveCursor (int relative)
		{
			var items = Items ();
			if (items.Count == 0)
				return;
			var index = Math.Clamp (items.IndexOf (SelectedItemIndex) + relative, 0, items.Count - 1);
			var next = items[index];
			SelectedItemIndex = SelectedItemIndex == next && relative < 0 ? items[0] : next;
		}

		public void PageDown () => MoveCursor (PageRows);

		public void PageUp () => MoveCursor (-PageRows);

		public void ResetState ()
		{
			selection = 0;
			filterResult = null;
			rows.Clear ();
			list.ItemsSource = null;
		}

		public void ResetSizes ()
		{
		}

		public void ShowLoadingMessage () => loading.IsVisible = true;

		public void HideLoadingMessage () => loading.IsVisible = false;

		public void Show ()
		{
			popup.Show ();
			SyncListSelection ();
		}

		public void Hide ()
		{
			popup.Hide ();
			declarationView?.Hide ();
			previewEntry.IsVisible = false;
		}

		public void Destroy ()
		{
			Hide ();
			popup.Detach ();
		}

		public void Reposition (int triggerX, int triggerY, int triggerHeight, bool force)
		{
			var anchor = popup.ScreenToTextView (triggerX, triggerY, triggerHeight);
			if (anchor != null)
				popup.PlaceBelow (anchor.Value);
		}

		public void RepositionWindow (Xwt.Rectangle? r)
		{
		}

		public void ShowPreviewCompletionEntry ()
		{
			previewEntry.Text = "";
			previewEntry.IsVisible = true;
			Avalonia.Threading.Dispatcher.UIThread.Post (() => previewEntry.Focus ());
		}

		void OnPreviewEntryKeyDown (object sender, KeyEventArgs e)
		{
			if (eventSink == null)
				return;
			if (e.Key == Key.Enter) {
				eventSink.OnPreviewCompletionEntryActivated ();
				e.Handled = true;
				return;
			}
			var descriptor = ModernTextEditorView.DescriptorFor (e);
			if (!eventSink.OnPreProcessPreviewCompletionEntryKey (descriptor))
				e.Handled = true;
		}

		public IDeclarationView CreateDeclarationView ()
		{
			declarationView ??= new ModernDeclarationView ();
			return declarationView;
		}

		public bool RepositionDeclarationViewWindow (IDeclarationView view, int selectedItem)
		{
			if (view is not ModernDeclarationView modern || !popup.IsOpen)
				return false;
			var rowIndex = rows.FindIndex (row => !row.IsHeader && row.Item == selectedItem);
			if (rowIndex < 0)
				return false;
			var container = list.ContainerFromIndex (rowIndex);
			if (container == null || !container.IsEffectivelyVisible)
				return false;
			modern.ShowNextTo (popup.Editor, container);
			return true;
		}

		public void UpdateTransientFor (CompletionTextEditorExtension extension, ICompletionWidget completionWidget)
		{
			var editor = completionWidget as ModernTextEditorView ?? extension?.Editor?.GetContent<ModernTextEditorView> ();
			if (editor != null)
				popup.Attach (editor);
		}

		public int SelectedItemIndex {
			get => selection < 0 || rows.Count == 0 ? -1 : selection;
			set {
				if (value == selection)
					return;
				selection = value;
				SyncListSelection ();
				eventSink?.OnSelectedItemChanged ();
			}
		}

		void SyncListSelection ()
		{
			var rowIndex = selectionEnabled ? rows.FindIndex (row => !row.IsHeader && row.Item == selection) : -1;
			list.SelectedIndex = rowIndex;
			if (rowIndex >= 0)
				list.ScrollIntoView (rowIndex);
		}

		public bool InCategoryMode {
			get => inCategoryMode;
			set {
				if (inCategoryMode == value)
					return;
				inCategoryMode = value;
				RebuildRows ();
			}
		}

		public bool SelectionEnabled {
			get => selectionEnabled;
			set {
				selectionEnabled = value;
				SyncListSelection ();
			}
		}

		public bool Visible => popup.IsOpen;

		public Xwt.Rectangle Allocation {
			get {
				var frame = Frame;
				return new Xwt.Rectangle (0, 0, frame.Bounds.Width, frame.Bounds.Height);
			}
		}

		public int X => popup.ScreenBounds ().X;

		public int Y => popup.ScreenBounds ().Y;

		void OnListPointerPressed (object sender, PointerPressedEventArgs e)
		{
			e.Handled = true;
			var container = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem> (true);
			if (container == null)
				return;
			var rowIndex = list.IndexFromContainer (container);
			if (rowIndex < 0 || rowIndex >= rows.Count || rows[rowIndex].IsHeader)
				return;
			SelectedItemIndex = rows[rowIndex].Item;
			if (e.ClickCount >= 2)
				eventSink?.OnDoubleClick ();
		}

		Control BuildRow (CompletionRow row)
		{
			if (row == null)
				return new TextBlock ();
			if (row.IsHeader) {
				var header = new TextBlock { Text = row.Header, FontWeight = FontWeight.SemiBold, FontSize = 11, Margin = new Thickness (2, 4, 2, 0) };
				header.Bind (TextBlock.ForegroundProperty, header.GetResourceObservable ("Brush.Text.Secondary"));
				return header;
			}
			var grid = new Grid { ColumnDefinitions = new ColumnDefinitions ("20,*,Auto") };
			if (provider == null || row.Item < 0 || row.Item >= provider.ItemCount)
				return grid;
			var icon = provider.GetIcon (row.Item);
			if (icon != null) {
				var image = new Image { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, Source = XwtImages.ToAvalonia (icon, 16) };
				grid.Children.Add (image);
			}
			var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
			text.Bind (TextBlock.ForegroundProperty, text.GetResourceObservable ("Brush.Text.Primary"));
			FillHighlighted (text, provider.GetText (row.Item) ?? "", provider.GetHighlightedTextIndices (row.Item));
			Grid.SetColumn (text, 1);
			grid.Children.Add (text);
			var description = provider.GetRightSideDescription (row.Item, false);
			if (!string.IsNullOrEmpty (description)) {
				var right = new TextBlock { Margin = new Thickness (8, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
				right.Bind (TextBlock.ForegroundProperty, right.GetResourceObservable ("Brush.Text.Secondary"));
				MarkupText.Fill (right, description);
				Grid.SetColumn (right, 2);
				grid.Children.Add (right);
			}
			return grid;
		}

		static void FillHighlighted (TextBlock block, string text, int[] highlights)
		{
			block.Inlines ??= new InlineCollection ();
			if (highlights == null || highlights.Length == 0) {
				block.Inlines.Add (new Run (text));
				return;
			}
			var marked = new HashSet<int> (highlights);
			var start = 0;
			while (start < text.Length) {
				var bold = marked.Contains (start);
				var end = start + 1;
				while (end < text.Length && marked.Contains (end) == bold)
					end++;
				var run = new Run (text.Substring (start, end - start));
				if (bold) {
					run.FontWeight = FontWeight.Bold;
					run.Bind (TextElement.ForegroundProperty, block.GetResourceObservable ("Brush.Accent.Base"));
				}
				block.Inlines.Add (run);
				start = end;
			}
		}
	}
}
