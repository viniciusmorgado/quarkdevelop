// 
// ResultsEditorExtension.cs
//  
// Author:
//       Michael Hutchinson <mhutchinson@novell.com>
// 
// Copyright (c) 2010 Novell, Inc.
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
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Common;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.PooledObjects;
using Microsoft.CodeAnalysis.Text;
using MonoDevelop.AnalysisCore;
using MonoDevelop.AnalysisCore.Gui;
using MonoDevelop.CodeActions;
using MonoDevelop.CodeIssues;
using MonoDevelop.Components;
using Quark.Gtk.Components;
using MonoDevelop.Core;
using MonoDevelop.Core.Text;
using MonoDevelop.Ide.Editor;
using MonoDevelop.Ide.Editor.Extension;
using MonoDevelop.Ide.Editor.Highlighting;
using MonoDevelop.Ide.Gui;
using Quark.Gtk.Gui;


namespace MonoDevelop.AnalysisCore.Gui
{
	[Obsolete ("Old editor")]
	class AnalysisDocument
	{
		public Ide.Editor.TextEditor Editor { get; private set; }
		public DocumentLocation CaretLocation { get; private set; }
		public DocumentContext DocumentContext { get; private set; }

		public AnalysisDocument (Ide.Editor.TextEditor editor, DocumentContext documentContext)
		{
			this.Editor = editor;
			this.CaretLocation = editor.CaretLocation;
			this.DocumentContext = documentContext;
		}
	}

	[Obsolete ("Old editor")]
	public class ResultsEditorExtension : TextEditorExtension, IQuickTaskProvider
	{
		bool disposed;
		// Roslyn 4+ has no push-based IDiagnosticService: the diagnostics of the document are pulled from the
		// workspace's IDiagnosticAnalyzerService after each parse (host analyzers added by the provider service).
		MonoDevelopWorkspaceDiagnosticAnalyzerProviderService analyzerProvider = Ide.Composition.CompositionManager.Instance.GetExportedValue<MonoDevelopWorkspaceDiagnosticAnalyzerProviderService> ();
		static readonly object resultsId = new object ();
		
		protected override void Initialize ()
		{
			base.Initialize ();
			if (Editor.Options is DefaultSourceEditorOptions options)
				options.Changed += Options_Changed;
			AnalysisOptions.AnalysisEnabled.Changed += AnalysisOptionsChanged;
			AnalysisOptionsChanged (null, null);
		}

		void Options_Changed (object sender, EventArgs e)
		{
			if (DocumentContext == null || !enabled)
				return;
			UpdateInitialDiagnostics ();
		}

		void AnalysisOptionsChanged (object sender, EventArgs e)
		{
			Enabled = AnalysisOptions.AnalysisEnabled;
		}
		
		public override void Dispose ()
		{
			if (disposed) 
				return;
			enabled = false;
			if (Editor.Options is DefaultSourceEditorOptions options)
				options.Changed -= Options_Changed;
			DocumentContext.DocumentParsed -= OnDocumentParsed;
			CancelUpdateTimout ();
			AnalysisOptions.AnalysisEnabled.Changed -= AnalysisOptionsChanged;
			RemoveAllMarkers ();
			disposed = true;
			base.Dispose ();
		}

		void RemoveAllMarkers ()
		{
			foreach (var markerQueue in markers) {
				foreach (var marker in markerQueue.Value) {
					Editor.RemoveMarker (marker);
				}
				PutBackCachedList (markerQueue.Value);
			}
			markers.Clear ();
		}
		
		bool enabled;

		public bool Enabled {
			get { return enabled; }
			set {
				if (enabled != value) {
					if (value)
						Enable ();
					else
						Disable ();
				}
			}
		}
		
		void Enable ()
		{
			if (enabled)
				return;
			enabled = true;

			DocumentContext.DocumentParsed += OnDocumentParsed;
			if (DocumentContext.ParsedDocument != null)
				UpdateInitialDiagnostics ();
		}
		
