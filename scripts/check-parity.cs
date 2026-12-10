// Parity of the Modern presentation with GTK (docs/modern-parity-roadmap.md). Scans the add-ins of main/build (bin
// and AddIns) with the add-in engine, enables for each presentation the add-ins that AddinVariantFilter enables, and
// compares what each presentation registers:
//   - command: a command declared in /MonoDevelop/Ide/Commands that has a handler: a defaultHandler or widget, a
//     Handler node of /MonoDevelop/Ide/CommandHandlers, or a [CommandHandler] method in an assembly of the add-ins
//     (in a TextEditorExtension, only when the presentation hosts editor extensions);
//   - pad: a pad of /MonoDevelop/Ide/Pads;
//   - options panel: a section or panel with a class in the global, item, default policy and MIME type options;
//   - document controller: a factory of /MonoDevelop/Ide/DocumentControllerFactories or /MonoDevelop/Ide/DisplayBindings,
//     or a class with [ExportDocumentControllerFactory];
//   - run configuration editor: a node of /MonoDevelop/Ide/RunConfigurationEditors;
//   - editor extension: a node of /MonoDevelop/Ide/TextEditorExtensions or /MonoDevelop/Ide/Editor/TooltipProviders,
//     counted only when an assembly of the presentation implements ITextEditorImpl, the editor that runs them;
//   - stub: a line of the Modern sources that tells the user a feature is unavailable (Unavailable.Notify, an
//     Unavailable prompt) or throws NotSupportedException.
// What GTK registers and Modern does not, plus every stub, is missing in Modern. The check counts registrations: a
// command handled by a neutral class counts for both presentations even when its content exists only in GTK.
// Fails on a missing item that is not listed in main/msbuild/Linux/parity-baseline.txt; --update rewrites that list,
// --list prints the missing items.
// Usage: dotnet scripts/check-parity.cs [-- --update] [-- --list]

#:package Mono.Addins@1.4.1
#:package Mono.Addins.CecilReflector@1.4.1

using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Mono.Addins;
using Mono.Addins.Description;

var update = false;
var list = false;
foreach (var argument in args) {
	if (argument == "--update")
		update = true;
	else if (argument == "--list")
		list = true;
	else
		Die ($"unknown argument: {argument}");
}

var root = RepoRoot ();
var baselineFile = Path.Combine (root, "main", "msbuild", "Linux", "parity-baseline.txt");
var build = Path.Combine (root, "main", "build");
var bin = Path.Combine (build, "bin");
var addInsDirectory = Path.Combine (build, "AddIns");
if (!File.Exists (Path.Combine (bin, "MonoDevelop.Ide.dll")))
	Die ($"nothing built: {bin}");

var registryDirectory = Path.Combine (root, "out", "check-parity");
if (Directory.Exists (registryDirectory))
	Directory.Delete (registryDirectory, true);
Directory.CreateDirectory (registryDirectory);

List<Addin> addins;
try {
	var registry = new AddinRegistry (registryDirectory, bin, addInsDirectory);
	registry.Rebuild (new ConsoleProgressStatus (false));
	addins = registry.GetAddinRoots ().Concat (registry.GetAddins ()).GroupBy (a => a.Id).Select (g => g.First ()).ToList ();
} finally {
	Directory.Delete (registryDirectory, true);
}
Log ($"{addins.Count} add-ins in the registry");

var assemblies = addins.ToDictionary (a => a.Id, AssembliesOf);
var metadata = new AssemblyScanner (assemblies.Values.SelectMany (a => a).Distinct ());

var gtk = Collect ("Gtk");
var modern = Collect ("Modern");

var missing = new SortedSet<string> (gtk.Where (g => !modern.Contains (g)), StringComparer.Ordinal);
missing.UnionWith (Stubs ());

var categories = new[] { "command", "pad", "options panel", "document controller", "run configuration editor", "editor extension", "stub" };
Console.WriteLine ($"{"",-26}{"GTK",8}{"Modern",8}{"missing",9}");
foreach (var category in categories) {
	var prefix = category + " ";
	Console.WriteLine ($"{category,-26}{gtk.Count (g => g.StartsWith (prefix, StringComparison.Ordinal)),8}{modern.Count (m => m.StartsWith (prefix, StringComparison.Ordinal)),8}{missing.Count (m => m.StartsWith (prefix, StringComparison.Ordinal)),9}");
}
Console.WriteLine ($"{"total",-26}{gtk.Count,8}{modern.Count,8}{missing.Count,9}");
if (list) {
	foreach (var item in missing)
		Console.WriteLine (item);
}

