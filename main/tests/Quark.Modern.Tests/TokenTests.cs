//
// TokenTests.cs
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
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using NUnit.Framework;

namespace Quark.Modern.Tests
{
	[TestFixture]
	public class TokenTests
	{
		static readonly (string Theme, string Key, string Value)[] colors = {
			("Dark", "Color.Surface.Window", "#0B0B10"),
			("Dark", "Color.Surface.Editor", "#101016"),
			("Dark", "Color.Surface.Dock", "#15151C"),
			("Dark", "Color.Surface.Raised", "#1C1C26"),
			("Dark", "Color.Surface.Hover", "#242430"),
			("Dark", "Color.Surface.Pressed", "#2E2E3C"),
			("Dark", "Color.Surface.Popup", "#1E1E29"),
			("Dark", "Color.Surface.CurrentLine", "#181822"),
			("Dark", "Color.Text.Primary", "#E8E8EF"),
			("Dark", "Color.Text.Secondary", "#ABABBA"),
			("Dark", "Color.Text.Tertiary", "#8B8B9D"),
			("Dark", "Color.Text.Disabled", "#5A5A69"),
			("Dark", "Color.Border.Subtle", "#272732"),
			("Dark", "Color.Border.Strong", "#3A3A49"),
			("Dark", "Color.Accent.Base", "#8B6CFF"),
			("Dark", "Color.Accent.Fill", "#7350F2"),
			("Dark", "Color.Accent.FillHover", "#6645E0"),
			("Dark", "Color.Accent.FillPressed", "#5A3BCB"),
			("Dark", "Color.Accent.Selection", "#322A68"),
			("Dark", "Color.Accent.Tint", "#221E45"),
			("Dark", "Color.Accent.Text", "#BDAEFF"),
			("Dark", "Color.State.Success", "#3FCF8E"),
			("Dark", "Color.State.Warning", "#F2B33D"),
			("Dark", "Color.State.Error", "#F26B66"),
			("Dark", "Color.State.Info", "#5AA9FF"),
			("Dark", "Color.Syntax.Keyword", "#6FA8FF"),
			("Dark", "Color.Syntax.Type", "#5ED3C3"),
			("Dark", "Color.Syntax.Method", "#E5C07B"),
			("Dark", "Color.Syntax.String", "#E59C6C"),
			("Dark", "Color.Syntax.Number", "#C9A2FF"),
			("Dark", "Color.Syntax.Comment", "#7C8597"),
			("Dark", "Color.Syntax.Plain", "#D8D8E2"),
			("Dark", "Color.Syntax.Punctuation", "#9A9AAC"),
			("Dark", "Color.Diff.Added", "#293FCF8E"),
			("Dark", "Color.Diff.Removed", "#29F26B66"),
			("Light", "Color.Surface.Window", "#E9E9EF"),
			("Light", "Color.Surface.Editor", "#FFFFFF"),
			("Light", "Color.Surface.Dock", "#F5F5F8"),
			("Light", "Color.Surface.Raised", "#ECECF2"),
			("Light", "Color.Surface.Hover", "#E2E2EA"),
			("Light", "Color.Surface.Pressed", "#D5D5E0"),
			("Light", "Color.Surface.Popup", "#FFFFFF"),
			("Light", "Color.Surface.CurrentLine", "#F3F1FF"),
			("Light", "Color.Text.Primary", "#1A1A23"),
			("Light", "Color.Text.Secondary", "#4A4A5A"),
			("Light", "Color.Text.Tertiary", "#666677"),
			("Light", "Color.Text.Disabled", "#A3A3B1"),
			("Light", "Color.Border.Subtle", "#DADAE3"),
			("Light", "Color.Border.Strong", "#C3C3D0"),
			("Light", "Color.Accent.Base", "#6A4DF0"),
			("Light", "Color.Accent.Fill", "#6246EA"),
			("Light", "Color.Accent.FillHover", "#5438D6"),
			("Light", "Color.Accent.FillPressed", "#472DBD"),
			("Light", "Color.Accent.Selection", "#DDD6FF"),
			("Light", "Color.Accent.Tint", "#ECE8FF"),
			("Light", "Color.Accent.Text", "#5236D6"),
			("Light", "Color.State.Success", "#12824B"),
			("Light", "Color.State.Warning", "#9A5B00"),
			("Light", "Color.State.Error", "#C9302C"),
			("Light", "Color.State.Info", "#1D6FD6"),
			("Light", "Color.Syntax.Keyword", "#1F55D0"),
			("Light", "Color.Syntax.Type", "#0B7A72"),
			("Light", "Color.Syntax.Method", "#7D5700"),
			("Light", "Color.Syntax.String", "#A6431C"),
			("Light", "Color.Syntax.Number", "#7B3FD1"),
			("Light", "Color.Syntax.Comment", "#6B7385"),
			("Light", "Color.Syntax.Plain", "#24242E"),
			("Light", "Color.Syntax.Punctuation", "#5E5E70"),
			("Light", "Color.Diff.Added", "#2412824B"),
			("Light", "Color.Diff.Removed", "#1FC9302C"),
		};

