// Add-in manifest type check (ADR 0030). Mono.Addins resolves a type named in a manifest only in the assemblies of the
// add-in that declares it and of its dependencies: a class moved to another assembly without moving its extension, or
// a manifest naming a type that no longer exists, fails at run time, silently or when the extension is first used.
// Scans the add-ins of main/build (bin and AddIns) with the add-in engine and resolves, against the assemblies each
// add-in can see, every type named by
//   - the node types of extension points and node sets, and condition types;
//   - the attributes class, type, defaultHandler, widget and objectType of extension nodes;
//   - the ids of command nodes that name an enum member (MonoDevelop.Ide.Commands.FileCommands.Save).
// It also checks that the path of every extension is an extension point or a node (the children of a condition count
// as nodes of its parent) declared by the add-in or its dependencies: the engine does not start an add-in that
// extends a node it cannot see.
// Every Handler node of /MonoDevelop/Ide/CommandHandlers names a command declared in /MonoDevelop/Ide/Commands.
// Framework types (System.*) are not checked. Fails on a name that does not resolve unless it is listed in
// main/msbuild/Linux/manifest-types-baseline.txt (the names that already did not resolve when the check was added);
// --update rewrites that list.
// Usage: dotnet scripts/check-manifests.cs [-- --update]

#:package Mono.Addins@1.4.1
#:package Mono.Addins.CecilReflector@1.4.1

using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Mono.Addins;
using Mono.Addins.Description;

var update = false;
foreach (var argument in args) {
	if (argument == "--update")
		update = true;
	else
		Die ($"unknown argument: {argument}");
}

var root = RepoRoot ();
var baselineFile = Path.Combine (root, "main", "msbuild", "Linux", "manifest-types-baseline.txt");
var build = Path.Combine (root, "main", "build");
var bin = Path.Combine (build, "bin");
var addInsDirectory = Path.Combine (build, "AddIns");
if (!File.Exists (Path.Combine (bin, "MonoDevelop.Ide.dll")))
	Die ($"nothing built: {bin}");

var registryDirectory = Path.Combine (root, "out", "check-manifests");
if (Directory.Exists (registryDirectory))
	Directory.Delete (registryDirectory, true);
Directory.CreateDirectory (registryDirectory);

var registry = new AddinRegistry (registryDirectory, bin, addInsDirectory);
registry.Rebuild (new ConsoleProgressStatus (false));

var addins = registry.GetAddinRoots ().Concat (registry.GetAddins ()).GroupBy (a => a.Id).Select (g => g.First ()).ToList ();
var byId = addins.ToDictionary (a => Addin.GetIdName (a.Id));
Log ($"{addins.Count} add-ins in the registry");

var typesByAssembly = new Dictionary<string, HashSet<string>> (StringComparer.Ordinal);
var visibleTypes = new Dictionary<string, HashSet<string>> ();
var engineTypes = TypesOf (Path.Combine (bin, "Mono.Addins.dll"));
var typeAttributes = new HashSet<string> (StringComparer.Ordinal) { "class", "type", "defaultHandler", "widget", "objectType" };
var commandId = new Regex (@"^[A-Za-z_]\w*(\.[A-Za-z_]\w*){2,}$");