if (update) {
	File.WriteAllLines (baselineFile, missing);
	Log ($"{missing.Count} missing items written to {Path.GetRelativePath (root, baselineFile)}");
	return 0;
}

var accepted = File.Exists (baselineFile) ? File.ReadAllLines (baselineFile).ToHashSet (StringComparer.Ordinal) : [];
var regressions = missing.Where (m => !accepted.Contains (m)).ToList ();
foreach (var regression in regressions)
	Console.Error.WriteLine ($"missing in Modern: {regression}");
foreach (var done in accepted.Where (a => !missing.Contains (a)))
	Log ($"in Modern now (dotnet scripts/check-parity.cs -- --update removes it from the baseline): {done}");
if (regressions.Count > 0) {
	Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {regressions.Count} items missing in Modern that the baseline does not list");
	return 1;
}
Log ($"Modern misses {missing.Count} items, all listed in the baseline");
return 0;

SortedSet<string> Collect (string presentation)
{
	var excluded = Excluded (presentation);
	var enabled = addins.Where (a => !excluded.Contains (Addin.GetIdName (a.Id))).ToList ();
	var files = enabled.SelectMany (a => assemblies[a.Id]).Distinct ().ToList ();
	var hostsEditorExtensions = files.Any (metadata.ImplementsTextEditorImpl);
	var items = new SortedSet<string> (StringComparer.Ordinal);
	var declared = new HashSet<string> (StringComparer.Ordinal);
	var handled = new HashSet<string> (StringComparer.Ordinal);
	foreach (var addin in enabled) {
		foreach (var module in Modules (addin.Description)) {
			foreach (Extension extension in module.Extensions)
				CollectNodes (extension.Path, extension.ExtensionNodes, items, declared, handled, hostsEditorExtensions);
		}
	}
	foreach (var file in files) {
		handled.UnionWith (metadata.HandledCommands (file));
		if (hostsEditorExtensions)
			handled.UnionWith (metadata.EditorExtensionCommands (file));
		foreach (var id in metadata.DocumentControllerFactories (file))
			items.Add ($"document controller {id}");
	}
	foreach (var command in declared.Where (handled.Contains))
		items.Add ($"command {command}");
	Log ($"{presentation}: {enabled.Count} add-ins, {items.Count} items, editor extensions {(hostsEditorExtensions ? "hosted" : "not hosted")}");
	return items;
}

HashSet<string> Excluded (string presentation)
{
	var entries = addins.Select (a => (Name: Addin.GetIdName (a.Id), Variant: a.Properties.GetPropertyValue ("PresentationLayer"),
		Dependencies: a.Description.MainModule.Dependencies.OfType<AddinDependency> ().Select (d => Addin.GetIdName (d.FullAddinId)).ToList ())).ToList ();
	var excluded = entries.Where (e => !string.IsNullOrEmpty (e.Variant) && e.Variant != presentation).Select (e => e.Name).ToHashSet ();
	bool changed;
	do {
		changed = false;
		foreach (var entry in entries) {
			if (!excluded.Contains (entry.Name) && entry.Dependencies.Any (excluded.Contains)) {
				excluded.Add (entry.Name);
				changed = true;
			}
		}
	} while (changed);
	return excluded;
}

static void CollectNodes (string path, ExtensionNodeDescriptionCollection nodes, SortedSet<string> items, HashSet<string> declared, HashSet<string> handled, bool hostsEditorExtensions)
{
	foreach (ExtensionNodeDescription node in nodes) {
		if (node.NodeName is "Condition" or "ComplexCondition") {
			CollectNodes (path, node.ChildNodes, items, declared, handled, hostsEditorExtensions);
			continue;
		}
		var id = node.GetAttribute ("id");
		var name = (string.IsNullOrEmpty (id) ? node.GetAttribute ("class") : id).Split (',')[0].Trim ();
		var hasClass = !string.IsNullOrEmpty (node.GetAttribute ("class"));
		if (node.NodeName == "Command" && path.StartsWith ("/MonoDevelop/Ide/Commands", StringComparison.Ordinal)) {
			declared.Add (id);
			if (!string.IsNullOrEmpty (node.GetAttribute ("defaultHandler")) || !string.IsNullOrEmpty (node.GetAttribute ("widget")))
				handled.Add (id);
		} else if (node.NodeName == "Handler" && path == "/MonoDevelop/Ide/CommandHandlers") {
			handled.Add (node.GetAttribute ("command"));
		} else if (path.StartsWith ("/MonoDevelop/Ide/Pads", StringComparison.Ordinal) && node.NodeName is "Pad" or "SolutionPad") {
			items.Add ($"pad {id}");
		} else if (hasClass && IsOptionsPath (path)) {
			items.Add ($"options panel {path}/{id}");
		} else if (path is "/MonoDevelop/Ide/DocumentControllerFactories" or "/MonoDevelop/Ide/DisplayBindings") {
			items.Add ($"document controller {name}");
		} else if (path == "/MonoDevelop/Ide/RunConfigurationEditors") {
			items.Add ($"run configuration editor {name}");
		} else if (hostsEditorExtensions && path is "/MonoDevelop/Ide/TextEditorExtensions" or "/MonoDevelop/Ide/Editor/TooltipProviders") {
			items.Add ($"editor extension {name}");
		}
		CollectNodes (path + "/" + node.Id, node.ChildNodes, items, declared, handled, hostsEditorExtensions);
	}
}

