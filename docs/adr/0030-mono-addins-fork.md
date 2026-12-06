# 0030 — Mono.Addins forked in the repository

- Status: Accepted
- Date: 2026-12-06
- Supersedes: [0006](0006-mono-addins-on-coreclr.md) (the source of the engine; its CoreCLR hosting decisions stay)

## Context and Problem Statement

The add-in engine of the IDE (Mono.Addins, Mono.Addins.Setup and Mono.Addins.CecilReflector) came from the NuGet
packages 1.4.1 (ADR 0006). The upstream repository, [mono/mono-addins](https://github.com/mono/mono-addins), is archived
and MIT licensed: there will be no new release, so bugs found on CoreCLR cannot be fixed in a package, and the fixes
made upstream after 1.4.1 were never released. The engine is also part of the rename of the project, which a NuGet
package does not allow. Where should the engine come from?

## Considered Options

1. Keep the 1.4.1 packages, and vendor only if a CoreCLR bug requires a patch (ADR 0006).
2. Fork the engine into `main/vendor/mono-addins`, built in the solution with its upstream tests (chosen).
3. Fork it in a separate GitHub repository and consume a package of ours (rejected by ADR 0005).

## Decision Outcome

Option 2, chosen by the maintainer. `main/vendor/mono-addins` holds the 1.4.1 sources (commit `ee62ae03`) of
`Mono.Addins`, `Mono.Addins.Setup`, `Mono.Addins.CecilReflector` and the upstream tests. The code is ours from now on:

- The three assemblies are SDK-style `net10.0` projects of `main/MonoDevelop.Linux.sln` and keep the identity of the
  packages: version 1.0.0.0, the `mono-addins.snk` public key (token `0738eb9f132ed756`) and the `InternalsVisibleTo`
  list. Compiled for .NET, the `NETFRAMEWORK` blocks stay out, as in the `netstandard2.0` assets used before, so the
  engine, the manifest format and the extension paths do not change.
- Every project references them with a `ProjectReference`; the packages leave `Directory.Packages.props`.
- Local patches are listed in `main/vendor/mono-addins/UPSTREAM.md`: the security warnings that ADR 0018 never
  baselines (MD5 → SHA-256 for the scan data checksum, XML deserialization without DTD, the formatter serialization
  constructor), and the paths of the tests.
- The upstream fixes after 1.4.1 are applied, one commit each, with the upstream author and an `Upstream:` line.
- The upstream tests run as `Mono.Addins.Tests` in the test lanes. The ones that fail on upstream 1.4.1 built for .NET
  too are quarantined (T156 in [future work](../future-work.md)).
- `Mono.Addins.Gui` (GTK2), `Mono.Addins.MSBuild`, `mautil`, the samples and the documentation are not vendored. The
  GTK3 add-in manager stays in `main/vendor/mono-addins-gui`.

Renaming the assemblies and the namespace (`Quark.Addins`) is a later decision: it changes the identity that the
manifests and the add-ins of other authors bind to.

### Consequences

- Good: CoreCLR bugs of the engine can be fixed here; the unreleased upstream fixes ship; the engine is tested in the
  gate.
- Bad: the engine is ours to maintain, with its baselines of legacy warnings and the quarantined tests.
- Neutral: the existing add-in registries are rescanned once, because the scan data checksum is now SHA-256.
