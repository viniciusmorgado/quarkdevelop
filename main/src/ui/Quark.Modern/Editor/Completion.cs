//
// Completion.cs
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
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.Tags;
using MonoDevelop.Core;
using Quark.Modern.Shell;
using RoslynCompletionItem = Microsoft.CodeAnalysis.Completion.CompletionItem;
using RoslynCompletionService = Microsoft.CodeAnalysis.Completion.CompletionService;

namespace Quark.Modern.Editor
{
	sealed class CompletionController : IDisposable
	{
		readonly CodeEditor owner;
		CompletionWindow window;
		CancellationTokenSource pending;

		public CompletionController (CodeEditor owner) => this.owner = owner;

		public bool IsOpen => window != null;

		public IReadOnlyList<string> Items => window?.CompletionList.CompletionData.Select (d => d.Text).ToList () ?? (IReadOnlyList<string>)Array.Empty<string> ();

		public void OnTextEntered (string text)
		{
			if (string.IsNullOrEmpty (text))
				return;
			var c = text[^1];
			if (window != null)
				return;
			if (c == '.' || char.IsLetter (c) || c == '_')
				ShowAsync (CompletionTrigger.CreateInsertionTrigger (c)).Ignore ();
		}

		public void Show () => ShowAsync (CompletionTrigger.Invoke).Ignore ();

		public void Close () => window?.Close ();

		public void Dispose ()
		{
			window?.Close ();
			pending?.Dispose ();
			pending = null;
		}

		async Task ShowAsync (CompletionTrigger trigger)
		{
			if (pending != null) {
				await pending.CancelAsync ();
				pending.Dispose ();
			}
			pending = new CancellationTokenSource ();
			var token = pending.Token;
			var document = owner.RoslynDocument;
			if (document == null)
				return;
			var service = RoslynCompletionService.GetService (document);
			if (service == null)
				return;
			var caret = owner.CaretOffset;
			Microsoft.CodeAnalysis.Completion.CompletionList list;
			try {
				list = await service.GetCompletionsAsync (document, caret, trigger, cancellationToken: token);
			} catch (OperationCanceledException) {
				return;
			} catch (Exception ex) {
				LoggingService.LogError ("Completion failed", ex);
				return;
			}
			if (token.IsCancellationRequested || list == null || list.ItemsList.Count == 0 || owner.CaretOffset != caret || window != null)
				return;
			var textArea = owner.TextArea;
			window = new CompletionWindow (textArea) {
				StartOffset = list.Span.Start,
				EndOffset = caret,
				CloseWhenCaretAtBeginning = true,
				Width = 420,
			};
			window.Classes.Add ("modern");
			foreach (var item in list.ItemsList.OrderBy (i => i.SortText, StringComparer.OrdinalIgnoreCase))
				window.CompletionList.CompletionData.Add (new RoslynCompletionData (item, service, document));
			var typed = textArea.Document.GetText (list.Span.Start, Math.Max (0, caret - list.Span.Start));
			window.Closed += (sender, args) => window = null;
			window.Show ();
			if (typed.Length > 0)
				window.CompletionList.SelectItem (typed);
		}
	}

	sealed class RoslynCompletionData : ICompletionData
	{
		readonly RoslynCompletionItem item;
		readonly RoslynCompletionService service;
		readonly Document document;
		TextBlock description;

		public RoslynCompletionData (RoslynCompletionItem item, RoslynCompletionService service, Document document)
		{
			this.item = item;
			this.service = service;
			this.document = document;
		}

		public Avalonia.Media.IImage Image => null;

		public string Text => item.FilterText;

		public object Content {
			get {
				var (icon, color) = IconFor (item);
				var glyph = Icons.Create (icon, 14, color);
				glyph.Margin = new Avalonia.Thickness (0, 0, 8, 0);
				return new StackPanel {
					Orientation = Orientation.Horizontal,
					Children = {
						glyph,
						new TextBlock { Text = item.DisplayTextPrefix + item.DisplayText + item.DisplayTextSuffix, VerticalAlignment = VerticalAlignment.Center },
						new TextBlock { Text = item.InlineDescription, Classes = { "small", "tertiary" }, Margin = new Avalonia.Thickness (8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
					},
				};
			}
		}

		public object Description {
			get {
				if (description != null)
					return description;
				description = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 360 };
				LoadDescriptionAsync ().Ignore ();
				return description;
			}
		}

		async Task LoadDescriptionAsync ()
		{
			try {
				var text = await service.GetDescriptionAsync (document, item);
				var value = text?.Text;
				Dispatcher.UIThread.Post (() => description.Text = value);
			} catch (Exception ex) {
				LoggingService.LogError ("Completion description failed", ex);
			}
		}

		public double Priority => item.Rules.MatchPriority;

		public void Complete (TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
		{
			var insertion = item.Properties.TryGetValue ("InsertionText", out var value) ? value : item.DisplayText;
			textArea.Document.Replace (completionSegment, insertion);
		}

		static (string Icon, string Color) IconFor (RoslynCompletionItem item)
		{
			var tags = item.Tags;
			if (tags.Contains (WellKnownTags.Keyword))
				return ("command", "Syntax.Keyword");
			if (tags.Contains (WellKnownTags.Method) || tags.Contains (WellKnownTags.ExtensionMethod))
				return ("method", "Syntax.Method");
			if (tags.Contains (WellKnownTags.Property))
				return ("property", "Syntax.Type");
			if (tags.Contains (WellKnownTags.Field) || tags.Contains (WellKnownTags.Local) || tags.Contains (WellKnownTags.Parameter) || tags.Contains (WellKnownTags.Constant))
				return ("field", "Accent.Base");
			if (tags.Contains (WellKnownTags.Event))
				return ("event", "State.Warning");
			if (tags.Contains (WellKnownTags.Enum) || tags.Contains (WellKnownTags.EnumMember))
				return ("enum", "Syntax.Type");
			if (tags.Contains (WellKnownTags.Structure))
				return ("struct", "Syntax.Type");
			if (tags.Contains (WellKnownTags.Namespace))
				return ("namespace", "Text.Secondary");
			if (tags.Contains (WellKnownTags.Class) || tags.Contains (WellKnownTags.Interface) || tags.Contains (WellKnownTags.Delegate) || tags.Contains (WellKnownTags.TypeParameter))
				return ("type", "Syntax.Type");
			return ("dot", "Text.Tertiary");
		}
	}
}