static bool IsOptionsPath (string path) =>
	path.StartsWith ("/MonoDevelop/Ide/GlobalOptionsDialog", StringComparison.Ordinal)
	|| path.StartsWith ("/MonoDevelop/ProjectModel/Gui/ItemOptionPanels", StringComparison.Ordinal)
	|| path.StartsWith ("/MonoDevelop/ProjectModel/Gui/DefaultPolicyPanels", StringComparison.Ordinal)
	|| path.StartsWith ("/MonoDevelop/ProjectModel/Gui/MimeTypePolicyPanels", StringComparison.Ordinal);

IEnumerable<string> Stubs ()
{
	var pattern = new Regex (@"Unavailable\.Notify\s*\(|new\s+Unavailable\w*\s*\(|throw\s+new\s+NotSupportedException\b");
	var sources = Path.Combine (root, "main", "src");
	var directories = new[] { Path.Combine (sources, "ui", "Quark.Modern") }
		.Concat (Directory.EnumerateDirectories (Path.Combine (sources, "addins"), "Modern", SearchOption.AllDirectories));
	var counts = new Dictionary<string, int> (StringComparer.Ordinal);
	foreach (var directory in directories) {
		foreach (var file in Directory.EnumerateFiles (directory, "*.cs", SearchOption.AllDirectories).Order (StringComparer.Ordinal)) {
			var relative = Path.GetRelativePath (sources, file).Replace ('\\', '/');
			if (relative.Contains ("/obj/") || relative.Contains ("/bin/"))
				continue;
			foreach (var line in File.ReadLines (file)) {
				if (!pattern.IsMatch (line))
					continue;
				var key = $"stub {relative}: {line.Trim ()}";
				var count = counts.GetValueOrDefault (key) + 1;
				counts[key] = count;
				yield return count == 1 ? key : $"{key} ({count})";
			}
		}
	}
}

List<string> AssembliesOf (Addin addin)
{
	var description = addin.Description;
	var directory = Path.GetDirectoryName (description.AddinFile) ?? bin;
	return Modules (description)
		.SelectMany (m => m.Assemblies.Cast<string> ())
		.Where (a => a != null)
		.Select (a => Path.GetFullPath (Path.Combine (directory, a)))
		.Where (File.Exists)
		.Distinct ()
		.ToList ();
}

static IEnumerable<ModuleDescription> Modules (AddinDescription description) => new[] { description.MainModule }.Concat (description.OptionalModules.Cast<ModuleDescription> ());

static string RepoRoot () => Path.GetFullPath (Path.Combine (AppContext.GetData ("EntryPointFileDirectoryPath") as string
	?? throw new InvalidOperationException ("run the script as a file-based app: dotnet scripts/<name>.cs"), ".."));

static void Log (string message) => Console.Error.WriteLine ($"\u001b[1;34m==>\u001b[0m {message}");

[DoesNotReturn]
static void Die (string message)
{
	Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {message}");
	Environment.Exit (1);
}

sealed class AssemblyScanner
{
	const string CommandHandlerAttribute = "MonoDevelop.Components.Commands.CommandHandlerAttribute";
	const string DocumentControllerFactoryAttribute = "MonoDevelop.Ide.Gui.Documents.ExportDocumentControllerFactoryAttribute";
	const string TextEditorImpl = "MonoDevelop.Ide.Editor.ITextEditorImpl";
	const string TextEditorExtension = "MonoDevelop.Ide.Editor.Extension.TextEditorExtension";

