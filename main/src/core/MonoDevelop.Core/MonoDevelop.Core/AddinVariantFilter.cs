//
// AddinVariantFilter.cs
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
using Mono.Addins;
using Mono.Addins.Description;

namespace MonoDevelop.Core
{
	sealed record AddinVariantEntry (string Name, string VariantValue, IReadOnlyList<string> Dependencies);

	static class AddinVariantFilter
	{
		const string RecordFileName = "variant-disabled-addins.txt";

		public static HashSet<string> GetExcluded (IReadOnlyList<AddinVariantEntry> addins, string selectedValue)
		{
			var excluded = new HashSet<string> (addins
				.Where (a => !string.IsNullOrEmpty (a.VariantValue) && a.VariantValue != selectedValue)
				.Select (a => a.Name));
			bool changed;
			do {
				changed = false;
				foreach (var addin in addins) {
					if (!excluded.Contains (addin.Name) && addin.Dependencies.Any (excluded.Contains)) {
						excluded.Add (addin.Name);
						changed = true;
					}
				}
			} while (changed);
			return excluded;
		}

		public static void Apply (AddinRegistry registry, string propertyName, string selectedValue, string configDir)
		{
			var addins = registry.GetAddinRoots ().Concat (registry.GetAddins ()).ToList ();
			var entries = addins.Select (a => new AddinVariantEntry (
				Addin.GetIdName (a.Id),
				a.Properties.GetPropertyValue (propertyName),
				Dependencies (a))).ToList ();
			var excluded = GetExcluded (entries, selectedValue);
			var recordFile = Path.Combine (configDir, RecordFileName);
			var previouslyExcluded = File.Exists (recordFile) ? new HashSet<string> (File.ReadAllLines (recordFile)) : new HashSet<string> ();
			for (var i = 0; i < addins.Count; i++) {
				var addin = addins[i];
				var entry = entries[i];
				var exclude = excluded.Contains (entry.Name);
				if (exclude && addin.Enabled) {
					LoggingService.LogInfo ("Disabling add-in {0} for the {1} {2}", addin.Id, propertyName, selectedValue);
					addin.Enabled = false;
				} else if (!exclude && !addin.Enabled && (!string.IsNullOrEmpty (entry.VariantValue) || previouslyExcluded.Contains (entry.Name))) {
					LoggingService.LogInfo ("Enabling add-in {0} for the {1} {2}", addin.Id, propertyName, selectedValue);
					addin.Enabled = true;
				}
			}
			Directory.CreateDirectory (configDir);
			File.WriteAllLines (recordFile, excluded.OrderBy (n => n, StringComparer.Ordinal));
		}

		static IReadOnlyList<string> Dependencies (Addin addin)
		{
			try {
				return addin.Description.MainModule.Dependencies
					.OfType<AddinDependency> ()
					.Select (d => Addin.GetIdName (d.FullAddinId))
					.ToList ();
			} catch (Exception ex) {
				LoggingService.LogError ("Could not read the dependencies of the add-in " + addin.Id, ex);
				return Array.Empty<string> ();
			}
		}
	}
}