		static readonly (string Key, double Value)[] sizes = {
			("FontSize.WindowTitle", 15),
			("FontSize.UI", 14),
			("FontSize.Small", 13),
			("FontSize.Caption", 12),
			("FontSize.Code", 14),
			("FontSize.CodeSmall", 13),
			("LineHeight.WindowTitle", 20),
			("LineHeight.UI", 20),
			("LineHeight.Small", 18),
			("LineHeight.Caption", 16),
			("LineHeight.Code", 24),
			("LineHeight.CodeSmall", 22),
			("Space.2", 2),
			("Space.4", 4),
			("Space.6", 6),
			("Space.8", 8),
			("Space.10", 10),
			("Space.12", 12),
			("Space.16", 16),
			("Space.24", 24),
			("Height.CodeLine", 24),
			("Height.StatusItem", 24),
			("Height.Row", 26),
			("Height.MenuItem", 28),
			("Height.SmallField", 28),
			("Height.ToolbarControl", 32),
			("Height.TabStrip", 36),
			("Height.TitleBar", 44),
			("Height.Toolbar", 44),
			("IconSize.12", 12),
			("IconSize.14", 14),
			("IconSize.16", 16),
			("IconSize.18", 18),
			("IconStroke", 1.4),
		};

		static readonly string[] themes = { "Dark", "Light" };

		static Task<T> OnUiThreadAsync<T> (Func<T> action) => ModernTestSession.OnUiThreadAsync (action);

		static ResourceDictionary LoadTokens () => (ResourceDictionary)AvaloniaXamlLoader.Load (new Uri ("avares://Quark.Modern/Theme/Tokens.axaml"));

		static ResourceDictionary Theme (ResourceDictionary tokens, string name)
			=> (ResourceDictionary)tokens.ThemeDictionaries[name == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light];

		[Test]
		public async Task ColorsHaveTheValuesOfTheTokenSheetAsync ()
		{
			var actual = await OnUiThreadAsync (() => {
				var tokens = LoadTokens ();
				return colors.Select (color => (color.Theme, color.Key, Theme (tokens, color.Theme)[color.Key] is Color value ? value.ToString () : null)).ToList ();
			});

			Assert.AreEqual (colors.Select (color => (color.Theme, color.Key, Color.Parse (color.Value).ToString ())).ToList (), actual);
		}

		[Test]
		public async Task BothThemesDefineTheSameTokensAsync ()
		{
			var keys = await OnUiThreadAsync (() => {
				var tokens = LoadTokens ();
				return themes.Select (name => Theme (tokens, name).Keys.Cast<object> ().Select (key => key.ToString ()).Order (StringComparer.Ordinal).ToList ()).ToList ();
			});

			Assert.AreEqual (keys[0], keys[1]);
			Assert.AreEqual (colors.Count (color => color.Theme == "Dark") * 2 + 1, keys[0].Count);
		}

		[Test]
		public async Task EveryColorHasABrushOfTheSameColorAsync ()
		{
			var mismatches = await OnUiThreadAsync (() => {
				var tokens = LoadTokens ();
				var result = new List<string> ();
				foreach (var (theme, key, _) in colors) {
					var dictionary = Theme (tokens, theme);
					var brushKey = "Brush." + key["Color.".Length..];
					if (!(dictionary.TryGetValue (brushKey, out var brush) && brush is ISolidColorBrush solid && solid.Color == (Color)dictionary[key]))
						result.Add (theme + " " + brushKey);
				}
				return result;
			});

			Assert.IsEmpty (mismatches);
		}

		[TestCase ("Dark", "0 10 28 0 #8C000000")]
		[TestCase ("Light", "0 10 28 0 #2E1A1A23")]
		public async Task PopupsCastTheShadowOfTheTokenSheetAsync (string theme, string shadow)
		{
			var actual = await OnUiThreadAsync (() => Theme (LoadTokens (), theme)["Shadow.Popup"] is BoxShadows value ? value.ToString () : null);

			Assert.AreEqual (BoxShadows.Parse (shadow).ToString (), actual);
		}

		[Test]
		public async Task SizesHaveTheValuesOfTheTokenSheetAsync ()
		{
			var actual = await OnUiThreadAsync (() => {
				var tokens = LoadTokens ();
				return sizes.Select (size => (size.Key, tokens[size.Key] is double value ? value : double.NaN)).ToList ();
			});

			Assert.AreEqual (sizes.ToList (), actual);
		}
	}
}
