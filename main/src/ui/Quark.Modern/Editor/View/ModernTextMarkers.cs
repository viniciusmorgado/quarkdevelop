//
// ModernTextMarkers.cs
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
using Microsoft.VisualStudio.Text;
using MonoDevelop.Components;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.Tasks;
using MonoDevelop.Ide.TypeSystem;

namespace Quark.Modern.Editor
{
	abstract class ModernSegmentMarker : ITextSegmentMarker
	{
		ITrackingSpan span;
		int offset;
		int length;

		protected ModernSegmentMarker (int offset, int length)
		{
			this.offset = offset;
			this.length = length;
		}

		public int Offset => Current ().Start;

		public int Length => Current ().Length;

		public int EndOffset => Current ().End;

		public bool IsVisible { get; set; } = true;

		public object Tag { get; set; }

		public event EventHandler<TextMarkerMouseEventArgs> MousePressed;

		public event EventHandler<TextMarkerMouseEventArgs> MouseHover;

		internal void Track (ITextSnapshot snapshot)
		{
			var start = Math.Clamp (offset, 0, snapshot.Length);
			span = snapshot.CreateTrackingSpan (start, Math.Clamp (length, 0, snapshot.Length - start), SpanTrackingMode.EdgeExclusive);
		}

		Span Current ()
		{
			if (span == null)
				return new Span (offset, length);
			var current = span.GetSpan (span.TextBuffer.CurrentSnapshot);
			return current.Span;
		}

		internal void RaiseMousePressed (TextMarkerMouseEventArgs args) => MousePressed?.Invoke (this, args);

		internal void RaiseMouseHover (TextMarkerMouseEventArgs args) => MouseHover?.Invoke (this, args);
	}

	sealed class ModernUsageMarker : ModernSegmentMarker
	{
		public ModernUsageMarker (Usage usage) : base (usage.Offset, usage.Length)
		{
			Usage = usage;
		}

		public Usage Usage { get; }
	}

	sealed class ModernLinkMarker : ModernSegmentMarker, ILinkTextMarker
	{
		public ModernLinkMarker (int offset, int length, Action<LinkRequest> activateLink) : base (offset, length)
		{
			ActivateLink = activateLink;
		}

		public Action<LinkRequest> ActivateLink { get; }

		public bool OnlyShowLinkOnHover { get; set; }
	}

	sealed class ModernGenericSegmentMarker : ModernSegmentMarker, IGenericTextSegmentMarker
	{
		HslColor color;

		public ModernGenericSegmentMarker (TextSegmentMarkerEffect effect, HslColor? color, int offset, int length) : base (offset, length)
		{
			Effect = effect;
			if (color.HasValue)
				Color = color.Value;
		}

		public TextSegmentMarkerEffect Effect { get; }

		public bool HasColor { get; private set; }

		public HslColor Color {
			get => color;
			set {
				color = value;
				HasColor = true;
			}
		}
	}

	sealed class ModernSmartTagMarker : ModernSegmentMarker, ISmartTagMarker
	{
		public ModernSmartTagMarker (int offset, DocumentLocation realLocation) : base (offset, 0)
		{
			RealLocation = realLocation;
		}

		public DocumentLocation RealLocation { get; }

		public event EventHandler ShowPopup;

		public event EventHandler CancelPopup;

		public bool IsInsideSmartTag (double x, double y) => false;

		internal void RaiseShowPopup () => ShowPopup?.Invoke (this, EventArgs.Empty);

		internal void RaiseCancelPopup () => CancelPopup?.Invoke (this, EventArgs.Empty);
	}

	sealed class ModernErrorMarker : ModernSegmentMarker, IErrorMarker
	{
		public ModernErrorMarker (Error error, int offset, int length) : base (offset, length)
		{
			Error = error;
		}

		public Error Error { get; }
	}

	abstract class ModernLineMarker : ITextLineMarker
	{
		ITrackingPoint start;

		public IDocumentLine Line => Owner == null || start == null ? null : Owner.TextDocument.GetLineByOffset (start.GetPosition (start.TextBuffer.CurrentSnapshot));

		public bool IsVisible { get; set; } = true;

		public object Tag { get; set; }

		internal ModernTextEditorView Owner { get; private set; }

		internal void Attach (ModernTextEditorView owner, IDocumentLine line)
		{
			Owner = owner;
			var snapshot = owner.TextBuffer.CurrentSnapshot;
			start = snapshot.CreateTrackingPoint (Math.Clamp (line.Offset, 0, snapshot.Length), PointTrackingMode.Negative);
		}

		internal void Detach ()
		{
			Owner = null;
			start = null;
		}
	}

