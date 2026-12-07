# 0030 — GTK presentation layer in `main/src/ui/Quark.Gtk`

- Status: Accepted
- Date: 2026-12-07

## Context and Problem Statement

`MonoDevelop.Ide` mixed the application layer of the IDE with its GTK 3 presentation. About 510 of its 1237 files
used GTK directly, and about 270 files of logic (project operations, the task service, the type system, templates,
completion) called GTK, directly or through types that carried it. Any second user interface would have had to
reference GTK, and a change to a widget could break logic that only needed a decision or a value. How should the IDE
separate what it decides from how it is drawn, without changing what the user sees?

## Considered Options

1. Keep the presentation in `MonoDevelop.Ide` and only document the boundary.
2. Move the GTK presentation to its own root add-in, `Quark.Gtk`, behind contracts declared in `MonoDevelop.Ide`.
3. Rewrite the presentation on another toolkit.

## Decision Outcome

Option 2. `MonoDevelop.Ide` is the application layer: logic, contracts, icons and data, with no reference to GTK.
`main/src/ui/Quark.Gtk` is the GTK 3 presentation: windows, dialogs, pads, widgets, docking, menus and toolbars, and the
GTK main loop. The IDE behaves as before; no other user interface is part of this decision.

- **Contracts.** `MonoDevelop.Ide.Presentation` declares the contracts that logic calls when it needs the user
  interface: the main loop, dialogs and prompts, the desktop, images and theme, completion, the editor, pads, the
  project operations, the execution modes and Find in Files. Each one has a static registry (`NativeX.Host`) that
  `NativeHosts.Initialize` fills from an `IPresentationLayer`. `Quark.Gtk.GtkPresentationLayer` implements it: it
  initializes GTK and Xwt, runs the main loop, applies the theme and registers the services. Every GTK primitive that
  logic used keeps the same call behind its contract, so the main loop keeps its priorities and order.
- **Neutral values.** `StockIconSize` replaces `Gtk.IconSize` (same numeric values), `Xwt.Drawing.Font` and
  `Xwt.Drawing.Color` replace the Pango and Cairo types in logic. Persisted formats do not change: font preferences stay
  Pango strings, and layouts and key bindings keep their ids.
- **Extension members.** The GTK members of types that stay in `MonoDevelop.Ide` (`Workbench.RootWindow`,
  `ImageService.GetIcon` with a `Gtk.IconSize`, `IdeTheme.InitializeGtk`, `Styles.DefaultFont` and others) became C# 14
  extension members in `Quark.Gtk`, with the same names, so add-ins keep their calls and gain a `using`. F# does not
  see C# 14 extension members and calls the neutral overloads.
- **Namespaces.** Only the moved types change namespace: `MonoDevelop.Components[.X]` becomes
  `Quark.Gtk.Components[.X]` and `MonoDevelop.Ide[.X]` becomes `Quark.Gtk[.X]`. Types that stay in `MonoDevelop.Ide`
  keep their names. The enums whose members are command ids (`WindowCommands`, `FileTabCommands`, `HelpCommands`,
  `BuildOutputCommands`) stay in `MonoDevelop.Ide` with their names, because the id of a command is the full name of its
  enum member, and manifests and saved key bindings refer to it. Pad ids stay as they were for the same reason.
- **Manifests.** Mono.Addins resolves a type named in a manifest only in the assemblies of the add-in that declares
  the node and of its dependencies. Every `<Extension>` block of `MonoDevelop.Ide` that names a moved class moved, whole,
  to the manifests of `Quark.Gtk` (`Quark.Gtk.addin.xml` and `ExtensionModel/*.addin.xml`), with the same path, so the
  order of its nodes is kept. Extension points stay in `MonoDevelop.Ide` unless a node type is a GTK class:
  `/MonoDevelop/Ide/Pads` and its node set are declared by `Quark.Gtk`, because `SolutionPadCodon` creates a GTK tree.
  An extension of `MonoDevelop.Ide` below a node that moved (the build output commands in
  `/MonoDevelop/Ide/Commands/Hidden`) moved with it, because the engine does not start an add-in that extends a node it
  cannot see.
  `scripts/check-manifests.cs` resolves every type named by the manifests against the assemblies each add-in can see,
  and every extension path against the extension points and nodes it can see.
- **Dependencies.** The add-ins and tests that use moved types reference `Quark.Gtk` and declare
  `[assembly:AddinDependency ("Quark.Gtk", ...)]`. `MonoDevelop.Ide` gives `InternalsVisibleTo` to `Quark.Gtk`, and
  `Quark.Gtk` repeats the friend list of `MonoDevelop.Ide`.
- **Resources.** An image that a moved class loads from its own assembly moved with the class and keeps its logical
  name. Images that `MonoDevelop.Ide` also registers as stock icons stay there and are linked into `Quark.Gtk`.
- **Guard.** `scripts/check-assemblies.cs` fails when `MonoDevelop.Core.dll` or `MonoDevelop.Ide.dll` references a GTK
  assembly (`GtkSharp`, `GdkSharp`, `GLibSharp`, `PangoSharp`, `CairoSharp`, `AtkSharp`, `GioSharp`, `Xwt.Gtk3`,
  `Mono.Addins.GuiGtk3`). The Xwt core stays in `MonoDevelop.Ide`, because it does not depend on a backend.
- **Tests.** Tests of moved widgets that need no IDE test host moved to `Quark.Gtk.Tests`. Tests that need the IDE
  test host of `IdeUnitTests` stay in `MonoDevelop.Ide.Tests` and reference `Quark.Gtk`.

### Consequences

- Good: `MonoDevelop.Ide` compiles and is checked without GTK; logic calls contracts named after the user action.
- Good: a second presentation can implement the same contracts without touching the application layer.
- Bad: add-ins with a user interface depend on two root add-ins, `Ide` and `Quark.Gtk`.
- Bad: moved files keep their upstream history only through `git log --follow`, and their namespaces differ from
  upstream MonoDevelop.
