//
// ModernDialogHost.cs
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
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using MonoDevelop.Components;
using MonoDevelop.Components.Extensions;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Gui;
using MonoDevelop.Ide.Presentation;
using Quark.Modern.Shell;

namespace Quark.Modern.Hosting
{
	sealed class ModernDialogHost : IDialogHost
	{
		public static readonly ModernDialogHost Instance = new ModernDialogHost ();

		public int RunCustomDialog (Dialog dialog, MonoDevelop.Components.Window parent) => ShowCustomDialog (dialog, parent);

		public int ShowCustomDialog (Dialog dialog, MonoDevelop.Components.Window parent)
		{
			if (dialog?.nativeWidget is not Avalonia.Controls.Window window) {
				Unavailable.Notify (GettextCatalog.GetString ("This dialog"));
				return -6;
			}
			return ModernWindows.RunModal (window, parent.ToAvaloniaWindow ());
		}

		public void PlaceDialog (MonoDevelop.Components.Window child, MonoDevelop.Components.Window parent)
		{
			if (child.ToAvaloniaWindow () is Avalonia.Controls.Window window)
				window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
		}

		public IDialogHandler<T> GetDefaultHandler<T> () where T : PlatformDialogData
		{
			if (typeof (T) == typeof (AlertDialogData))
				return (IDialogHandler<T>)(object)new AlertHandler ();
			if (typeof (T) == typeof (TextQuestionDialogData))
				return (IDialogHandler<T>)(object)new TextQuestionHandler ();
			if (typeof (SelectFileDialogData).IsAssignableFrom (typeof (T)))
				return (IDialogHandler<T>)Activator.CreateInstance (typeof (FileDialogHandler<>).MakeGenericType (typeof (T)));
			throw new NotSupportedException ($"No Modern dialog for {typeof (T).Name}.");
		}

		public void RunAddinManager () => Unavailable.Notify (GettextCatalog.GetString ("The extension manager"));

		public ProgressMonitor CreateMessageDialogProgressMonitor (bool showProgress, bool allowCancel, bool showDetails, bool hideWhenDone, MonoDevelop.Components.Window parent)
		{
			return new StatusProgressMonitor (GettextCatalog.GetString ("Working..."), Stock.StatusWorking, true, true, false, null, allowCancel);
		}

		public void ShowMessagesDialog (IEnumerable<string> errors, IEnumerable<string> warnings, MonoDevelop.Components.Window parent)
		{
			var text = string.Join (Environment.NewLine, (errors ?? Enumerable.Empty<string> ()).Concat (warnings ?? Enumerable.Empty<string> ()));
			MessageService.ShowError (GettextCatalog.GetString ("The operation reported problems"), text);
		}

		public bool RunWizard (MonoDevelop.Ide.Gui.Wizard.IWizardDialogController controller, Xwt.WindowFrame parent)
		{
			Unavailable.Notify (GettextCatalog.GetString ("This wizard"));
			return false;
		}

		public IProjectOperationsPresenter ProjectOperations { get; } = new ModernProjectOperations ();

		public IExecutionModePresenter ExecutionModes { get; } = new ModernExecutionModes ();

		public IFindInFilesPresenter FindInFiles { get; } = new ModernFindInFiles ();

		public IOptionsPresenter Options { get; } = new Options.ModernOptionsPresenter ();
	}

	sealed class AlertHandler : IDialogHandler<AlertDialogData>
	{
		public bool Run (AlertDialogData data)
		{
			var dialog = new AlertWindow (data.Message, data.Title);
			ModernWindows.RunModal (dialog, data.TransientFor.ToAvaloniaWindow ());
			if (dialog.Result == null)
				data.SetResultToCancelled ();
			else
				data.ResultButton = dialog.Result;
			data.ApplyToAll = dialog.ApplyToAll;
			return true;
		}
	}

	sealed class TextQuestionHandler : IDialogHandler<TextQuestionDialogData>
	{
		internal static string ScriptedAnswer { get; set; }