	sealed class ModernUrlLineMarker : ModernLineMarker, IUrlTextLineMarker
	{
		public ModernUrlLineMarker (string url, UrlType urlType, int startColumn, int endColumn)
		{
			Url = url;
			UrlType = urlType;
			StartColumn = startColumn;
			EndColumn = endColumn;
		}

		public string Url { get; }

		public UrlType UrlType { get; }

		public int StartColumn { get; }

		public int EndColumn { get; }
	}

	sealed class ModernDebugLineMarker : ModernLineMarker, ICurrentDebugLineTextMarker
	{
		public ModernDebugLineMarker (int offset, int length)
		{
			Offset = offset;
			Length = length;
		}

		public int Offset { get; }

		public int Length { get; }
	}

	sealed class ModernPlainLineMarker : ModernLineMarker
	{
		public const string Separator = "separator";

		public const string Assembly = "asm";

		public ModernPlainLineMarker (string kind)
		{
			Kind = kind;
		}

		public string Kind { get; }
	}

	sealed class ModernUnitTestMarker : ModernLineMarker, IUnitTestMarker
	{
		public ModernUnitTestMarker (UnitTestMarkerHost host, UnitTestLocation unitTest)
		{
			Host = host;
			UnitTest = unitTest;
		}

		public UnitTestMarkerHost Host { get; }

		public UnitTestLocation UnitTest { get; }

		public void UpdateState () => Owner?.Surface.TextArea.TextView.Redraw ();
	}

	sealed class ModernMessageBubbleMarker : ModernLineMarker, IMessageBubbleLineMarker
	{
		readonly List<TaskListEntry> tasks = new List<TaskListEntry> ();

		public int TaskCount => tasks.Count;

		public TaskListEntry PrimaryTask { get; set; }

		public IEnumerable<TaskListEntry> Tasks => tasks;

		public bool IsError => tasks.Exists (task => task.Severity == TaskSeverity.Error);

		public void AddTask (TaskListEntry task)
		{
			tasks.Add (task);
			PrimaryTask ??= task;
		}
	}

	sealed class ModernTextMarkerMouseEventArgs : TextMarkerMouseEventArgs
	{
		readonly bool contextMenu;

		public ModernTextMarkerMouseEventArgs (Avalonia.Point position, bool contextMenu)
		{
			X = position.X;
			Y = position.Y;
			this.contextMenu = contextMenu;
		}

		public override double X { get; }

		public override double Y { get; }

		public override object OverwriteCursor { get; set; }

		public override string TooltipMarkup { get; set; }

		public override bool TriggersContextMenu () => contextMenu;
	}

	sealed class ModernTextMarkerFactory : ITextMarkerFactory
	{
		public IUrlTextLineMarker CreateUrlTextMarker (TextEditor editor, string value, UrlType url, string syntax, int startCol, int endCol)
			=> new ModernUrlLineMarker (value, url, startCol, endCol);

		public ICurrentDebugLineTextMarker CreateCurrentDebugLineTextMarker (TextEditor editor, int offset, int length)
			=> new ModernDebugLineMarker (offset, length);

		public ITextLineMarker CreateAsmLineMarker (TextEditor editor) => new ModernPlainLineMarker (ModernPlainLineMarker.Assembly);

		public IUnitTestMarker CreateUnitTestMarker (TextEditor editor, UnitTestMarkerHost host, UnitTestLocation unitTestLocation)
			=> new ModernUnitTestMarker (host, unitTestLocation);

		public IMessageBubbleLineMarker CreateMessageBubbleLineMarker (TextEditor editor) => new ModernMessageBubbleMarker ();

		public ITextLineMarker CreateLineSeparatorMarker (TextEditor editor) => new ModernPlainLineMarker (ModernPlainLineMarker.Separator);

		public ITextSegmentMarker CreateUsageMarker (TextEditor editor, Usage usage) => new ModernUsageMarker (usage);

		public ILinkTextMarker CreateLinkMarker (TextEditor editor, int offset, int length, Action<LinkRequest> activateLink)
			=> new ModernLinkMarker (offset, length, activateLink);

		public IGenericTextSegmentMarker CreateGenericTextSegmentMarker (TextEditor editor, TextSegmentMarkerEffect effect, HslColor? color, int offset, int length)
			=> new ModernGenericSegmentMarker (effect, color, offset, length);

		public ISmartTagMarker CreateSmartTagMarker (TextEditor editor, int offset, DocumentLocation realLocation)
			=> new ModernSmartTagMarker (offset, realLocation);

		public IErrorMarker CreateErrorMarker (TextEditor editor, Error info, int offset, int length)
			=> new ModernErrorMarker (info, offset, length);
	}
}
