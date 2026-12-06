# Vendored: mono-addins (engine and tests)

| | |
|---|---|
| Upstream | https://github.com/mono/mono-addins (archived) |
| Source commit | `ee62ae03ad9571f44cb69f50380219b6524672cf` (release 1.4.1, the NuGet packages used before) |
| License | MIT (COPYING) |
| Vendored on | 2026-12-06 (ADR 0005, ADR 0030) |

The add-in engine of the IDE: `Mono.Addins`, `Mono.Addins.Setup` and `Mono.Addins.CecilReflector`, with the upstream
tests in `Test/`. The GTK3 add-in manager is vendored apart, in `main/vendor/mono-addins-gui`.

Not vendored: `Mono.Addins.Gui` (GTK2), `Mono.Addins.MSBuild`, `mautil`, `Samples`, `docs`, `Test/GuiTester` (GTK2),
the build pipelines and the upstream solution.

## Local patches

Listed per commit in `git log -- main/vendor/mono-addins`; summary:

- Build:
  - SDK-style `net10.0` projects with the repository props (`Directory.Build.props` here and in `Test/`). The
    assemblies keep the identity of the 1.4.1 packages: version 1.0.0.0, public signing with `mono-addins.snk`
    (token `0738eb9f132ed756`) and the `InternalsVisibleTo` list, with the test assembly renamed to
    `Mono.Addins.Tests`. `LangVersion` stays 9.0, as upstream.
  - No SourceLink, `System.Reflection.Emit` or `System.Collections.Immutable` packages (part of .NET 10); SharpZipLib
    and Mono.Cecil come from the central versions of `main/Directory.Packages.props`.
  - Analyzer findings are baselined in `main/msbuild/Linux/warning-baselines/Mono.Addins*.props` and in the baselines
    of the test add-ins (ADR 0018).
- Security warnings that ADR 0018 never baselines:
  - CA5351: `Util.GetMD5` becomes `Util.GetFileHash`, SHA-256, for the checksum of the scan data files; registries
    written with MD5 are rescanned once.
  - CA5369: `AddinStore.ReadObject` deserializes through an `XmlReader` without DTD processing and without a resolver.
  - SYSLIB0051: `MissingDependencyException` loses its formatter serialization constructor.
- Tests:
  - `Test/UnitTests/UnitTests.csproj` is `Mono.Addins.Tests.csproj`, run by `scripts/test.cs` and the ci workflow;
    the root manifest `SimpleApp.addin.xml` imports `Mono.Addins.Tests.dll`.
  - The test add-ins are unsigned, version 0.0.0.0, as upstream, and build into
    `main/build/tests/Mono.Addins.Tests/lib` (`lib/extras` for `FileExtender`).
  - `lib`, `test-files` and `tmp` are next to the test assembly instead of four directories above it:
    `Util.TestsRootDir`, `TestSetupService.TestSetup` and `test.addins`.
  - Quarantined (`[Category ("Quarantine")]`), failing on upstream 1.4.1 and on the upstream tip built for .NET too
    (T156 in `docs/future-work.md`): `TestEvents.TestLoadEvents`, `TestEvents.TestUnloadEvents`,
    `TestEvents.TestUnloadedNode`, `TestEvents.TestSubscriptionWithinHandler2`,
    `TestExtensions.TestGetExtensionNodeChildren`, `TestLoadUnload.TestDisable`, `TestLoadUnload.TestDisableWithDeps`,
    `TestLoadUnload.TestEnable`, `TestLoadUnload.TestEnableWithDeps`, `TestMultiThreading.EnableDisableMultithread`,
    `TestMultiThreading.EventsMultithread`.

## Upstream fixes after 1.4.1

Applied with their upstream author and an `Upstream:` line in the commit message:

| Upstream commit | Change |
|---|---|
| `719779f42e58` | Fixed several exceptions that happen when unloading nodes |
| `3f407596bcbf` | Fix test (of the above) |
| `fb4a5ffd48e2` | Fix uninstallation issue |
| `bbf75d457f19` | Fix nested event dispatch issue |
| `b7b4c881b66d` | Fix issue on shutdown |
| `e89f6cbc6e7e`, `08042c6610fc` | Try to fix flaky test (`TestMultithreading`) |

Not applied from the other upstream commits after 1.4.1:

- `8eccfa0` (Check revoked certificates by default): sets `ServicePointManager.CheckCertificateRevocationList` for the
  downloads of add-in repositories; on .NET this makes them fail when the revocation list cannot be reached.
- `cda3938` (terminology in comments and one local variable) and `05d4e10` (a CodeQL comment on the MD5 checksum,
  replaced here by SHA-256).
- The build pipelines, signing, compliance tooling and project files.

To take another upstream commit, from a clone of the upstream repository:

```bash
git format-patch -1 <commit> --stdout > /tmp/upstream.patch
```

```bash
git am --directory=main/vendor/mono-addins --exclude='*Version.props' /tmp/upstream.patch
```
