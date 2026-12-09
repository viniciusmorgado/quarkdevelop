// Builds the Flatpak bundles of the IDE, one per edition: GTK Legacy and Modern (M7, T123, ADR 0022, ADR 0031). Idempotent.
// Usage: dotnet scripts/package-flatpak.cs [-- --rebuild-ide]
//   --rebuild-ide  run dotnet scripts/build.cs -c Release (ContinuousIntegrationBuild=true) first even if main/build/bin
//                  exists (it is also run when the IDE has not been built yet). An existing build must have been made
//                  with ContinuousIntegrationBuild=true, as CI does: the script refuses a bundle whose files contain the
//                  checkout path.
// Outputs:
//   out/monodevelop-<edition>.flatpak         single-file bundle of each edition (runtime org.gnome.Platform from Flathub)
//   out/monodevelop-<edition>.flatpak.sha256  its checksum (sha256sum format)
//   out/monodevelop.cdx.json                  CycloneDX SBOM of the shipped NuGet packages and the bundled .NET SDK
//   out/payload-<edition>/                    main/build pruned to the edition (the payload filter of the workflow)
//   out/flatpak/                              logs and validator output
// The Flatpak files (the editions, their manifests, desktop entries, AppStream metadata, MIME types and launchers, and
// the payload filter) are written to out/flatpak-files first, by the script of the "Flatpak files" step of the release
// workflow, so the bundles always use the manifests of this checkout. The Flathub runtimes, the flatpak-builder cache and the build directory
// live in ~/.cache/monodevelop/flatpak (MD_FLATPAK_STORE overrides), never in the host's flatpak installation.
// Needs flatpak, flatpak-builder, desktop-file-validate and appstreamcli (dotnet scripts/setup.cs lists what is missing).

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;

const string flathub = "https://dl.flathub.org/repo/flathub.flatpakrepo";
var root = RepoRoot ();
var outDirectory = Path.Combine (root, "out");
var files = Path.Combine (outDirectory, "flatpak-files");
var editionsFile = Path.Combine (files, "editions");
var store = Env ("MD_FLATPAK_STORE")
	?? Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.UserProfile), ".cache", "monodevelop", "flatpak");
var flatpakUserDirectory = Env ("FLATPAK_USER_DIR") ?? Path.Combine (store, "user");
var work = Path.Combine (outDirectory, "flatpak");

var rebuildIde = false;
foreach (var argument in args) {
	if (argument == "--rebuild-ide")
		rebuildIde = true;
	else
		Die ($"unknown argument: {argument}");
}

if (FindTool ("flatpak-builder") == null)
	Die ("flatpak-builder not found; install it (dotnet scripts/setup.cs lists the packages)");
Directory.CreateDirectory (store);
Directory.CreateDirectory (work);
var all = Stopwatch.StartNew ();
var timings = Path.Combine (work, "timings.txt");
File.WriteAllText (timings, "");

// 0. The Flatpak files of this checkout: the script of the "Flatpak files" step of the release workflow, run from the
// checkout root with the shell options of a GitHub Actions bash step. Files left by an older checkout are removed first.
Timed ("flatpak-files", () => {
	var script = Path.Combine (work, "flatpak-files.sh");
	File.WriteAllText (script, WorkflowStepScript (Path.Combine (root, ".github", "workflows", "release.yml"), "Flatpak files"));
	if (Directory.Exists (files))
		Directory.Delete (files, true);
	return Run (["bash", "--noprofile", "--norc", "-eo", "pipefail", script], null);
});
var editions = File.ReadAllLines (editionsFile)
	.Select (line => line.Split (' ', StringSplitOptions.RemoveEmptyEntries))
	.Where (fields => fields.Length == 2)
	.Select (fields => (Name: fields[0], AppId: fields[1]))
	.ToList ();

