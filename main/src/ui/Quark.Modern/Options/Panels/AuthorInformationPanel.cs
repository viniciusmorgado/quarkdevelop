//
// AuthorInformationPanel.cs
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

using Avalonia.Controls;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui.Dialogs;
using Quark.Modern.Hosting;
using static Quark.Modern.Options.Panels.ModernOptionsLayout;

namespace Quark.Modern.Options.Panels
{
	sealed class AuthorInformationPanel : OptionsPanel
	{
		TextBox name;
		TextBox email;
		TextBox copyright;
		TextBox company;
		TextBox trademark;

		public override MonoDevelop.Components.Control CreatePanelWidget ()
		{
			var page = Page ();
			var preferences = Runtime.Preferences;
			page.Children.Add (Field (GettextCatalog.GetString ("Full name:"), name = new TextBox { Text = preferences.AuthorName.Value ?? "" }));
			page.Children.Add (Field (GettextCatalog.GetString ("Email:"), email = new TextBox { Text = preferences.AuthorEmail.Value ?? "" }));
			page.Children.Add (Field (GettextCatalog.GetString ("Copyright:"), copyright = new TextBox { Text = preferences.AuthorCopyright.Value ?? "" }));
			page.Children.Add (Field (GettextCatalog.GetString ("Company:"), company = new TextBox { Text = preferences.AuthorCompany.Value ?? "" }));
			page.Children.Add (Field (GettextCatalog.GetString ("Trademark:"), trademark = new TextBox { Text = preferences.AuthorTrademark.Value ?? "" }));
			return page.ToControl ();
		}

		public override void ApplyChanges ()
		{
			var preferences = Runtime.Preferences;
			preferences.AuthorName.Value = name.Text ?? "";
			preferences.AuthorEmail.Value = email.Text ?? "";
			preferences.AuthorCopyright.Value = copyright.Text ?? "";
			preferences.AuthorCompany.Value = company.Text ?? "";
			preferences.AuthorTrademark.Value = trademark.Text ?? "";
		}
	}
}
