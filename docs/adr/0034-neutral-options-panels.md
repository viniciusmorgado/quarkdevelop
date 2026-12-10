# 0034 — Options panels with a neutral contract and one implementation per presentation

- Status: Accepted
- Date: 2026-12-10

## Context and Problem Statement

The Preferences, Default Policies, Project Options and Solution Options dialogs are trees of panels from extension
points. Those points are `/MonoDevelop/Ide/GlobalOptionsDialog`, `/MonoDevelop/ProjectModel/Gui/ItemOptionPanels`,
`/MonoDevelop/ProjectModel/Gui/DefaultPolicyPanels` and `/MonoDevelop/ProjectModel/Gui/MimeTypePolicyPanels`.
`MonoDevelop.Ide` declares the points and their node types (`OptionsDialogSection`, `OptionsPanelNode`). Everything
else lives in `Quark.Gtk`:
- the panel contract `IOptionsPanel`, whose `Initialize` takes the GTK `OptionsDialog`;
- the base classes `OptionsPanel`, `ItemOptionsPanel` and `MultiConfigItemOptionsPanel`;
- the dialogs, and the extension that instantiates a panel from its node.

The panels themselves are GTK widgets, often Stetic-generated, with their settings logic inside the widget code.

In the Modern interface ([ADR 0031](0031-avalonia-presentation.md)):
- the Preferences command has no handler;
- the project, solution and item options presenters are stubs;
- the 79 panels that GTK registers are all missing (`scripts/check-parity.cs`, 2026-12-10).

Add-ins that are split into a neutral part and a `.Gtk` part already register their panels from the `.Gtk` manifest,
so in Modern those panels are lost with it.

How can both interfaces show the same options, with the same sections and the same saved settings, without a
GTK dependency in the neutral layers?

## Considered Options

1. **Modern-only option dialogs**, with their own extension points.
2. **One contract for both.** The contract moves to `MonoDevelop.Ide`; each presentation provides the dialogs, and
   each presentation registers its panel classes under the same sections and ids.
3. **Generated panels.** Describe each option declaratively in the neutral layer, and generate both GTK and Avalonia
   panels from the description.

## Decision Outcome

Option 2. Option 1 would fork the extension points that every add-in uses, and the two sets of sections would drift.
Option 3 fits simple preference pages, but not the many panels with custom editors: run configurations, configuration
mappings, policies, key bindings, NuGet sources and the C# formatting profile. It would also rewrite the GTK panels,
which must stay unchanged.

- **Contract in `MonoDevelop.Ide`.** `IOptionsPanel` moves to `MonoDevelop.Ide.Gui.Dialogs`, with the same members.
  `Initialize` takes a neutral `IOptionsDialog` instead of the GTK `OptionsDialog`. That interface exposes what the
  panels use from the dialog: `DataObject`, `ExtensionContext`, `ModifiedObjects`, `GetPanel<T>` and `SelectPanel`.
  - `CreatePanelWidget` keeps returning `MonoDevelop.Components.Control`, which wraps a GTK widget in GTK and an
    Avalonia control in Modern, as pads do.
  - The GTK `OptionsDialog` implements `IOptionsDialog`, so the GTK panels change only their `using` directives.
  - The instantiation in `OptionsPanelNodeGtk.cs` becomes a neutral `CreatePanel` on `OptionsPanelNode`.
- **Base classes.** The GTK-free logic of `OptionsPanel`, `ItemOptionsPanel` and `MultiConfigItemOptionsPanel` moves
  to `MonoDevelop.Ide`: the data object, the configuration and platform selection, and the apply to every selected
  configuration. Only the widget code stays in `Quark.Gtk`.
- **Dialogs per presentation.**
  - `IDialogHost` gains `ShowOptionsDialog (string extensionPath, object dataObject, string panelId)` for the global
    and policy dialogs. The Preferences, Default Policies, Apply Policy and Export/Import Policy handlers move to
    `MonoDevelop.Ide` and call it.
  - The project, solution and item options keep their prompts in `IProjectOperationsPresenter`.
  - The Modern dialogs follow the design tokens and components. They show the section tree with a search box,
    configuration and platform selectors for item options, and validate and apply each panel in tree order, as GTK
    does.
- **Registration.** A panel node names a class of its presentation. So the panels of a neutral add-in go into that
  add-in's `.Gtk` and `.Modern` manifests, with the same `id` and section path.
  - A section that only groups panels (no class) stays in the neutral manifest, so the tree is the same in both
    interfaces.
  - A Modern panel that is not written yet leaves its section out of Modern, and `scripts/check-parity.cs` lists it
    as missing.
- **Settings logic.** When a GTK panel computes or validates settings beyond reading and writing properties, that
  logic moves into a neutral model class that both panels use. Examples: run configurations, configuration mappings,
  the C# formatting policy and NuGet sources. A Modern panel never copies GTK logic. The model classes get unit
  tests. Each Modern panel gets a test that it writes the same preference keys or MSBuild properties as the GTK
  panel for the same input.
- **Order of work.** It follows phase 2 of the [roadmap](../modern-parity-roadmap.md): text editor, fonts, key
  bindings and visual style; then load/save, build, author, tasks, external tools and standard header; then
  formatting policies; then debugger, NuGet and .NET Core. Project options come with the build, output,
  configurations and run configuration panels first.

**Amendment, 2026-12-10.** The neutral `OptionsDialogModel` (in `MonoDevelop.Ide.Gui.Dialogs`) holds the logic of the
dialog: the section tree, panel creation, `IsVisible`, `replaces`, validation, apply and the last selected panel. The
Modern dialog renders it, and its tests run without a UI. It reads the global options from the add-in engine itself,
not from a new context of `AddinManager.CreateExtensionContext`: a new context still returned the extensions of
add-ins that the presentation filter had disabled, so the Modern Preferences loaded `Quark.Gtk`. The Modern smoke
(`MD_SMOKE_PREFERENCES`) checks that no GTK assembly loads. Project and solution options, whose panels register
conditions in their context, need a context that honours the filter before they come to Modern.

### Consequences

- Good: one set of extension points, sections and ids. A user who switches interface sees the same settings in the
  same places, and add-ins keep one registration model.
- Good: the settings logic is tested once, in the neutral layer.
- Bad: every panel has two widget implementations, and a new panel needs both before parity holds. The parity
  report counts each missing Modern panel until it exists.
- Bad: the contract change touches every GTK panel's `using` directives and the panels that call the GTK dialog
  directly. These changes are mechanical, and the GTK suite and smokes check them.
