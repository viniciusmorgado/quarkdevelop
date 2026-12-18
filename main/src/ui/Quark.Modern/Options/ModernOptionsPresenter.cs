//
// ModernOptionsPresenter.cs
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

using MonoDevelop.Core;
using MonoDevelop.Ide.Gui.Dialogs;
using MonoDevelop.Ide.Presentation;
using MonoDevelop.Projects.Policies;
using Quark.Modern.Hosting;
using Quark.Modern.Shell;

namespace Quark.Modern.Options
{
	sealed class ModernOptionsPresenter : IOptionsPresenter
	{
		public const string GlobalOptionsPath = "/MonoDevelop/Ide/GlobalOptionsDialog";
		const string DocumentPropertiesKey = "MonoDevelop.TextEditor.Document.Document.DefaultDocumentAggregatorProperties";

		public void ShowPreferences (string panelId)
		{
			using var model = new OptionsDialogModel (GlobalOptionsPath, PropertyService.Get (DocumentPropertiesKey, new Properties ()));
			var dialog = new ModernOptionsDialog (GettextCatalog.GetString ("Preferences"), model);
			if (panelId != null)
				model.SelectPanel (panelId);
			if (ModernWindows.RunModal (dialog, ModernWindows.Main) != ModernOptionsDialog.Accepted)
				return;
			PropertyService.SaveProperties ();
			PolicyService.SavePolicies ();
		}

		public void ShowDefaultPolicies (string panelId)
		{
			Unavailable.Notify (GettextCatalog.GetString ("Default policies"));
		}
	}
}
