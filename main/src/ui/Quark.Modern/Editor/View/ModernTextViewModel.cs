//
// ModernTextViewModel.cs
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
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Utilities;

namespace Quark.Modern.Editor
{
	sealed class ModernTextDataModel : ITextDataModel
	{
		public ModernTextDataModel (ITextBuffer buffer)
		{
			DocumentBuffer = buffer;
			buffer.ContentTypeChanged += OnContentTypeChanged;
		}

		public IContentType ContentType => DocumentBuffer.ContentType;

		public ITextBuffer DocumentBuffer { get; }

		public ITextBuffer DataBuffer => DocumentBuffer;

		public event EventHandler<TextDataModelContentTypeChangedEventArgs> ContentTypeChanged;

		void OnContentTypeChanged (object sender, ContentTypeChangedEventArgs e)
			=> ContentTypeChanged?.Invoke (this, new TextDataModelContentTypeChangedEventArgs (e.BeforeContentType, e.AfterContentType));

		internal void Detach () => DocumentBuffer.ContentTypeChanged -= OnContentTypeChanged;
	}

	sealed class ModernTextViewModel : ITextViewModel
	{
		readonly ModernTextDataModel dataModel;

		public ModernTextViewModel (ModernTextDataModel dataModel)
		{
			this.dataModel = dataModel;
		}

		public ITextDataModel DataModel => dataModel;

		public ITextBuffer DataBuffer => dataModel.DataBuffer;

		public ITextBuffer EditBuffer => dataModel.DocumentBuffer;

		public ITextBuffer VisualBuffer => dataModel.DocumentBuffer;

		public PropertyCollection Properties { get; } = new PropertyCollection ();

		public SnapshotPoint GetNearestPointInVisualBuffer (SnapshotPoint editBufferPoint) => editBufferPoint;

		public SnapshotPoint GetNearestPointInVisualSnapshot (SnapshotPoint editBufferPoint, ITextSnapshot targetVisualSnapshot, PointTrackingMode trackingMode)
			=> editBufferPoint.TranslateTo (targetVisualSnapshot, trackingMode);

		public bool IsPointInVisualBuffer (SnapshotPoint editBufferPoint, PositionAffinity affinity) => true;

		public void Dispose () => dataModel.Detach ();
	}

	sealed class ModernTextViewRoleSet : ITextViewRoleSet
	{
		readonly HashSet<string> roles;

		public ModernTextViewRoleSet (IEnumerable<string> roles)
		{
			this.roles = new HashSet<string> (roles ?? Enumerable.Empty<string> (), StringComparer.OrdinalIgnoreCase);
		}

		public bool Contains (string textViewRole) => roles.Contains (textViewRole);

		public bool ContainsAll (IEnumerable<string> textViewRoles) => textViewRoles.All (Contains);

		public bool ContainsAny (IEnumerable<string> textViewRoles) => textViewRoles.Any (Contains);

		public ITextViewRoleSet UnionWith (ITextViewRoleSet roleSet) => new ModernTextViewRoleSet (roles.Concat (roleSet));

		public IEnumerator<string> GetEnumerator () => roles.GetEnumerator ();

		System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator () => GetEnumerator ();

		public override string ToString () => string.Join (",", roles);
	}
}