	readonly Dictionary<string, Scan> scans = new (StringComparer.Ordinal);
	readonly Dictionary<string, PrimitiveTypeCode> enumTypes = new (StringComparer.Ordinal);
	readonly Dictionary<(string Type, long Value), string> enumMembers = new ();
	readonly Dictionary<string, string?> baseTypes = new (StringComparer.Ordinal);

	public AssemblyScanner (IEnumerable<string> files)
	{
		foreach (var file in files)
			ReadTypes (file);
	}

	public bool ImplementsTextEditorImpl (string file) => Get (file).ImplementsTextEditorImpl;

	public IReadOnlyCollection<string> HandledCommands (string file) => Get (file).Commands;

	public IReadOnlyCollection<string> EditorExtensionCommands (string file) => Get (file).EditorCommands;

	public IReadOnlyCollection<string> DocumentControllerFactories (string file) => Get (file).Factories;

	Scan Get (string file)
	{
		if (!scans.TryGetValue (file, out var scan))
			scans[file] = scan = Read (file);
		return scan;
	}

	Scan Read (string file)
	{
		var scan = new Scan ();
		using var stream = File.OpenRead (file);
		using var pe = new PEReader (stream);
		if (!pe.HasMetadata)
			return scan;
		var reader = pe.GetMetadataReader ();
		var provider = new TypeNames (enumTypes);
		foreach (var handle in reader.TypeDefinitions) {
			foreach (var implementation in reader.GetTypeDefinition (handle).GetInterfaceImplementations ()) {
				if (TypeName (reader, reader.GetInterfaceImplementation (implementation).Interface) == TextEditorImpl)
					scan.ImplementsTextEditorImpl = true;
			}
		}
		foreach (var handle in reader.CustomAttributes) {
			var attribute = reader.GetCustomAttribute (handle);
			var type = AttributeType (reader, attribute);
			if (type == CommandHandlerAttribute) {
				var value = attribute.DecodeValue (provider);
				if (value.FixedArguments.Length == 1 && CommandId (value.FixedArguments[0]) is string command)
					(IsEditorExtension (DeclaringType (reader, attribute.Parent)) ? scan.EditorCommands : scan.Commands).Add (command);
			} else if (type == DocumentControllerFactoryAttribute) {
				var value = attribute.DecodeValue (provider);
				var id = value.NamedArguments.FirstOrDefault (a => a.Name == "Id").Value as string;
				if (string.IsNullOrEmpty (id) && attribute.Parent.Kind == HandleKind.TypeDefinition)
					id = TypeName (reader, (TypeDefinitionHandle)attribute.Parent);
				if (!string.IsNullOrEmpty (id))
					scan.Factories.Add (id.Split (',')[0].Trim ());
			}
		}
		return scan;
	}

	string? CommandId (CustomAttributeTypedArgument<string> argument)
	{
		if (argument.Value is string id)
			return id;
		if (argument.Value == null || argument.Type == null || !enumTypes.ContainsKey (argument.Type))
			return null;
		var value = Convert.ToInt64 (argument.Value);
		return enumMembers.TryGetValue ((argument.Type, value), out var member) ? argument.Type.Replace ('+', '.') + "." + member : null;
	}

	bool IsEditorExtension (string? type)
	{
		for (var depth = 0; type != null && depth < 32; depth++) {
			if (type == TextEditorExtension)
				return true;
			type = baseTypes.GetValueOrDefault (type);
		}
		return false;
	}

	static string? DeclaringType (MetadataReader reader, EntityHandle parent) => parent.Kind switch {
		HandleKind.MethodDefinition => TypeName (reader, reader.GetMethodDefinition ((MethodDefinitionHandle)parent).GetDeclaringType ()),
		HandleKind.TypeDefinition => TypeName (reader, (TypeDefinitionHandle)parent),
		_ => null,
	};

	void ReadTypes (string file)
	{
		using var stream = File.OpenRead (file);
		using var pe = new PEReader (stream);
		if (!pe.HasMetadata)
			return;
		var reader = pe.GetMetadataReader ();
		foreach (var handle in reader.TypeDefinitions) {
			var type = reader.GetTypeDefinition (handle);
			var name = TypeName (reader, handle);
			var baseType = type.BaseType.IsNil ? null : TypeName (reader, type.BaseType);
			baseTypes.TryAdd (name, baseType);
			if (baseType != "System.Enum")
				continue;
			foreach (var fieldHandle in type.GetFields ()) {
				var field = reader.GetFieldDefinition (fieldHandle);
				var constantHandle = field.GetDefaultValue ();
				if (constantHandle.IsNil)
					continue;
				var constant = reader.GetConstant (constantHandle);
				enumTypes[name] = Primitive (constant.TypeCode);
				enumMembers[(name, ReadConstant (reader, constant))] = reader.GetString (field.Name);
			}
		}
	}