		void Disable ()
		{
			if (!enabled)
				return;
			enabled = false;
			DocumentContext.DocumentParsed -= OnDocumentParsed;
			CancelUpdateTimout ();
			new ResultsUpdater (this, Array.Empty<Result> (), null, CancellationToken.None).Update ();
		}
		
		CancellationTokenSource src = new CancellationTokenSource ();
		object updateLock = new object();

		void UpdateInitialDiagnostics ()
		{
			if (!AnalysisOptions.EnableFancyFeatures)
				return;

			var doc = DocumentContext?.AnalysisDocument;
			if (doc == null || DocumentContext.IsAdHocProject)
				return;

			var ad = new AnalysisDocument (Editor, DocumentContext);
			var ws = DocumentContext.RoslynWorkspace;
			var token = CancelUpdateTimeout (resultsId);

			Task.Run (async () => {
				try {
					await analyzerProvider.EnsureHostAnalyzersAsync (ws).ConfigureAwait (false);
					// The document of the current solution: the host analyzers are part of it.
					var analysisDocument = ws.CurrentSolution.GetDocument (doc.Id);
					var service = ws.Services.GetService<IDiagnosticAnalyzerService> ();
					if (analysisDocument == null || service == null)
						return;
					var diagnostics = await service.GetDiagnosticsForSpanAsync (
						analysisDocument, null, DiagnosticIdFilter.All, null, DiagnosticKind.All, token).ConfigureAwait (false);
					await OnDiagnosticsUpdated (ad, diagnostics, token).ConfigureAwait (false);
				} catch (OperationCanceledException) {
				} catch (Exception e) {
					LoggingService.LogError ("Error while computing the diagnostics of " + doc.FilePath, e);
				}
			});
		}

		void OnDocumentParsed (object sender, EventArgs e)
		{
			if (enabled)
				UpdateInitialDiagnostics ();
		}

		async Task OnDiagnosticsUpdated (AnalysisDocument ad, ImmutableArray<DiagnosticData> diagnostics, CancellationToken token)
		{
			if (!enabled)
				return;

			var doc = DocumentContext.ParsedDocument;
			if (doc == null || DocumentContext.IsAdHocProject)
				return;

			var result = await CodeDiagnosticRunner.Check (ad, token, diagnostics).ConfigureAwait (false);
			if (result is IReadOnlyList<Result> resultList) {
				var updater = new ResultsUpdater (this, resultList, resultsId, token);
				updater.Update ();
			}
		}

		public void CancelUpdateTimout ()
		{
			lock (cancellations) {
				foreach (var cts in cancellations)
					cts.Value.Cancel ();
				cancellations.Clear ();
			}
			
			src?.Cancel ();
			src = new CancellationTokenSource ();
		}

		CancellationToken CancelUpdateTimeout (object id)
		{
			lock (cancellations) {
				if (cancellations.TryGetValue (id, out var cts))
					cts.Cancel ();

				cancellations[id] = cts = new CancellationTokenSource ();
				return cts.Token;
			}
		}

		const int MaxCacheSize = 10;
		readonly Queue<List<IGenericTextSegmentMarker>> listCache = new Queue<List<IGenericTextSegmentMarker>> ();
		readonly object listCacheLock = new object ();

		List<IGenericTextSegmentMarker> GetCachedList ()
		{
			lock (listCacheLock) {
				if (listCache.Count == 0)
					return new List<IGenericTextSegmentMarker> ();
				return listCache.Dequeue () ?? new List<IGenericTextSegmentMarker> ();
			}
		}

		void PutBackCachedList (List<IGenericTextSegmentMarker> list)
		{
			lock (listCacheLock) {
				if (listCache.Count < MaxCacheSize) {
					list.Clear ();
					listCache.Enqueue (list);
				}
			}
		}

		class ResultsUpdater
		{
			readonly ResultsEditorExtension ext;
			readonly CancellationToken cancellationToken;

			//the number of markers at the head of the queue that need tp be removed
			int oldMarkerIndex;
			List<IGenericTextSegmentMarker> oldMarkers;

			int curResult;
			readonly IReadOnlyList<Result> results;

			readonly List<IGenericTextSegmentMarker> newMarkers;
			readonly ImmutableArray<QuickTask>.Builder builder;
			readonly object id;

