//
// ModernEditorComposition.cs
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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using MonoDevelop.Ide.Composition;
using Quark.Modern.Editor;

namespace Quark.Modern.Tests
{
	static class ModernEditorComposition
	{
		static readonly object gate = new object ();
		static bool composed;

		static readonly string[] editorPlatformAssemblies = {
			"Microsoft.VisualStudio.Language.Utilities",
			"Microsoft.VisualStudio.Text.Data.Utilities",
			"Microsoft.VisualStudio.Text.Logic.Utilities",
			"Microsoft.VisualStudio.Text.UI.Utilities",
			"Microsoft.VisualStudio.CoreUtilityImplementation",
			"Microsoft.VisualStudio.Language.Implementation",
			"Microsoft.VisualStudio.Logic.Text.BufferUndoManager.Implementation",
			"Microsoft.VisualStudio.Logic.Text.Classification.Aggregator.Implementation",
			"Microsoft.VisualStudio.Logic.Text.Classification.LookUp.Implementation",
			"Microsoft.VisualStudio.Logic.Text.Find.Implementation",
			"Microsoft.VisualStudio.Logic.Text.Navigation.Implementation",
			"Microsoft.VisualStudio.Logic.Text.Tagging.Aggregator.Implementation",
			"Microsoft.VisualStudio.Text.Differencing.Implementation",
			"Microsoft.VisualStudio.Text.EditorOptions.Implementation",
			"Microsoft.VisualStudio.Text.Implementation.StandaloneUndo",
			"Microsoft.VisualStudio.Text.Model.Implementation",
			"Microsoft.VisualStudio.Text.MultiCaret.Implementation",
			"Microsoft.VisualStudio.Text.Outlining.Implementation",
			"Microsoft.VisualStudio.Text.PatternMatching.Implementation",
			"Microsoft.VisualStudio.UI.Text.Commanding.Implementation",
			"Microsoft.VisualStudio.UI.Text.EditorOperations.Implementation",
			"Microsoft.VisualStudio.UI.Text.EditorPrimitives.Implementation",
			"Microsoft.VisualStudio.Language",
			"Microsoft.VisualStudio.Language.StandardClassification",
			"Microsoft.VisualStudio.Text.Logic",
			"Microsoft.VisualStudio.Text.UI",
		};

		public static void EnsureComposed ()
		{
			lock (gate) {
				if (composed)
					return;
				Compose ();
				composed = true;
			}
		}

		static void Compose ()
		{
			var binDir = Path.GetFullPath (Path.Combine (AppContext.BaseDirectory, "..", "..", "bin"));
			AssemblyLoadContext.Default.Resolving += (context, name) => {
				var path = Path.Combine (binDir, name.Name + ".dll");
				return File.Exists (path) ? context.LoadFromAssemblyPath (path) : null;
			};
			var assemblies = new HashSet<Assembly> (editorPlatformAssemblies.Select (n => Assembly.Load (new AssemblyName (n)))) {
				typeof (CompositionManager).Assembly,
				typeof (ModernTextEditorView).Assembly,
			};
			var cacheDir = Path.Combine (AppContext.BaseDirectory, "mef-cache");
			var caching = new CompositionManager.Caching (assemblies, new CompositionManager.RuntimeCompositionExceptionHandler (), file => Path.Combine (cacheDir, file));
#pragma warning disable VSTHRD002
			var (runtimeComposition, _) = Task.Run (() => CompositionManager.CreateRuntimeCompositionFromDiscovery (caching)).GetAwaiter ().GetResult ();
#pragma warning restore VSTHRD002
			var manager = new CompositionManager ();
			var factory = runtimeComposition.CreateExportProviderFactory ();
			SetProperty (manager, nameof (CompositionManager.RuntimeComposition), runtimeComposition);
			SetProperty (manager, nameof (CompositionManager.ExportProviderFactory), factory);
			SetProperty (manager, nameof (CompositionManager.ExportProvider), factory.CreateExportProvider ());
			typeof (CompositionManager).GetField ("instance", BindingFlags.NonPublic | BindingFlags.Static).SetValue (null, manager);
		}

		static void SetProperty (object target, string name, object value)
			=> target.GetType ().GetProperty (name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue (target, value);
	}
}