	static PrimitiveTypeCode Primitive (ConstantTypeCode code) => code switch {
		ConstantTypeCode.Byte => PrimitiveTypeCode.Byte,
		ConstantTypeCode.SByte => PrimitiveTypeCode.SByte,
		ConstantTypeCode.Int16 => PrimitiveTypeCode.Int16,
		ConstantTypeCode.UInt16 => PrimitiveTypeCode.UInt16,
		ConstantTypeCode.UInt32 => PrimitiveTypeCode.UInt32,
		ConstantTypeCode.Int64 => PrimitiveTypeCode.Int64,
		ConstantTypeCode.UInt64 => PrimitiveTypeCode.UInt64,
		_ => PrimitiveTypeCode.Int32,
	};

	static long ReadConstant (MetadataReader reader, Constant constant)
	{
		var blob = reader.GetBlobReader (constant.Value);
		return constant.TypeCode switch {
			ConstantTypeCode.Byte => blob.ReadByte (),
			ConstantTypeCode.SByte => blob.ReadSByte (),
			ConstantTypeCode.Int16 => blob.ReadInt16 (),
			ConstantTypeCode.UInt16 => blob.ReadUInt16 (),
			ConstantTypeCode.UInt32 => blob.ReadUInt32 (),
			ConstantTypeCode.Int64 => blob.ReadInt64 (),
			ConstantTypeCode.UInt64 => (long)blob.ReadUInt64 (),
			_ => blob.ReadInt32 (),
		};
	}

	static string? AttributeType (MetadataReader reader, CustomAttribute attribute) => attribute.Constructor.Kind switch {
		HandleKind.MemberReference => TypeName (reader, reader.GetMemberReference ((MemberReferenceHandle)attribute.Constructor).Parent),
		HandleKind.MethodDefinition => TypeName (reader, reader.GetMethodDefinition ((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType ()),
		_ => null,
	};

	internal static string? TypeName (MetadataReader reader, EntityHandle handle) => handle.Kind switch {
		HandleKind.TypeDefinition => TypeName (reader, (TypeDefinitionHandle)handle),
		HandleKind.TypeReference => TypeName (reader, (TypeReferenceHandle)handle),
		_ => null,
	};

	internal static string TypeName (MetadataReader reader, TypeDefinitionHandle handle)
	{
		var type = reader.GetTypeDefinition (handle);
		var name = reader.GetString (type.Name);
		var declaring = type.GetDeclaringType ();
		if (!declaring.IsNil)
			return TypeName (reader, declaring) + "+" + name;
		var ns = reader.GetString (type.Namespace);
		return ns.Length == 0 ? name : ns + "." + name;
	}

	internal static string TypeName (MetadataReader reader, TypeReferenceHandle handle)
	{
		var type = reader.GetTypeReference (handle);
		var name = reader.GetString (type.Name);
		if (type.ResolutionScope.Kind == HandleKind.TypeReference)
			return TypeName (reader, (TypeReferenceHandle)type.ResolutionScope) + "+" + name;
		var ns = reader.GetString (type.Namespace);
		return ns.Length == 0 ? name : ns + "." + name;
	}

	sealed class Scan
	{
		public bool ImplementsTextEditorImpl;
		public HashSet<string> Commands { get; } = new (StringComparer.Ordinal);
		public HashSet<string> EditorCommands { get; } = new (StringComparer.Ordinal);
		public HashSet<string> Factories { get; } = new (StringComparer.Ordinal);
	}

	sealed class TypeNames (Dictionary<string, PrimitiveTypeCode> enumTypes) : ICustomAttributeTypeProvider<string>
	{
		public string GetPrimitiveType (PrimitiveTypeCode typeCode) => typeCode.ToString ();

		public string GetSystemType () => "System.Type";

		public string GetSZArrayType (string elementType) => elementType + "[]";

		public string GetTypeFromDefinition (MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => TypeName (reader, handle);

		public string GetTypeFromReference (MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => TypeName (reader, handle);

		public string GetTypeFromSerializedName (string name) => name.Split (',')[0].Trim ();

		public PrimitiveTypeCode GetUnderlyingEnumType (string type) => enumTypes.TryGetValue (type, out var code) ? code : PrimitiveTypeCode.Int32;

		public bool IsSystemType (string type) => type == "System.Type";
	}
}
