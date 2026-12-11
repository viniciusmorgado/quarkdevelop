//
// ModernProgressMonitorManager.cs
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

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MonoDevelop.Components.Docking;
using MonoDevelop.Core;
using MonoDevelop.Core.Execution;
using MonoDevelop.Core.ProgressMonitoring;
using MonoDevelop.Ide;
using MonoDevelop.Ide.FindInFiles;
using MonoDevelop.Ide.Gui;
using Quark.Modern.Pads;

namespace Quark.Modern.Hosting
{
	sealed class ModernProgressMonitorManager : IdeProgressMonitorManager
	{
		public const string BuildOutputId = "MonoDevelop.Ide.BuildOutput";
		public const string ApplicationOutputId = "MonoDevelop.Ide.ApplicationOutput";
		const string ToolOutputId = "MonoDevelop.Ide.ToolOutput";

		readonly List<Pad> outputPads = new List<Pad> ();
		readonly ApplicationConsoleFactory consoleFactory = new ApplicationConsoleFactory ();

		protected override Task OnInitialize (ServiceProvider serviceProvider) => Task.CompletedTask;

		protected override ProgressMonitor OnGetBuildProgressMonitor () => GetBuildMonitor (GettextCatalog.GetString ("Building..."));

		protected override ProgressMonitor OnGetCleanProgressMonitor () => GetBuildMonitor (GettextCatalog.GetString ("Cleaning..."));

		protected override ProgressMonitor OnGetRebuildProgressMonitor () => GetBuildMonitor (GettextCatalog.GetString ("Rebuilding..."));

		ProgressMonitor GetBuildMonitor (string statusText)
		{
			return MainThread.Run (() => {
				var pad = CreateMonitorPad (BuildOutputId, GettextCatalog.GetString ("Build Output"), "md-output-icon", false, true, true);
				var output = ((OutputPad)pad.Content).BeginProgress (statusText);
				var monitor = new AggregatedProgressMonitor (output);
				monitor.AddFollowerMonitor (GetStatusProgressMonitor (statusText, Stock.StatusBuild, false, true, false, pad, true));
				return (ProgressMonitor)monitor;
			});
		}

		protected override OutputProgressMonitor OnGetRunProgressMonitor (string titleSuffix)
			=> GetOutputProgressMonitor (ApplicationOutputId, GettextCatalog.GetString ("Application Output"), Stock.PadExecute, true, true, titleSuffix);

		protected override OutputProgressMonitor OnGetToolOutputProgressMonitor (bool bringToFront, CancellationTokenSource cs = null)
			=> GetOutputProgressMonitor (ToolOutputId, GettextCatalog.GetString ("Tool Output"), Stock.PadExecute, bringToFront, true);

		protected override ProgressMonitor OnGetLoadProgressMonitor (bool lockGui)
			=> GetStatusProgressMonitor (GettextCatalog.GetString ("Loading..."), Stock.StatusSolutionOperation, true, false, lockGui);

		protected override ProgressMonitor OnGetProjectLoadProgressMonitor (bool lockGui) => GetLoadProgressMonitor (lockGui);

		protected override ProgressMonitor OnGetSaveProgressMonitor (bool lockGui)
			=> GetStatusProgressMonitor (GettextCatalog.GetString ("Saving..."), Stock.StatusSolutionOperation, true, false, lockGui);

		protected override OperationConsole OnCreateConsole (bool closeOnDispose, CancellationToken cancellationToken)
			=> GetOutputProgressMonitor (ApplicationOutputId, GettextCatalog.GetString ("Application Output"), Stock.MessageLog, true, true).Console;

		protected override ProgressMonitor OnGetStatusProgressMonitor (string title, IconId icon, bool showErrorDialogs, bool showTaskTitle, bool lockGui, Pad statusSourcePad, bool showCancelButton)
			=> MainThread.Run (() => (ProgressMonitor)new StatusProgressMonitor (title, icon, showErrorDialogs, showTaskTitle, lockGui, statusSourcePad, showCancelButton));

		protected override ProgressMonitor OnGetBackgroundProgressMonitor (string title, IconId icon)
			=> MainThread.Run (() => (ProgressMonitor)new BackgroundProgressMonitor (title, icon));