// 1. The IDE (Release). ContinuousIntegrationBuild maps the source and PDB paths to /_/: the bundle must not carry the
// path of the checkout it was built from.
if (rebuildIde || !File.Exists (Path.Combine (root, "main", "build", "bin", "MonoDevelop.dll")))
	Timed ("build-ide", () => Run (["dotnet", Path.Combine (root, "scripts", "build.cs"), "--", "-c", "Release"], new Dictionary<string, string?> { ["ContinuousIntegrationBuild"] = "true" }));

// 2. The payload of each edition: a copy of main/build pruned by the payload filter of the workflow.
foreach (var edition in editions) {
	var payload = Path.Combine (outDirectory, "payload-" + edition.Name);
	Timed ("payload-" + edition.Name, () => {
		if (Directory.Exists (payload))
			Directory.Delete (payload, true);
		Directory.CreateDirectory (payload);
		foreach (var part in new[] { "bin", "AddIns", "data", "locale" })
			Run (["cp", "-a", Path.Combine (root, "main", "build", part), payload + "/"], null);
		return Run (["dotnet", Path.Combine (files, "payload.cs"), "--", payload, edition.Name], null);
	});
}

// 3. Desktop entries, AppStream metadata and MIME types. The validators' output is shown and kept in validate.log, with
// the lines of the step.
using (var validateLog = new StreamWriter (Path.Combine (work, "validate.log")) { AutoFlush = true }) {
	var output = new Tee (validateLog, Console.Out);
	foreach (var (_, appId) in editions)
		Timed ("validate", () => All (
			() => RunToWriter (["desktop-file-validate", Path.Combine (files, appId + ".desktop")], output),
			// --no-net: the screenshot URLs point at the default branch, which may not have them yet
			() => RunToWriter (["appstreamcli", "validate", "--no-net", "--explain", Path.Combine (files, appId + ".metainfo.xml")], output),
			() => WellFormed (Path.Combine (files, appId + ".xml"), output) ? 0 : 1), echo: validateLog);
}

// 4. The Flathub runtime, SDK and .NET extension (cached in the store)
if (Flatpak (["flatpak", "remote-add", "--user", "--if-not-exists", "flathub", flathub]) != 0)
	Die ("flatpak remote-add failed");

// 5. Each edition: build and export to a local repository (--disable-rofiles-fuse: no FUSE mounts needed), then a
// single-file bundle; --runtime-repo lets `flatpak install` fetch the runtime from Flathub.
var repo = Path.Combine (store, "repo");
if (Directory.Exists (repo))
	Directory.Delete (repo, true);
var checkout = Encoding.UTF8.GetBytes (root);
var bundles = new List<string> ();
foreach (var (edition, appId) in editions) {
	var buildDirectory = Path.Combine (store, "build-dir-" + edition);
	var builderLog = Path.Combine (work, $"flatpak-builder-{edition}.log");
	Timed ("build-" + edition, () => {
		using var log = new StreamWriter (builderLog);
		var status = RunToWriter (["flatpak-builder", "--user", "--install-deps-from=flathub", "--assumeyes",
			"--disable-rofiles-fuse", "--force-clean", "--ccache=false",
			"--state-dir=" + Path.Combine (store, "builder"), "--repo=" + repo,
			buildDirectory, Path.Combine (files, appId + ".yml")], log, FlatpakEnvironment ());
		if (status != 0) {
			log.Flush ();
			foreach (var line in File.ReadLines (builderLog).TakeLast (40))
				Console.Error.WriteLine (line);
		}
		return status;
	}, $"flatpak-builder failed (log: out/flatpak/flatpak-builder-{edition}.log)");

	// No file of the app may contain the checkout path (a build without ContinuousIntegrationBuild=true)
	var appFiles = Path.Combine (buildDirectory, "files");
	var leaked = Directory.GetFiles (appFiles, "*", SearchOption.AllDirectories)
		.Where (file => !new FileInfo (file).Attributes.HasFlag (FileAttributes.ReparsePoint) && File.ReadAllBytes (file).AsSpan ().IndexOf (checkout) >= 0)
		.ToList ();
	if (leaked.Count > 0)
		Die ($"{leaked.Count} files of the {edition} bundle contain the checkout path (e.g. {leaked[0]}); rebuild with --rebuild-ide");

	// The exported (installed) metadata must still validate
	using (var validateLog = new StreamWriter (Path.Combine (work, "validate.log"), append: true)) {
		if (RunToWriter (["appstreamcli", "validate", "--no-net", Path.Combine (appFiles, "share", "metainfo", appId + ".metainfo.xml")], validateLog) != 0
			|| RunToWriter (["desktop-file-validate", Path.Combine (buildDirectory, "export", "share", "applications", appId + ".desktop")], validateLog) != 0)
			Die ($"the exported metadata of {edition} does not validate (log: out/flatpak/validate.log)");
	}

	var name = $"monodevelop-{edition}.flatpak";
	var bundle = Path.Combine (outDirectory, name);
	Timed ("bundle-" + edition, () => Flatpak (["flatpak", "build-bundle", "--runtime-repo=" + flathub, repo, bundle + ".tmp", appId]));
	File.Move (bundle + ".tmp", bundle, overwrite: true);
	string hash;
	using (var stream = File.OpenRead (bundle))
		hash = Convert.ToHexStringLower (SHA256.HashData (stream));
	File.WriteAllText (bundle + ".sha256", $"{hash}  {name}\n");
	bundles.Add (bundle);
}

