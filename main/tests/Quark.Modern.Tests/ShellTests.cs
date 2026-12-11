//
// ShellTests.cs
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
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Tasks;
using MonoDevelop.Projects;
using NUnit.Framework;
using Quark.Modern.Hosting;
using Quark.Modern.Pads;
using Quark.Modern.Shell;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class ShellTests
	{
		static List<T> Find<T> (ILogical root) => root.GetLogicalDescendants ().OfType<T> ().ToList ();

		static string Texts (ILogical root) => string.Join (" | ", Find<TextBlock> (root).Select (block => block.Text).Where (text => !string.IsNullOrEmpty (text)));

		static async Task SettleAsync ()
		{
			for (var i = 0; i < 5; i++)
				await Task.Delay (20);
		}

		[TestCase ("save", false)]
		[TestCase ("run", true)]
		[TestCase ("stop", true)]
		[TestCase ("folder-open", false)]
		[TestCase ("no-such-icon", false)]
		public async Task IconsArePathsOfTheRequestedSizeAsync (string name, bool filled)
		{
			var icon = await ModernTestSession.OnUiThreadAsync (() => {
				var path = (Path)Icons.Create (name, 20, "Accent.Base");
				return (path.Width, path.Height, HasData: path.Data != null, path.StrokeThickness, Filled: path.IsSet (Shape.FillProperty));
			});

			Assert.AreEqual ((20.0, 20.0), (icon.Width, icon.Height));
			Assert.IsTrue (icon.HasData);
			Assert.AreEqual (1.4, icon.StrokeThickness, 0.001);
			Assert.AreEqual (filled, icon.Filled);
		}

		[TestCase ("Program.cs", "C#")]
		[TestCase ("Script.fsx", "F#")]
		[TestCase ("App.axaml", "Path")]
		[TestCase ("Hello.csproj", "Path")]
		[TestCase ("Hello.sln", "Path")]
		[TestCase ("notes.txt", "Path")]
		[TestCase (null, "Path")]
		public async Task FilesGetTheIconOfTheirKindAsync (string fileName, string kind)
		{
			var icon = await ModernTestSession.OnUiThreadAsync (() => Icons.ForFile (fileName) switch {
				TextBlock badge => badge.Text,
				var control => control.GetType ().Name,
			});

			Assert.AreEqual (kind, icon);
		}

		[Test]
		public async Task TheLogoIsTheAccentMarkAsync ()
		{
			var logo = await ModernTestSession.OnUiThreadAsync (() => Icons.Logo () is Border { Child: Path, Width: 22 });

			Assert.IsTrue (logo);
		}

		[Test]
		public async Task TheStatusBarStartsReadyAndShowsTheEditorInformationAsync ()
		{
			var states = await ModernTestSession.OnUiThreadAsync (() => {
				var bar = new ModernStatusBar ();
				var initial = (Texts (bar.Root), bar.Position.IsVisible, bar.Encoding.IsVisible);
				bar.SetEditorInfo ("Ln 3, Col 7", "Spaces: 4", "UTF-8", "C#");
				bar.SetConfiguration ("Debug");
				return (Initial: initial, After: string.Join (", ", new[] { bar.Configuration, bar.Position, bar.Indentation, bar.Encoding, bar.Language }.Select (button => button.IsVisible ? button.Content : "-")));
			});

			Assert.AreEqual ("Ready", states.Initial.Item1);
			Assert.IsFalse (states.Initial.Item2);
			Assert.IsFalse (states.Initial.Item3);
			Assert.AreEqual ("Debug, Ln 3, Col 7, Spaces: 4, UTF-8, C#", states.After);
		}

		[Test]
		public async Task TheStatusBarShowsMessagesErrorsAndWarningsAsync ()
		{
			var texts = await ModernTestSession.OnUiThreadAsync (() => {
				var bar = new ModernStatusBar ();
				var result = new List<string> ();
				bar.ShowMessage ("Build <b>succeeded</b> &amp; done", true);
				result.Add (Texts (bar.Root));
				bar.ShowError ("Build failed\nwith 1 error");
				result.Add (Texts (bar.Root) + " icon=" + Find<Path> (bar.Root).Count);
				bar.ShowWarning ("Careful");
				result.Add (Texts (bar.Root));
				bar.ShowReady ();
				result.Add (Texts (bar.Root));
				bar.MainContext.ShowMessage ("From the main context");
				result.Add (Texts (bar.Root));
				return result;
			});

			Assert.AreEqual ("Build succeeded & done | Ready", texts[0]);
			Assert.AreEqual ("Build failed with 1 error | Ready icon=1", texts[1]);
			Assert.AreEqual ("Careful | Ready", texts[2]);
			Assert.AreEqual ("Ready", texts[3]);
			Assert.AreEqual ("From the main context | Ready", texts[4]);
		}

		[Test]
		public async Task TheStatusBarShowsProgressWhileWorkingAsync ()
		{
			var steps = await ModernTestSession.OnUiThreadAsync (() => {
				var bar = new ModernStatusBar ();
				var progress = Find<ProgressBar> (bar.Root).Single ();
				var result = new List<string> ();
				bar.BeginProgress ("Building…");
				result.Add ($"{Texts (bar.Root)} visible={progress.IsVisible} indeterminate={progress.IsIndeterminate}");
				bar.SetProgressFraction (1.5);
				result.Add ($"value={progress.Value} indeterminate={progress.IsIndeterminate}");
				bar.Pulse ();
				result.Add ($"indeterminate={progress.IsIndeterminate}");
				bar.EndProgress ();
				result.Add ($"{Texts (bar.Root)} visible={progress.IsVisible}");
				bar.BeginProgress ("");
				result.Add (Texts (bar.Root));
				return result;
			});

			Assert.AreEqual ("Building visible=True indeterminate=True", steps[0]);
			Assert.AreEqual ("value=1 indeterminate=False", steps[1]);
			Assert.AreEqual ("indeterminate=True", steps[2]);
			Assert.AreEqual ("Ready visible=False", steps[3]);
			Assert.AreEqual ("Working", steps[4]);
		}

		[TestCase ("gtk-ok", true, "OK")]
		[TestCase ("gtk-save-as", true, "Save As")]
		[TestCase ("gtk-media-play", true, "media-play")]
		[TestCase ("Close _without Saving", false, "Close without Saving")]
		[TestCase ("Save __As", false, "Save _As")]
		public void AlertButtonsShowTheirLabelWithoutMnemonics (string label, bool stock, string expected)
		{
			Assert.AreEqual (expected, ModernDialog.ButtonLabel (new AlertButton (label, stock)));
		}

		[Test]
		public async Task AnAlertReturnsTheButtonThatWasClickedWithItsOptionsAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var message = new QuestionMessage ("Save <b>changes</b>?", "Your changes will be lost.") { UseMarkup = true, AllowApplyToAll = true, Icon = "md-question" };
				message.Buttons.Add (AlertButton.Cancel);
				message.Buttons.Add (AlertButton.Save);
				message.AddOption ("remember", "Remember my choice", false);
				var window = new AlertWindow (message, "Unsaved changes");
				window.Show ();
				var texts = Texts (window);
				foreach (var check in Find<CheckBox> (window))
					check.IsChecked = true;
				var save = Find<Button> (window).Single (button => Equals (button.Content, "Save"));
				save.RaiseEvent (new RoutedEventArgs (Button.ClickEvent));
				return (texts, window.Result, window.ApplyToAll, Remember: message.GetOptionValue ("remember"), window.Tag);
			});

			Assert.That (result.texts, Does.StartWith ("Unsaved changes | Cancel | Save | Save changes? | Your changes will be lost."));
			Assert.AreSame (AlertButton.Save, result.Result);
			Assert.IsTrue (result.ApplyToAll);
			Assert.IsTrue (result.Remember);
			Assert.AreEqual (1, result.Tag);
		}

		[Test]
		public async Task EscapeCancelsAnAlertAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var message = new GenericMessage ("Something failed") { Icon = "md-error" };
				var window = new AlertWindow (message, null);
				window.Show ();
				var buttons = Find<Button> (window).Select (button => button.Content as string).Where (label => label != null).ToList ();
				window.RaiseEvent (new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
				return (window.Title, Buttons: string.Join (", ", buttons), window.Result, window.Tag);
			});

			Assert.AreEqual (ProductName.Display, result.Title);
			Assert.AreEqual ("OK", result.Buttons);
			Assert.IsNull (result.Result);
			Assert.AreEqual (0, result.Tag);
		}

		[Test]
		public async Task ATextQuestionAcceptsWithEnterAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var window = new TextQuestionWindow ("Rename", "New name:", "Letters only", "Program", false);
				window.Show ();
				var box = Find<TextBox> (window).Single ();
				box.Text = "Main";
				window.RaiseEvent (new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = box });
				return (window.Accepted, window.Value, Texts (window));
			});

			Assert.IsTrue (result.Accepted);
			Assert.AreEqual ("Main", result.Value);
			Assert.AreEqual ("Rename | Cancel | OK | New name: | Letters only", result.Item3);
		}

		[Test]
		public async Task APasswordQuestionHidesItsTextAndCanBeCancelledAsync ()
		{
			var result = await ModernTestSession.OnUiThreadAsync (() => {
				var window = new TextQuestionWindow ("Sign in", null, null, null, true);
				window.Show ();
				var box = Find<TextBox> (window).Single ();
				Find<Button> (window).Single (button => Equals (button.Content, "Cancel")).RaiseEvent (new RoutedEventArgs (Button.ClickEvent));
				return (box.PasswordChar, window.Accepted, window.Value);
			});

			Assert.AreEqual ('•', result.PasswordChar);
			Assert.IsFalse (result.Accepted);
			Assert.AreEqual ("", result.Value);
		}

		[Test]
		public async Task TheErrorListFiltersAndSortsTheTasksAsync ()
		{
			var steps = await ModernTestSession.AwaitOnUiThreadAsync (async () => {
				RuntimeHelpers.RunClassConstructor (typeof (IdeServices).TypeHandle);
				await Runtime.GetService<TaskService> ();
				var store = IdeServices.TaskService.Errors;
				var pad = new ErrorListPad ();
				var root = pad.Control.ToAvalonia ();
				var window = new Window { Content = root, Width = 1200, Height = 400 };
				window.Show ();
				var warning = new TaskListEntry (new BuildError ("/src/b.cs", 9, 1, "CS0168", "Unused variable") { IsWarning = true });
				var error = new TaskListEntry (new BuildError ("/src/b.cs", 3, 5, "CS0029", "Cannot convert"));
				var earlier = new TaskListEntry (new BuildError ("/src/a.cs", 12, 2, "CS1002", "Missing semicolon"));
				var message = new TaskListEntry ("/src/c.cs", "Consider simplifying", 1, 1, TaskSeverity.Information);
				var result = new List<string> ();
				string Visible () => string.Join (", ", pad.VisibleEntries.Select (entry => string.IsNullOrEmpty (entry.Code) ? entry.Description : entry.Code));
				try {
					store.AddRange (new[] { warning, error, earlier, message });
					await SettleAsync ();
					window.UpdateLayout ();
					result.Add (Visible () + " errors=" + pad.ErrorCount);
					var cells = root.GetVisualDescendants ().OfType<TextBlock> ().Select (block => block.Text).ToList ();
					result.Add (cells.Contains ("Cannot convert") && cells.Contains ("CS0029") && cells.Contains ("Ln 3") ? "row" : string.Join (" | ", cells));
					var filters = Find<ToggleButton> (root);
					filters[1].IsChecked = false;
					await SettleAsync ();
					result.Add (Visible ());
					var search = Find<TextBox> (root).Single ();
					search.Text = "semicolon";
					await SettleAsync ();
					result.Add (Visible ());
					pad.SelectTaskListEntry (warning);
					result.Add (Visible () + " search=" + search.Text + " warnings=" + filters[1].IsChecked);
					store.Remove (earlier);
					await SettleAsync ();
					result.Add (Visible () + " errors=" + pad.ErrorCount);
				} finally {
					store.Clear ();
					pad.Dispose ();
					window.Close ();
				}
				return result;
			});

			Assert.AreEqual ("CS1002, CS0029, CS0168, Consider simplifying errors=2", steps[0]);
			Assert.AreEqual ("row", steps[1]);
			Assert.AreEqual ("CS1002, CS0029, Consider simplifying", steps[2]);
			Assert.AreEqual ("CS1002", steps[3]);
			Assert.AreEqual ("CS1002, CS0029, CS0168, Consider simplifying search= warnings=True", steps[4]);
			Assert.AreEqual ("CS0029, CS0168, Consider simplifying errors=1", steps[5]);
		}
	}
}
