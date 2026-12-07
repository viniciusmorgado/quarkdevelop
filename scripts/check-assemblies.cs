// Duplicate-assembly and layer check (risk R9, task T068; ADR 0030). Fails when
//   - an assembly name exists both in main/build/bin and in an add-in directory (main/build/AddIns/**): the add-in
//     engine and the default load context would load two copies;
//   - an assembly under main/build/bin or main/build/AddIns has the name of an assembly of the .NET shared framework
//     (e.g. WindowsBase.dll): the framework copy wins and types are missing.
//   - MonoDevelop.Core.dll or MonoDevelop.Ide.dll references a GTK assembly (GtkSharp, Xwt.Gtk3, Mono.Addins.GuiGtk3...):
//     the GTK presentation lives in Quark.Gtk.
// Usage: dotnet scripts/check-assemblies.cs

using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

var build = Path.Combine (RepoRoot (), "main", "build");
var bin = Path.Combine (build, "bin");
var addIns = Path.Combine (build, "AddIns");
if (!Directory.Exists (bin))
	Die ($"nothing built: {bin}");

// The shared framework this script runs on: the newest Microsoft.NETCore.App 10, as the IDE's.
var runtimeDirectory = RuntimeEnvironment.GetRuntimeDirectory ();
if (!File.Exists (Path.Combine (runtimeDirectory, "System.Private.CoreLib.dll")))
	Die ("cannot find the Microsoft.NETCore.App runtime");

var status = 0;
var inBin = Directory.GetFiles (bin, "*.dll").Select (Path.GetFileName).ToHashSet ();
var inAddIns = Directory.Exists (addIns) ? Directory.GetFiles (addIns, "*.dll", SearchOption.AllDirectories) : [];
foreach (var file in inAddIns) {
	if (inBin.Contains (Path.GetFileName (file))) {
		Console.Error.WriteLine ($"duplicate: {Path.GetFileName (file)} in bin and {Path.GetRelativePath (build, file)}");
		status = 1;
	}
}
foreach (var file in Directory.GetFiles (bin, "*.dll", SearchOption.AllDirectories).Concat (inAddIns)) {
	if (File.Exists (Path.Combine (runtimeDirectory, Path.GetFileName (file)))) {
		Console.Error.WriteLine ($"shadows the shared framework: {Path.GetRelativePath (build, file)}");
		status = 1;
	}
}

string[] presentationAssemblies = ["GtkSharp", "GdkSharp", "GLibSharp", "PangoSharp", "CairoSharp", "AtkSharp", "GioSharp", "Xwt.Gtk3", "Mono.Addins.GuiGtk3"];
foreach (var layer in new[] { "MonoDevelop.Core.dll", "MonoDevelop.Ide.dll" }) {
	var path = Path.Combine (bin, layer);
	if (!File.Exists (path))
		Die ($"nothing built: {Path.GetRelativePath (build, path)}");
	foreach (var reference in ReferencedAssemblies (path).Intersect (presentationAssemblies)) {
		Console.Error.WriteLine ($"layer violation: {layer} references {reference} (ADR 0030)");
		status = 1;
	}
}

if (status == 0)
	Log ($"no duplicate or framework-shadowing assemblies ({inBin.Count} in bin), no GTK reference in Core or Ide");
return status;

static IEnumerable<string> ReferencedAssemblies (string path)
{
	using var stream = File.OpenRead (path);
	using var peReader = new PEReader (stream);
	var metadata = peReader.GetMetadataReader ();
	return metadata.AssemblyReferences.Select (handle => metadata.GetString (metadata.GetAssemblyReference (handle).Name)).ToList ();
}

// The repository root, above scripts/. dotnet gives a file-based app the directory of its file; [CallerFilePath] would be
// /_/... when the script is compiled with ContinuousIntegrationBuild=true (package-flatpak.cs sets it for build.cs).
static string RepoRoot () => Path.GetFullPath (Path.Combine (AppContext.GetData ("EntryPointFileDirectoryPath") as string
	?? throw new InvalidOperationException ("run the script as a file-based app: dotnet scripts/<name>.cs"), ".."));

static void Log (string message) => Console.Error.WriteLine ($"\u001b[1;34m==>\u001b[0m {message}");

[DoesNotReturn]
static void Die (string message)
{
	Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {message}");
	Environment.Exit (1);
}