var visiblePaths = new Dictionary<string, HashSet<string>> ();
var declaredCommands = new HashSet<string> (StringComparer.Ordinal);
var handledCommands = new List<(string Addin, string Command)> ();
var unresolved = new SortedSet<string> (StringComparer.Ordinal);
foreach (var addin in addins) {
	var description = addin.Description;
	var types = VisibleTypes (addin);
	void Check (string where, string typeName)
	{
		if (string.IsNullOrEmpty (typeName) || !typeName.Contains ('.') || typeName.StartsWith ("System.", StringComparison.Ordinal) || Resolves (types, typeName) || Resolves (engineTypes, typeName))
			return;
		unresolved.Add ($"{addin.Id}: {where}: {typeName}");
	}
	foreach (ExtensionPoint point in description.ExtensionPoints)
		CheckNodeSet ($"extension point {point.Path}", point.NodeSet, Check);
	foreach (ExtensionNodeSet set in description.ExtensionNodeSets)
		CheckNodeSet ($"node set {set.Id}", set, Check);
	foreach (ConditionTypeDescription condition in description.ConditionTypes)
		Check ($"condition type {condition.Id}", condition.TypeName);
	foreach (var module in new[] { description.MainModule }.Concat (description.OptionalModules.Cast<ModuleDescription> ())) {
		foreach (Extension extension in module.Extensions) {
			CheckNodes (extension.Path, extension.ExtensionNodes, Check);
			CollectCommands (addin.Id, extension.Path, extension.ExtensionNodes);
		}
	}
	var paths = VisiblePaths (addin);
	foreach (var module in Modules (description)) {
		foreach (Extension extension in module.Extensions) {
			if (!paths.Contains (extension.Path))
				unresolved.Add ($"{addin.Id}: extension path not declared by the add-in or its dependencies: {extension.Path}");
		}
	}
}

foreach (var (handlerAddin, command) in handledCommands) {
	if (!declaredCommands.Contains (command))
		unresolved.Add ($"{handlerAddin}: /MonoDevelop/Ide/CommandHandlers Handler command not declared: {command}");
}

void CollectCommands (string addinId, string path, ExtensionNodeDescriptionCollection nodes)
{
	foreach (ExtensionNodeDescription node in nodes) {
		if (node.NodeName == "Command" && path.StartsWith ("/MonoDevelop/Ide/Commands", StringComparison.Ordinal))
			declaredCommands.Add (node.GetAttribute ("id"));
		else if (node.NodeName == "Handler" && path == "/MonoDevelop/Ide/CommandHandlers")
			handledCommands.Add ((addinId, node.GetAttribute ("command")));
		CollectCommands (addinId, path + "/" + node.Id, node.ChildNodes);
	}
}

void CheckNodeSet (string where, ExtensionNodeSet set, Action<string, string> check)
{
	foreach (ExtensionNodeType nodeType in set.NodeTypes) {
		check ($"{where} node {nodeType.Id}", nodeType.TypeName);
		check ($"{where} node {nodeType.Id} objectType", nodeType.ObjectTypeName);
		CheckNodeSet (where, nodeType, check);
	}
}

void CheckNodes (string path, ExtensionNodeDescriptionCollection nodes, Action<string, string> check)
{
	foreach (ExtensionNodeDescription node in nodes) {
		foreach (NodeAttribute attribute in node.Attributes) {
			if (typeAttributes.Contains (attribute.Name))
				check ($"{path} {node.NodeName} {attribute.Name}", attribute.Value);
		}
		var id = node.GetAttribute ("id");
		if (node.NodeName == "Command" && commandId.IsMatch (id))
			check ($"{path} Command id", id[..id.LastIndexOf ('.')]);
		CheckNodes (path + "/" + node.Id, node.ChildNodes, check);
	}
}

HashSet<string> VisibleTypes (Addin addin)
{
	if (visibleTypes.TryGetValue (addin.Id, out var cached))
		return cached;
	var result = new HashSet<string> (StringComparer.Ordinal);
	visibleTypes[addin.Id] = result;
	var description = addin.Description;
	var directory = Path.GetDirectoryName (description.AddinFile) ?? bin;
	foreach (var module in new[] { description.MainModule }.Concat (description.OptionalModules.Cast<ModuleDescription> ())) {
		foreach (string? assembly in module.Assemblies)
			if (assembly != null)
				result.UnionWith (TypesOf (Path.Combine (directory, assembly)));
		foreach (Dependency dependency in module.Dependencies) {
			if (dependency is AddinDependency addinDependency && byId.TryGetValue (Addin.GetIdName (addinDependency.FullAddinId), out var target))
				result.UnionWith (VisibleTypes (target));
		}
	}
	return result;
}

