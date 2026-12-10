//
// ModernTextEditorController.cs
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
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Text;
using MonoDevelop.Components;
using MonoDevelop.Core;
using MonoDevelop.Core.FeatureConfiguration;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Desktop;
using MonoDevelop.Ide.Gui.Documents;
using Quark.Modern.Hosting;

namespace Quark.Modern.Editor
{
	[ExportDocumentControllerFactory (Id = "ModernTextEditor", MimeType = "*", InsertBefore = "TextEditor")]
	sealed class ModernTextEditorFactory : FileDocumentControllerFactory
	{
		public override string Id => "Quark.Modern.TextEditor";

		internal const string TextEditorViewFeature = "QuarkModernTextEditorView";

		internal static bool UsesTextEditorView => FeatureSwitchService.IsFeatureEnabled (TextEditorViewFeature) == true;

		protected override async Task<IEnumerable<DocumentControllerDescription>> GetSupportedControllersAsync (FileDescriptor file)
		{
			var list = ImmutableList<DocumentControllerDescription>.Empty;
			if (UsesTextEditorView)
				return list;
			var desktopService = await ServiceProvider.GetService<DesktopService> ();
			if (!file.FilePath.IsNullOrEmpty && !await desktopService.GetFileIsTextAsync (file.FilePath, file.MimeType))
				return list;
			if (!string.IsNullOrEmpty (file.MimeType) && !desktopService.GetMimeTypeIsText (file.MimeType))
				return list;
			return list.Add (new DocumentControllerDescription {
				Name = GettextCatalog.GetString ("Source Code Editor"),
				Role = DocumentControllerRole.Source,
				CanUseAsDefault = true,
			});
		}

		public override Task<DocumentController> CreateController (FileDescriptor file, DocumentControllerDescription controllerDescription)
			=> Task.FromResult<DocumentController> (new ModernTextEditorController ());
	}

	sealed class ModernTextEditorController : FileDocumentController
	{
		CodeEditor editor;

		protected override Type FileModelType => typeof (TextBufferFileModel);

		public CodeEditor Editor => editor;

		TextBufferFileModel TextModel => Model as TextBufferFileModel;

		protected override async Task<Control> OnGetViewControlAsync (CancellationToken token, DocumentViewContent view)
		{
			if (editor == null) {
				await Model.Load ();
				editor = new CodeEditor (TextModel.TextBuffer, FilePath, Owner);
				editor.SymbolPathChanged += (sender, args) => Shell.ModernWorkbench.Instance?.Documents?.UpdateBreadcrumb ();
				TextModel.TextBufferInstanceChanged += OnTextBufferInstanceChanged;
				TabPageLabel = GettextCatalog.GetString ("Source");
				NotifyContentChanged ();
			}
			return editor.ToControl ();
		}

		void OnTextBufferInstanceChanged (object sender, EventArgs e) => editor?.SetBuffer (TextModel.TextBuffer);

		protected override void OnFileNameChanged ()
		{
			base.OnFileNameChanged ();
			editor?.SetFileName (FilePath, Owner);
		}

		protected override object OnGetContent (Type type)
		{
			if (type.IsAssignableFrom (typeof (CodeEditor)) && editor != null)
				return editor;
			if (type == typeof (ITextBuffer) && TextModel != null)
				return TextModel.TextBuffer;
			return base.OnGetContent (type);
		}

		protected override void OnDispose ()
		{
			if (TextModel != null)
				TextModel.TextBufferInstanceChanged -= OnTextBufferInstanceChanged;
			editor?.Dispose ();
			editor = null;
			base.OnDispose ();
		}
	}
}
