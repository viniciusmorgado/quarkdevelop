//
// CursorEnvironment.cs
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
using System.Runtime.InteropServices;
using System.Text;

namespace Quark.Modern.Hosting
{
	static class CursorEnvironment
	{
		const string DefaultSize = "24";
		const string KdeTheme = "breeze_cursors";
		const string FlatpakHostIcons = "/run/host/share/icons";

		public static void Apply ()
		{
			// The XCURSOR variables are read by X11 and XWayland only; libc.so.6 does not exist on macOS.
			if (!OperatingSystem.IsLinux ())
				return;
			var desktop = Environment.GetEnvironmentVariable ("XDG_CURRENT_DESKTOP");
			var (size, theme) = Resolve (desktop, IsKde (desktop) ? ReadKdeInputSettings () : null);
			SetIfUnset ("XCURSOR_SIZE", size);
			SetIfUnset ("XCURSOR_THEME", theme);
			if (Directory.Exists (FlatpakHostIcons))
				SetIfUnset ("XCURSOR_PATH", string.Join (':', SearchPath ()));
		}

		internal static (string Size, string Theme) Resolve (string desktop, string kdeInputSettings)
		{
			var mouse = MouseSection (kdeInputSettings);
			var size = mouse.GetValueOrDefault ("cursorSize");
			var theme = mouse.GetValueOrDefault ("cursorTheme");
			return (
				int.TryParse (size, out var pixels) && pixels > 0 ? size : DefaultSize,
				string.IsNullOrEmpty (theme) ? (IsKde (desktop) ? KdeTheme : null) : theme);
		}

		static bool IsKde (string desktop) => desktop != null && desktop.Split (':').Contains ("KDE", StringComparer.OrdinalIgnoreCase);

		static Dictionary<string, string> MouseSection (string settings)
		{
			var values = new Dictionary<string, string> (StringComparer.Ordinal);
			if (settings == null)
				return values;
			var inMouse = false;
			foreach (var raw in settings.Split ('\n')) {
				var line = raw.Trim ();
				if (line.StartsWith ('[')) {
					inMouse = line == "[Mouse]";
					continue;
				}
				var equals = line.IndexOf ('=', StringComparison.Ordinal);
				if (inMouse && equals > 0)
					values[line[..equals].Trim ()] = line[(equals + 1)..].Trim ();
			}
			return values;
		}

		static string ReadKdeInputSettings ()
		{
			var home = Environment.GetFolderPath (Environment.SpecialFolder.UserProfile);
			var file = new[] { Path.Combine (home, ".config"), Environment.GetEnvironmentVariable ("XDG_CONFIG_HOME") }
				.Where (directory => !string.IsNullOrEmpty (directory))
				.Select (directory => Path.Combine (directory, "kcminputrc"))
				.FirstOrDefault (File.Exists);
			try {
				return file == null ? null : File.ReadAllText (file);
			} catch (IOException) {
				return null;
			} catch (UnauthorizedAccessException) {
				return null;
			}
		}

		static IEnumerable<string> SearchPath ()
		{
			var home = Environment.GetFolderPath (Environment.SpecialFolder.UserProfile);
			yield return Path.Combine (home, ".local", "share", "icons");
			yield return Path.Combine (home, ".icons");
			yield return "/run/host/user-share/icons";
			yield return FlatpakHostIcons;
			yield return "/usr/share/icons";
			yield return "/usr/share/pixmaps";
		}

		static void SetIfUnset (string name, string value)
		{
			if (value == null || !string.IsNullOrEmpty (Environment.GetEnvironmentVariable (name)))
				return;
			Environment.SetEnvironmentVariable (name, value);
			_ = setenv (Utf8 (name), Utf8 (value), 0);
		}

		static byte[] Utf8 (string text) => Encoding.UTF8.GetBytes (text + "\0");

		[DllImport ("libc.so.6")]
		static extern int setenv (byte[] name, byte[] value, int overwrite);
	}
}