HashSet<string> VisiblePaths (Addin addin)
{
	if (visiblePaths.TryGetValue (addin.Id, out var cached))
		return cached;
	var result = new HashSet<string> (StringComparer.Ordinal);
	visiblePaths[addin.Id] = result;
	var description = addin.Description;
	foreach (ExtensionPoint point in description.ExtensionPoints)
		result.Add (point.Path);
	foreach (var module in Modules (description)) {
		foreach (Extension extension in module.Extensions)
			AddNodePaths (result, extension.Path, extension.ExtensionNodes);
		foreach (Dependency dependency in module.Dependencies) {
			if (dependency is AddinDependency addinDependency && byId.TryGetValue (Addin.GetIdName (addinDependency.FullAddinId), out var target))
				result.UnionWith (VisiblePaths (target));
		}
	}
	return result;
}

static void AddNodePaths (HashSet<string> paths, string path, ExtensionNodeDescriptionCollection nodes)
{
	foreach (ExtensionNodeDescription node in nodes) {
		if (node.NodeName is "Condition" or "ComplexCondition") {
			AddNodePaths (paths, path, node.ChildNodes);
			continue;
		}
		var nodePath = path + "/" + node.Id;
		paths.Add (nodePath);
		AddNodePaths (paths, nodePath, node.ChildNodes);
	}
}

static IEnumerable<ModuleDescription> Modules (AddinDescription description) => new[] { description.MainModule }.Concat (description.OptionalModules.Cast<ModuleDescription> ());

HashSet<string> TypesOf (string file)
{
	if (typesByAssembly.TryGetValue (file, out var cached))
		return cached;
	var result = new HashSet<string> (StringComparer.Ordinal);
	typesByAssembly[file] = result;
	if (!File.Exists (file))
		return result;
	using var stream = File.OpenRead (file);
	using var pe = new PEReader (stream);
	if (!pe.HasMetadata)
		return result;
	var metadata = pe.GetMetadataReader ();
	foreach (var handle in metadata.TypeDefinitions)
		result.Add (FullName (metadata, metadata.GetTypeDefinition (handle)));
	return result;
}

static string FullName (MetadataReader metadata, TypeDefinition type)
{
	var name = metadata.GetString (type.Name);
	var declaring = type.GetDeclaringType ();
	if (!declaring.IsNil)
		return FullName (metadata, metadata.GetTypeDefinition (declaring)) + "+" + name;
	var ns = metadata.GetString (type.Namespace);
	return ns.Length == 0 ? name : ns + "." + name;
}

static bool Resolves (HashSet<string> types, string typeName)
{
	var name = typeName.Split (',')[0].Trim ();
	if (types.Contains (name))
		return true;
	var nested = name;
	for (var dot = nested.LastIndexOf ('.'); dot > 0; dot = nested.LastIndexOf ('.', dot - 1)) {
		var candidate = nested[..dot] + "+" + nested[(dot + 1)..];
		if (types.Contains (candidate))
			return true;
	}
	return false;
}

if (update) {
	File.WriteAllLines (baselineFile, unresolved);
	Log ($"{unresolved.Count} unresolved names written to {Path.GetRelativePath (root, baselineFile)}");
	return 0;
}

var accepted = File.Exists (baselineFile) ? File.ReadAllLines (baselineFile).ToHashSet (StringComparer.Ordinal) : [];
var failures = unresolved.Where (u => !accepted.Contains (u)).ToList ();
foreach (var failure in failures)
	Console.Error.WriteLine ($"unresolved: {failure}");
foreach (var gone in accepted.Where (a => !unresolved.Contains (a)))
	Log ($"resolved now (dotnet scripts/check-manifests.cs -- --update removes it from the baseline): {gone}");
if (failures.Count > 0) {
	Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {failures.Count} names in add-in manifests do not resolve");
	return 1;
}
Log ($"every type and extension path named in the manifests resolves ({unresolved.Count} accepted by the baseline)");
return 0;

static string RepoRoot () => Path.GetFullPath (Path.Combine (AppContext.GetData ("EntryPointFileDirectoryPath") as string
	?? throw new InvalidOperationException ("run the script as a file-based app: dotnet scripts/<name>.cs"), ".."));

static void Log (string message) => Console.Error.WriteLine ($"\u001b[1;34m==>\u001b[0m {message}");

[DoesNotReturn]
static void Die (string message)
{
	Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {message}");
	Environment.Exit (1);
}