		protected override OutputProgressMonitor OnGetOutputProgressMonitor (string id, string title, IconId icon, bool bringToFront, bool allowMonitorReuse, string titleSuffix, bool visible)
		{
			return MainThread.Run (() => {
				if (!string.IsNullOrEmpty (titleSuffix))
					title += " - " + titleSuffix;
				var pad = CreateMonitorPad (id, title, icon, bringToFront, allowMonitorReuse, true);
				return (OutputProgressMonitor)((OutputPad)pad.Content).BeginProgress (title);
			});
		}

		protected override OperationConsoleFactory OnGetConsoleFactory () => consoleFactory;

		protected override SearchProgressMonitor OnGetSearchProgressMonitor (bool bringToFront, bool focusPad, CancellationTokenSource cancellationTokenSource)
		{
			return MainThread.Run (() => {
				var pad = SearchPad ();
				if (bringToFront || focusPad)
					pad.BringToFront (focusPad);
				return new SearchProgressMonitor (pad, cancellationTokenSource);
			});
		}

		static Pad SearchPad ()
		{
			var existing = IdeApp.Workbench.Pads.FirstOrDefault (p => p.Content is SearchResultsPad);
			if (existing != null) {
				existing.Visible = true;
				return existing;
			}
			var pad = IdeApp.Workbench.ShowPad (new SearchResultsPad (), SearchResultsPad.PadId, GettextCatalog.GetString ("Search Results"), "Bottom", DockItemStatus.Dockable, Stock.FindIcon);
			pad.Sticky = true;
			return pad;
		}

		public override Pad GetPadForMonitor (ProgressMonitor monitor)
		{
			if (!Runtime.IsMainThread)
				return MainThread.Run (() => GetPadForMonitor (monitor));
			return outputPads.FirstOrDefault (p => ((OutputPad)p.Content).CurrentMonitor == monitor);
		}

		internal static OutputPad FindReusablePad (IEnumerable<OutputPad> pads, string id, string title, bool allowMonitorReuse)
		{
			if (!allowMonitorReuse)
				return null;
			var candidates = pads.Where (pad => pad.TypeTag == id).ToList ();
			return candidates.FirstOrDefault (pad => pad.Title == title) ?? candidates.FirstOrDefault (pad => pad.AllowReuse);
		}

		internal override Pad CreateMonitorPad (string id, string title, string icon, bool bringToFront, bool allowMonitorReuse, bool show)
		{
			Runtime.AssertMainThread ();
			id ??= title;
			icon ??= Stock.OutputIcon;
			var instance = -1;
			lock (outputPads) {
				var contents = outputPads.Select (pad => (OutputPad)pad.Content).ToList ();
				var reusable = FindReusablePad (contents, id, title, allowMonitorReuse);
				if (reusable != null) {
					var candidate = outputPads[contents.IndexOf (reusable)];
					reusable.Title = title;
					if (reusable.Window != null)
						reusable.Window.Title = Label (title, reusable.InstanceNum);
					if (bringToFront)
						candidate.BringToFront ();
					return candidate;
				}
				foreach (var content in contents.Where (content => content.TypeTag == id))
					instance = System.Math.Max (instance, content.InstanceNum);
			}
			instance++;
			var outputPad = new OutputPad (id, title, instance);
			var padId = "OutputPad-" + id + "-" + instance;
			var label = Label (title, instance);
			var pad = show
				? IdeApp.Workbench.ShowPad (outputPad, padId, label, "Bottom", DockItemStatus.Dockable, icon)
				: IdeApp.Workbench.AddPad (outputPad, padId, label, "Bottom", DockItemStatus.Dockable, icon);
			outputPad.StatusSourcePad = pad;
			pad.Sticky = true;
			lock (outputPads)
				outputPads.Add (pad);
			if (bringToFront)
				pad.BringToFront ();
			return pad;
		}

		static string Label (string title, int instance) => instance > 0 ? $"{title} ({instance + 1})" : title;

		sealed class ApplicationConsoleFactory : OperationConsoleFactory
		{
			protected override OperationConsole OnCreateConsole (CreateConsoleOptions options)
				=> IdeApp.Workbench.ProgressMonitors.GetOutputProgressMonitor (ApplicationOutputId, GettextCatalog.GetString ("Application Output"), Stock.MessageLog, options.BringToFront, true, titleSuffix: options.Title).Console;
		}
	}
}