		public bool Run (TextQuestionDialogData data)
		{
			if (ScriptedAnswer is { } answer) {
				ScriptedAnswer = null;
				data.Value = answer;
				return true;
			}
			var dialog = new TextQuestionWindow (data.Title, data.Question, data.Caption, data.Value, data.IsPassword);
			ModernWindows.RunModal (dialog, data.TransientFor.ToAvaloniaWindow ());
			if (!dialog.Accepted)
				return false;
			data.Value = dialog.Value;
			return true;
		}
	}

	sealed class FileDialogHandler<T> : IDialogHandler<T> where T : SelectFileDialogData
	{
		public bool Run (T data)
		{
			var top = ModernWindows.ActiveModal ?? ModernWindows.Main;
			if (top == null)
				return false;
			var storage = top.StorageProvider;
			var files = PickModally (storage, data);
			if (files == null || files.Length == 0)
				return false;
			data.SelectedFiles = files;
			if (data is MonoDevelop.Ide.Extensions.OpenFileDialogData open)
				open.CloseCurrentWorkspace = true;
			return true;
		}

		static async Task<FilePath[]> PickAsync (IStorageProvider storage, T data)
		{
			var start = data.CurrentFolder.IsNullOrEmpty ? null : await storage.TryGetFolderFromPathAsync (data.CurrentFolder.FullPath.ToString ());
			switch (data.Action) {
			case FileChooserAction.SelectFolder:
			case FileChooserAction.CreateFolder: {
					var folders = await storage.OpenFolderPickerAsync (new FolderPickerOpenOptions {
						Title = data.Title,
						AllowMultiple = data.SelectMultiple,
						SuggestedStartLocation = start,
					});
					return folders.Select (f => (FilePath)f.TryGetLocalPath ()).Where (p => !p.IsNullOrEmpty).ToArray ();
				}
			case FileChooserAction.Save: {
					var file = await storage.SaveFilePickerAsync (new FilePickerSaveOptions {
						Title = data.Title,
						SuggestedFileName = data.InitialFileName,
						SuggestedStartLocation = start,
						FileTypeChoices = Filters (data),
					});
					var path = file?.TryGetLocalPath ();
					return path == null ? null : new FilePath[] { path };
				}
			default: {
					var files = await storage.OpenFilePickerAsync (new FilePickerOpenOptions {
						Title = data.Title,
						AllowMultiple = data.SelectMultiple,
						SuggestedStartLocation = start,
						FileTypeFilter = Filters (data),
					});
					return files.Select (f => (FilePath)f.TryGetLocalPath ()).Where (p => !p.IsNullOrEmpty).ToArray ();
				}
			}
		}

		static List<FilePickerFileType> Filters (T data)
		{
			var result = new List<FilePickerFileType> ();
			var filters = data.Filters.ToList ();
			if (data.DefaultFilter != null && filters.Remove (data.DefaultFilter))
				filters.Insert (0, data.DefaultFilter);
			foreach (var filter in filters) {
				if (filter.Patterns == null || filter.Patterns.Count == 0)
					continue;
				result.Add (new FilePickerFileType (filter.Name) { Patterns = filter.Patterns.ToList () });
			}
			return result.Count == 0 ? null : result;
		}

		static FilePath[] PickModally (IStorageProvider storage, T data)
		{
			var frame = new DispatcherFrame ();
			FilePath[] files = null;
			async Task RunAsync ()
			{
				try {
					files = await PickAsync (storage, data);
				} catch (Exception ex) {
					LoggingService.LogError ("The file dialog failed", ex);
				} finally {
					frame.Continue = false;
				}
			}
			var task = RunAsync ();
			if (!task.IsCompleted)
				Dispatcher.UIThread.PushFrame (frame);
			return files;
		}
	}

	static class Unavailable
	{
		public static void Notify (string feature)
		{
			var message = GettextCatalog.GetString ("{0} is not available in Quark Modern yet.", feature);
			LoggingService.LogInfo (message);
			IdeApp.Workbench?.StatusBar?.ShowWarning (message);
		}
	}
}