// 6. SBOM: the NuGet packages of the shipped projects (tests and development-only packages excluded) plus the bundled .NET SDK
var sbomFile = Path.Combine (outDirectory, "monodevelop.cdx.json");
Timed ("sbom", () => {
	var sdkVersion = Directory.GetDirectories (Path.Combine (store, "build-dir-" + editions[0].Name, "files", "lib", "dotnet", "sdk"))
		.Select (Path.GetFileName)
		.OfType<string> ()
		.OrderBy (name => Version.TryParse (name.Split ('-')[0], out var version) ? version : new Version ())
		.ThenBy (name => name, StringComparer.Ordinal)
		.Last ();
	var revision = CaptureOutput (["git", "rev-parse", "--short=12", "HEAD"]).Trim ();
	var version = Env ("MD_RELEASE_VERSION") ?? $"{ProductVersion (root)}+{(revision.Length > 0 ? revision : "unknown")}";
	var status = Run (["dotnet", "tool", "restore"], null, quiet: true);
	if (status != 0)
		return status;
	using (var log = new StreamWriter (Path.Combine (work, "cyclonedx.log"))) {
		status = RunToWriter (["dotnet", "CycloneDX", Path.Combine (root, "main", "MonoDevelop.Linux.sln"), "--output", Path.Combine (work, "sbom"),
			"--filename", "bom.json", "--output-format", "Json", "--exclude-test-projects", "--exclude-dev", "--disable-package-restore",
			"--set-name", "MonoDevelop", "--set-version", version], log);
		if (status != 0)
			return status;
	}
	var bom = JsonNode.Parse (File.ReadAllText (Path.Combine (work, "sbom", "bom.json")))!;
	bom["metadata"]!["component"]!["description"] = "MonoDevelop for Linux, Flatpaks " + string.Join (" and ", editions.Select (edition => edition.AppId));
	var components = bom["components"]?.AsArray () ?? [];
	bom["components"] = components;
	components.Add ((JsonNode)new JsonObject {
		["type"] = "framework",
		["bom-ref"] = "pkg:generic/microsoft/dotnet-sdk@" + sdkVersion,
		["supplier"] = new JsonObject { ["name"] = "Microsoft" },
		["name"] = "dotnet-sdk",
		["version"] = sdkVersion,
		["description"] = ".NET SDK bundled in /app/lib/dotnet (org.freedesktop.Sdk.Extension.dotnet10)",
		["licenses"] = new JsonArray (new JsonObject { ["license"] = new JsonObject { ["id"] = "MIT" } }),
		["purl"] = "pkg:generic/microsoft/dotnet-sdk@" + sdkVersion,
	});
	// as jq wrote it: indented, with the characters of the strings as they are
	File.WriteAllText (sbomFile, bom.ToJsonString (new () { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
	return 0;
});

Report ($"{"total",-12} {(int)all.Elapsed.TotalSeconds,4}s");
var componentCount = JsonNode.Parse (File.ReadAllText (sbomFile))!["components"]!.AsArray ().Count;
foreach (var bundle in bundles) {
	Log ($"{DiskUsage (bundle)} out/{Path.GetFileName (bundle)}");
	Console.Write (File.ReadAllText (bundle + ".sha256"));
}
Log ($"{componentCount} SBOM components");
return 0;

// A timed step. It stops the script when it fails: with its exit status, or with 1 and the failure message when there is
// one. echo also gets the step's lines.
void Timed (string name, Func<int> step, string? failure = null, TextWriter? echo = null)
{
	var watch = Stopwatch.StartNew ();
	Log (name);
	echo?.WriteLine ($"\u001b[1;34m==>\u001b[0m {name}");
	int status;
	try {
		status = step ();
	} catch (Exception e) {
		// a missing program or file fails the step, as a failing command did in the shell script
		Console.Error.WriteLine ($"error: {e.GetType ().Name}: {e.Message}");
		echo?.WriteLine ($"error: {e.GetType ().Name}: {e.Message}");
		status = 1;
	}
	var line = $"{name,-12} {(int)watch.Elapsed.TotalSeconds,4}s{(status == 0 ? "" : $" (exit {status})")}";
	Report (line);
	echo?.WriteLine (line);
	if (status != 0) {
		Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {failure ?? $"step '{name}' failed"}");
		Environment.Exit (failure != null ? 1 : status);
	}
}

void Report (string line)
{
	Console.Error.WriteLine (line);
	File.AppendAllText (timings, line + "\n");
}

Dictionary<string, string?> FlatpakEnvironment () => new () { ["FLATPAK_USER_DIR"] = flatpakUserDirectory };

int Flatpak (IReadOnlyList<string> command) => Run (command, FlatpakEnvironment ());

// The repository root, above scripts/. dotnet gives a file-based app the directory of its file; [CallerFilePath] would be
// /_/... when the script is compiled with ContinuousIntegrationBuild=true (package-flatpak.cs sets it for build.cs).
static string RepoRoot () => Path.GetFullPath (Path.Combine (AppContext.GetData ("EntryPointFileDirectoryPath") as string
	?? throw new InvalidOperationException ("run the script as a file-based app: dotnet scripts/<name>.cs"), ".."));

// The script of a workflow step: the block after "run: |" of the step with that name, without its indentation.
static string WorkflowStepScript (string workflow, string name)
{
	var lines = File.ReadAllLines (workflow);
	var step = Array.FindIndex (lines, line => line.Trim () == "- name: " + name);
	var run = step < 0 ? -1 : Array.FindIndex (lines, step + 1, line => line.Trim () == "run: |");
	if (run < 0)
		throw new InvalidOperationException ($"{workflow} has no \"{name}\" step with a run block");
	var indent = -1;
	var script = new StringBuilder ();
	foreach (var line in lines.Skip (run + 1)) {
		if (line.Trim ().Length == 0) {
			script.Append ('\n');
			continue;
		}
		var lineIndent = line.Length - line.TrimStart ().Length;
		if (indent < 0)
			indent = lineIndent;
		if (lineIndent < indent)
			break;
		script.Append (line[indent..]).Append ('\n');
	}
	return script.ToString ();
}

// An environment variable, unset when empty (as ${NAME:-default} in a shell).
static string? Env (string name) => Environment.GetEnvironmentVariable (name) is { Length: > 0 } value ? value : null;

// The commands of a step in order, as `set -e` ran them: the exit status of the first that fails, or 0.
static int All (params Func<int>[] commands)
{
	foreach (var command in commands) {
		var status = command ();
		if (status != 0)
			return status;
	}
	return 0;
}

// du -sh: the disk space of a file or directory, as du prints it.
static string DiskUsage (string path) => CaptureOutput (["du", "-sh", path]).Split ('\t')[0];

static void Log (string message) => Console.Error.WriteLine ($"\u001b[1;34m==>\u001b[0m {message}");

[DoesNotReturn]
static void Die (string message)
{
	Console.Error.WriteLine ($"\u001b[1;31merror:\u001b[0m {message}");
	Environment.Exit (1);
}

// The product version: MonoDevelopVersion of main/Directory.Build.props (ADR 0021).
static string ProductVersion (string root)
{
	var match = Regex.Match (File.ReadAllText (Path.Combine (root, "main", "Directory.Build.props")), "<MonoDevelopVersion>([^<]+)</MonoDevelopVersion>");
	return match.Success ? match.Groups[1].Value.Trim () : throw new InvalidDataException ("no MonoDevelopVersion in main/Directory.Build.props");
}

static bool WellFormed (string xml, TextWriter log)
{
	try {
		new XmlDocument ().Load (xml);
		return true;
	} catch (Exception e) when (e is XmlException or IOException or UnauthorizedAccessException) {
		log.WriteLine ($"{xml}: {e.Message}");
		return false;
	}
}

// A program of PATH, or one that dotnet scripts/setup.cs installed in ~/.local/bin.
static string? FindTool (string name)
{
	var directories = (Environment.GetEnvironmentVariable ("PATH") ?? "").Split (':', StringSplitOptions.RemoveEmptyEntries)
		.Append (Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.UserProfile), ".local", "bin"));
	return directories.Select (directory => Path.Combine (directory, name)).FirstOrDefault (File.Exists);
}

static ProcessStartInfo Start (IReadOnlyList<string> command, IDictionary<string, string?>? environment)
{
	var info = new ProcessStartInfo (command[0]) { UseShellExecute = false, WorkingDirectory = RepoRoot () };
	foreach (var argument in command.Skip (1))
		info.ArgumentList.Add (argument);
	foreach (var (name, value) in environment ?? new Dictionary<string, string?> ()) {
		if (value == null)
			info.Environment.Remove (name);
		else
			info.Environment[name] = value;
	}
	return info;
}

static int Run (IReadOnlyList<string> command, IDictionary<string, string?>? environment, bool quiet = false)
{
	var info = Start (command, environment);
	if (quiet)
		info.RedirectStandardOutput = true;
	using var process = Process.Start (info)!;
	if (quiet)
		process.StandardOutput.ReadToEnd ();
	process.WaitForExit ();
	return process.ExitCode;
}

// Standard output and error to a writer, in the order they come.
static int RunToWriter (IReadOnlyList<string> command, TextWriter writer, IDictionary<string, string?>? environment = null)
{
	var info = Start (command, environment);
	info.RedirectStandardOutput = info.RedirectStandardError = true;
	using var process = new Process { StartInfo = info };
	process.OutputDataReceived += (_, e) => { if (e.Data != null) lock (writer) writer.WriteLine (e.Data); };
	process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (writer) writer.WriteLine (e.Data); };
	process.Start ();
	process.BeginOutputReadLine ();
	process.BeginErrorReadLine ();
	process.WaitForExit ();
	return process.ExitCode;
}

static string CaptureOutput (IReadOnlyList<string> command)
{
	var info = Start (command, null);
	info.RedirectStandardOutput = info.RedirectStandardError = true;
	using var process = Process.Start (info)!;
	var error = process.StandardError.ReadToEndAsync ();
	var output = process.StandardOutput.ReadToEnd ();
	error.Wait ();
	process.WaitForExit ();
	return output;
}

// Writes to several writers, as tee does.
sealed class Tee (params TextWriter[] writers) : TextWriter
{
	public override Encoding Encoding => Encoding.UTF8;

	public override void Write (char value)
	{
		foreach (var writer in writers)
			writer.Write (value);
	}

	public override void Write (string? value)
	{
		foreach (var writer in writers)
			writer.Write (value);
	}

	public override void WriteLine (string? value)
	{
		foreach (var writer in writers)
			writer.WriteLine (value);
	}
}