			public ResultsUpdater (ResultsEditorExtension ext, IReadOnlyList<Result> results, object resultsId, CancellationToken cancellationToken)
			{
				ArgumentNullException.ThrowIfNull (ext);
				ArgumentNullException.ThrowIfNull (results);
				this.ext = ext;
				id = resultsId;
				this.cancellationToken = cancellationToken;

				if (resultsId != null) {
					ext.markers.TryGetValue (id, out oldMarkers);
				}
				
				builder = ImmutableArray<QuickTask>.Empty.ToBuilder ();
				this.results = results;
				newMarkers = ext.GetCachedList ();
			}

			public void Update ()
			{
				if (cancellationToken.IsCancellationRequested)
					return;
				if (newMarkers == null) {
					// should never happen.
					LoggingService.LogError ("Error in ResultsEditorExtension : newMarkers == null.");
					return;
				}
				if (id != null)
					lock (ext.tasks) {
						ext.tasks.Remove (id);
					}
				GLib.Idle.Add (IdleHandler);
			}

			static Cairo.Color GetColor (Ide.Editor.TextEditor editor, Result result)
			{
				switch (result.Level) {
				case DiagnosticSeverity.Hidden:
					return SyntaxHighlightingService.GetColor (DefaultSourceEditorOptions.Instance.GetEditorTheme (), EditorThemeColors.Background).ToCairoColor ();
				case DiagnosticSeverity.Error:
					return SyntaxHighlightingService.GetColor (DefaultSourceEditorOptions.Instance.GetEditorTheme (), EditorThemeColors.UnderlineError).ToCairoColor ();
				case DiagnosticSeverity.Warning:
					return SyntaxHighlightingService.GetColor (DefaultSourceEditorOptions.Instance.GetEditorTheme (), EditorThemeColors.UnderlineWarning).ToCairoColor ();
				case DiagnosticSeverity.Info:
					return SyntaxHighlightingService.GetColor (DefaultSourceEditorOptions.Instance.GetEditorTheme (), EditorThemeColors.UnderlineSuggestion).ToCairoColor ();
				default:
					throw new System.ArgumentOutOfRangeException ();
				}
			}

			static TextSegmentMarkerEffect GetSegmentMarkerEffect (IssueMarker marker)
			{
				if (marker == IssueMarker.GrayOut)
					return TextSegmentMarkerEffect.GrayOut;
				if (marker == IssueMarker.DottedLine)
					return TextSegmentMarkerEffect.DottedLine;
				return TextSegmentMarkerEffect.WavedLine;
			}

			//this runs as a glib idle handler so it can add/remove text editor markers
			//in order to to block the GUI thread, we batch them in UPDATE_COUNT
			bool IdleHandler ()
			{
				try {
					var editor = ext.Editor;
					if (editor == null)
						return false;
					if (id == null) {
						ext.RemoveAllMarkers ();
						lock (ext.tasks)
							ext.tasks.Clear ();
						ext.OnTasksUpdated (EventArgs.Empty);
						return false;
					}

					if (cancellationToken.IsCancellationRequested) {
						FinishUpdateRun ();
						return false;
					}

					//clear the old results out at the same rate we add in the new ones
					if (oldMarkers != null) {
						for (int i = 0; oldMarkerIndex < oldMarkers.Count && i < UPDATE_COUNT; i++) {
							var oldMarker = oldMarkers [oldMarkerIndex++];

							var oldResult = (Result)oldMarker.Tag;
							if (oldResult != null && curResult < results.Count) {
								Result currentResult = results [curResult];
								if (currentResult.Equals (oldResult, oldMarker.Offset)) {
									oldMarker.Tag = currentResult;
									newMarkers.Add (oldMarker);
									if (oldResult.QuickTask != null) {
										currentResult.QuickTask = oldResult.QuickTask;
										builder.Add (currentResult.QuickTask);
									}
									curResult++;
									continue;
								}
							}
							editor.RemoveMarker (oldMarker);
						}
					}

					//add in the new markers
					for (int i = 0; i < UPDATE_COUNT; i++) {
						if (curResult >= results.Count) {
							FinishUpdateRun ();
							return false;
						}
						var currentResult = results [curResult++];
						if (currentResult.InspectionMark != IssueMarker.None) {
							int start = currentResult.Region.Start;
							int end = currentResult.Region.End;
							if (start > end)
								continue;

							// In case a diagnostic has a 0 length span, force it to 1.
							if (start == end)
								end = end + 1;

							var marker = TextMarkerFactory.CreateGenericTextSegmentMarker (editor, GetSegmentMarkerEffect (currentResult.InspectionMark), TextSegment.FromBounds (start, end));
							marker.Tag = currentResult;
							marker.IsVisible = currentResult.Underline;

							if (currentResult.InspectionMark != IssueMarker.GrayOut) {
								marker.Color = GetColor (editor, currentResult).ToHslColor ();
								marker.IsVisible &= currentResult.Level != DiagnosticSeverity.Hidden;
							}
							editor.AddMarker (marker);
							newMarkers.Add (marker);
						}
						builder.Add (currentResult.QuickTask = new QuickTask (currentResult.Message, currentResult.Region.Start, currentResult.Level));
					}
					return true;
				} catch (Exception ex) {
					LoggingService.LogInternalError ("Error while ResutsUpdater.IdleHandler", ex);
					return false;
				}
			}

