// Duplicate-assembly and layer check (risk R9, task T068; ADR 0030). Fails when
//   - an assembly name exists both in main/build/bin and in an add-in directory (main/build/AddIns/**): the add-in
//     engine and the default load context would load two copies;
//   - an assembly under main/build/bin or main/build/AddIns has the name of an assembly of the .NET shared framework
//     (e.g. WindowsBase.dll): the framework copy wins and types are missing.
//   - MonoDevelop.Core.dll or MonoDevelop.Ide.dll references a GTK or Avalonia assembly: the presentations live in
//     Quark.Gtk and Quark.Modern;
//   - Quark.Gtk.dll references Avalonia, or Quark.Modern.dll references GTK or Quark.Gtk;
//   - the neutral part of a split add-in (CSharpBinding.Core, CSharpBinding, Refactoring, DesignerSupport, PackageManagement,
//     DotNetCore, AspNetCore, Debugger) or a debugger engine (NetCoreDbg, VsCodeDebugProtocol) references GTK, an X.Gtk
//     assembly or Avalonia: its presentation lives in the X.Gtk add-in (ADR 0031, ADR 0032, ADR 0033);
//   - MonoDevelop.Debugger.Modern.dll references GTK or an X.Gtk assembly (ADR 0032).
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

string[] gtkAssemblies = ["GtkSharp", "GdkSharp", "GLibSharp", "PangoSharp", "CairoSharp", "AtkSharp", "GioSharp", "Xwt.Gtk3", "Mono.Addins.GuiGtk3", "Quark.Gtk"];
static bool IsAvalonia (string name) => name == "Avalonia" || name.StartsWith ("Avalonia.", StringComparison.Ordinal) || name == "AvaloniaEdit" || name == "Quark.Modern";
static bool IsGtk (string name, string[] gtk) => gtk.Contains (name) || name.EndsWith (".Gtk", StringComparison.Ordinal);
(string Path, Func<string, bool> Forbidden, string Rule)[] layers = [
	("bin/MonoDevelop.Core.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "Core has no presentation (ADR 0030, ADR 0031)"),
	("bin/MonoDevelop.Ide.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "Ide has no presentation (ADR 0030, ADR 0031)"),
	("bin/Quark.Gtk.dll", IsAvalonia, "the GTK presentation does not use Avalonia (ADR 0031)"),
	("bin/Quark.Modern.dll", name => IsGtk (name, gtkAssemblies), "the Modern presentation does not use GTK (ADR 0031)"),
	("AddIns/MonoDevelop.CSharpBinding.Core/MonoDevelop.CSharpBinding.Core.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0031)"),
	("AddIns/MonoDevelop.DesignerSupport/MonoDevelop.DesignerSupport.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0031)"),
	("AddIns/MonoDevelop.PackageManagement/MonoDevelop.PackageManagement.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0031)"),
	("AddIns/MonoDevelop.DotNetCore/MonoDevelop.DotNetCore.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0031)"),
	("AddIns/MonoDevelop.AspNetCore/MonoDevelop.AspNetCore.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0031)"),
	("AddIns/MonoDevelop.Debugger/MonoDevelop.Debugger.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0032)"),
	("AddIns/MonoDevelop.Refactoring/MonoDevelop.Refactoring.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0033)"),
	("AddIns/CSharpBinding/MonoDevelop.CSharpBinding.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "neutral add-in (ADR 0033)"),
	("AddIns/MonoDevelop.Debugger.NetCoreDbg/MonoDevelop.Debugger.NetCoreDbg.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "debugger engine (ADR 0032)"),
	("AddIns/MonoDevelop.Debugger.VsCodeDebugProtocol/MonoDevelop.Debugger.VsCodeDebugProtocol.dll", name => IsGtk (name, gtkAssemblies) || IsAvalonia (name), "debugger engine (ADR 0032)"),
	("AddIns/MonoDevelop.Debugger/MonoDevelop.Debugger.Modern.dll", name => IsGtk (name, gtkAssemblies), "the Modern debugger does not use GTK (ADR 0032)"),
];
foreach (var (layer, forbidden, rule) in layers) {
	var path = Path.Combine (build, layer);
	if (!File.Exists (path))
		Die ($"nothing built: {layer}");
	foreach (var reference in ReferencedAssemblies (path).Where (forbidden)) {
		Console.Error.WriteLine ($"layer violation: {Path.GetFileName (layer)} references {reference}: {rule}");
		status = 1;
	}
}

if (status == 0)
	Log ($"no duplicate or framework-shadowing assemblies ({inBin.Count} in bin), presentation layers respected ({layers.Length} assemblies)");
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
