//
// IWorkbenchShell.cs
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
using System.Threading.Tasks;
using MonoDevelop.Core;
using MonoDevelop.Ide.Codons;
using MonoDevelop.Ide.Gui.Shell;

namespace MonoDevelop.Ide.Gui
{
	interface IWorkbenchShell : IShell, IPadHost
	{
		event EventHandler WorkbenchTabsChanged;

		bool Visible { get; set; }
		bool HasToplevelFocus { get; }
		bool HasAnyToplevelFocus { get; }
		bool FullScreen { get; set; }
		IList<string> Layouts { get; }
		string CurrentLayout { get; set; }
		ICustomXmlSerializer Memento { get; set; }
		StatusBar StatusBar { get; }
		List<PadCodon> PadContentCollection { get; }
		MonoDevelop.Components.Window ToplevelWindow { get; }

		void InitializeWorkspace ();
		void InitializeLayout ();
		void Realize ();
		void Hide ();
		void Deiconify ();
		void Close ();
		void GrabDesktopFocus ();
		bool ConfirmCloseDirtyFiles ();
		void DeleteLayout (string name);
		void ToggleFullViewMode ();
		void ShowPad (PadCodon content);
		void AddPad (PadCodon content);
		void ShowCommandBar (string barId);
		void HideCommandBar (string barId);
		void ReorderTab (int oldPlacement, int newPlacement);
		void LockActiveWindowChangeEvent ();
		void UnlockActiveWindowChangeEvent ();
		void StoreUserPreferences (Workbench workbench, UserPreferencesEventArgs args);
		Task LoadUserPreferences (Workbench workbench, UserPreferencesEventArgs args);
	}
}