			void FinishUpdateRun ()
			{
				var editor = ext.Editor;
				// remove remaining old markers
				if (oldMarkers != null) {
					while (oldMarkerIndex < oldMarkers.Count) {
						editor.RemoveMarker (oldMarkers [oldMarkerIndex]);
						oldMarkerIndex++;
					}
					ext.PutBackCachedList (oldMarkers);
					oldMarkers = null;
				}
				ext.markers [id] = newMarkers;
				lock (ext.tasks)
					ext.tasks [id] = builder.ToImmutable ();
				ext.OnTasksUpdated (EventArgs.Empty);
			}
		}

		//all markers known to be in the editor
		// Roslyn groups diagnostics by their provider. In this case, we rely on the id passed in to group markers by their id.
		Dictionary<object, List<IGenericTextSegmentMarker>> markers = new Dictionary<object, List<IGenericTextSegmentMarker>> ();
		Dictionary<object, CancellationTokenSource> cancellations = new Dictionary<object, CancellationTokenSource> ();
		
		const int UPDATE_COUNT = 20;
		
		public IList<Result> GetResultsAtOffset (int offset, CancellationToken token = default (CancellationToken))
		{
//			var location = Editor.Document.OffsetToLocation (offset);
//			var line = Editor.GetLineByOffset (offset);
			
			var list = new List<Result> ();
			foreach (var marker in Editor.GetTextSegmentMarkersAt (offset)) {
				if (token.IsCancellationRequested)
					break;
				var resultMarker = marker as IGenericTextSegmentMarker;
				if (resultMarker != null && resultMarker.Tag is Result)
					list.Add (resultMarker.Tag as Result);
			}
			return list;
		}
		
		public IEnumerable<Result> GetResults ()
		{
			return markers.SelectMany (x => x.Value).Select (m => m.Tag).OfType<Result> ();
		}

		#region IQuickTaskProvider implementation
		readonly Dictionary<object, ImmutableArray<QuickTask>> tasks = new Dictionary<object, ImmutableArray<QuickTask>>();

		public event EventHandler TasksUpdated;

		protected virtual void OnTasksUpdated (EventArgs e)
		{
			EventHandler handler = this.TasksUpdated;
			if (handler != null)
				handler (this, e);
		}

		public ImmutableArray<QuickTask> QuickTasks {
			get {
				Runtime.AssertMainThread ();

				lock (tasks) {
					int capacity = 0;
					foreach (var task in tasks) {
						capacity += task.Value.Length;
					}
					var builder = ImmutableArray.CreateBuilder<QuickTask> (capacity);
					foreach (var task in tasks) {
						builder.AddRange (task.Value);
					}
					return builder.ToImmutable ();
				}
			}
		}
		
		#endregion
	}
}
