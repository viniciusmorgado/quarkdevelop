//
// ModernTextEditorView.Foldings.cs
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

using System.Collections.Generic;
using System.Linq;
using AvaloniaEdit.Folding;
using MonoDevelop.Ide.Editor;

namespace Quark.Modern.Editor
{
	partial class ModernTextEditorView
	{
		FoldingManager foldingManager;

		void InitializeFoldings () => foldingManager = FoldingManager.Install (surface.TextArea);

		void DisposeFoldings ()
		{
			if (foldingManager == null)
				return;
			FoldingManager.Uninstall (foldingManager);
			foldingManager = null;
		}

		public IFoldSegment CreateFoldSegment (int offset, int length, bool isFolded = false)
			=> new ModernFoldSegment (offset, length, isFolded);

		public void SetFoldings (IEnumerable<IFoldSegment> foldings)
		{
			if (foldingManager == null)
				return;
			var textLength = surface.Document.TextLength;
			var requested = foldings
				.Where (folding => folding.Offset >= 0 && folding.Length > 0 && folding.EndOffset <= textLength)
				.OrderBy (folding => folding.Offset)
				.ToList ();
			var wanted = requested.Select (folding => new NewFolding (folding.Offset, folding.EndOffset) {
				Name = string.IsNullOrEmpty (folding.CollapsedText) ? "..." : folding.CollapsedText,
				DefaultClosed = folding.IsCollapsed,
			});
			foldingManager.UpdateFoldings (wanted, -1);
			foreach (var folding in requested) {
				var section = foldingManager.GetFoldingsAt (folding.Offset).FirstOrDefault (candidate => candidate.EndOffset == folding.EndOffset);
				if (section != null)
					section.Tag = folding.FoldingType;
				(folding as ModernFoldSegment)?.Bind (section);
			}
		}

		public void ToggleAllFoldings ()
		{
			if (foldingManager == null)
				return;
			var all = foldingManager.AllFoldings.ToList ();
			var fold = !all.Any (section => section.IsFolded);
			foreach (var section in all)
				section.IsFolded = fold;
			AfterFoldingChange ();
		}

		public void FoldDefinitions ()
		{
			if (foldingManager == null)
				return;
			var all = foldingManager.AllFoldings.ToList ();
			var members = all.Where (section => IsMemberOrComment (section)).ToList ();
			var fold = !members.Any (section => section.IsFolded);
			foreach (var section in all) {
				if (TypeOf (section) == FoldingType.TypeDefinition)
					section.IsFolded = false;
			}
			foreach (var section in members)
				section.IsFolded = fold;
			AfterFoldingChange ();
		}

		public void ToggleFolding ()
		{
			if (foldingManager == null)
				return;
			var caretLine = surface.Document.GetLineByOffset (surface.TextArea.Caret.Offset);
			var innermost = foldingManager.AllFoldings
				.Where (section => surface.Document.GetLineByOffset (section.StartOffset).LineNumber <= caretLine.LineNumber && section.EndOffset >= caretLine.Offset)
				.Where (section => section.StartOffset <= caretLine.EndOffset)
				.OrderByDescending (section => section.StartOffset)
				.FirstOrDefault ();
			if (innermost == null)
				return;
			innermost.IsFolded = !innermost.IsFolded;
			AfterFoldingChange ();
		}

		void AfterFoldingChange ()
		{
			var offset = surface.TextArea.Caret.Offset;
			var hidden = foldingManager.GetFoldingsContaining (offset).Where (section => section.IsFolded && section.StartOffset < offset).OrderBy (section => section.StartOffset).FirstOrDefault ();
			if (hidden != null)
				surface.TextArea.Caret.Offset = hidden.StartOffset;
			surface.TextArea.Caret.BringCaretToView ();
		}

		static FoldingType TypeOf (FoldingSection section) => section.Tag is FoldingType type ? type : FoldingType.Unknown;

		static bool IsMemberOrComment (FoldingSection section) => TypeOf (section) is FoldingType.TypeMember or FoldingType.Comment;

		public IEnumerable<IFoldSegment> GetFoldingsContaining (int offset)
			=> foldingManager?.GetFoldingsContaining (offset).Select (Wrap) ?? Enumerable.Empty<IFoldSegment> ();

		public IEnumerable<IFoldSegment> GetFoldingsIn (int offset, int length)
		{
			if (foldingManager == null)
				return Enumerable.Empty<IFoldSegment> ();
			var end = offset + length;
			return foldingManager.AllFoldings
				.Where (section => section.StartOffset >= offset && section.EndOffset <= end)
				.Select (Wrap)
				.ToList ();
		}

		static IFoldSegment Wrap (FoldingSection section)
		{
			var folding = new ModernFoldSegment (section.StartOffset, section.Length, section.IsFolded) { FoldingType = TypeOf (section) };
			folding.Bind (section);
			return folding;
		}
	}

	sealed class ModernFoldSegment : IFoldSegment
	{
		FoldingSection section;
		readonly int offset;
		readonly int length;
		bool isCollapsed;
		string collapsedText;

		public ModernFoldSegment (int offset, int length, bool isCollapsed)
		{
			this.offset = offset;
			this.length = length;
			this.isCollapsed = isCollapsed;
		}

		public int Offset => section?.StartOffset ?? offset;

		public int Length => section?.Length ?? length;

		public int EndOffset => Offset + Length;

		public bool IsCollapsed {
			get => section?.IsFolded ?? isCollapsed;
			set {
				isCollapsed = value;
				if (section != null)
					section.IsFolded = value;
			}
		}

		public string CollapsedText {
			get => section?.Title ?? collapsedText;
			set {
				collapsedText = value;
				if (section != null)
					section.Title = value;
			}
		}

		public FoldingType FoldingType { get; set; }

		internal void Bind (FoldingSection foldingSection)
		{
			section = foldingSection;
			if (section == null)
				return;
			if (collapsedText != null)
				section.Title = collapsedText;
		}
	}
}
