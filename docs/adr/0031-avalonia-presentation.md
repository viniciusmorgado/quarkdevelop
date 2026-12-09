# 0031 — Avalonia presentation layer in `main/src/ui/Quark.Modern`

- Status: Accepted
- Date: 2026-12-07

## Context and Problem Statement

[ADR 0030](0030-presentation-layer.md) moved the GTK presentation out of `MonoDevelop.Ide` so that a second user
interface could exist. A second interface, Quark.Modern, follows a new design (tokens, components and dark and light
prototypes) and is built on Avalonia. Measured against that goal, the IDE was still bound to GTK in several places:

- `MonoDevelop.Startup` called `GtkIdeStartup.Main` directly.
- The command declarations, with GTK default handlers among them, were in the `Quark.Gtk` manifest.
- `/MonoDevelop/Ide/Pads` was declared by `Quark.Gtk`, because `SolutionPadCodon` created a GTK tree.
- `IdeApp` needs an Xwt engine for images, fonts, `Invoke` and window wrapping.
- The add-ins that a C# IDE needs (`DotNetCore`, `PackageManagement`, `DesignerSupport`) referenced `Quark.Gtk`.

How should a second presentation run on the real `IdeApp`, with GTK kept and released next to it, without loading a
single GTK assembly?

## Considered Options

1. Replace the GTK presentation with Avalonia.
2. A separate Avalonia host with its own application model, sharing only `MonoDevelop.Core`.
3. A second root add-in, `Quark.Modern`, that implements `IPresentationLayer` next to `Quark.Gtk`, with the
   presentation selected at startup and the remaining GTK bindings removed from the shared layers.

## Decision Outcome

Option 3. Both presentations run the same `IdeApp`, services and add-ins; each user picks one at startup, and each
release publishes both.

- **Selection.** `MonoDevelop.Startup` reads `--ui=gtk|modern` or `QUARK_UI` (`UserInterfaceOption`); GTK is the
  default. Each path is a separate method, so the JIT of the Modern path never loads `Quark.Gtk`. Each presentation
  keeps its own add-in registry (`Cache/AddinRegistry-Modern` for Modern). A root add-in declares its presentation with
  `[assembly: AddinProperty ("PresentationLayer", "Gtk" | "Modern")]`; `AddinVariantFilter` disables the add-ins of
  the other presentation and, transitively, every add-in that depends on one of them, and records what it disabled in
  `variant-disabled-addins.txt` so that it can enable it again when the dependency goes away.
- **Neutral commands.** The command declarations are back in `MonoDevelop.Ide`, with the same paths and order. The
  default handlers and widgets that name a presentation class are registered through `/MonoDevelop/Ide/CommandHandlers`
  by each presentation. `scripts/check-manifests.cs` checks that every handler names a declared command.
- **Neutral pads.** `/MonoDevelop/Ide/Pads` and the `ProjectPad` node are declared by `MonoDevelop.Ide` again.
  `SolutionPadCodon` creates its content through `ISolutionPadHost`, so the node builders of the add-ins extend
  `/MonoDevelop/Ide/Pads/ProjectPad` without GTK, and Modern registers its pads with the same ids (`ProjectPad`,
  `ErrorListPad`, the output pads), so `TaskService` and `IPadService` work by id.
- **Split add-ins.** `DesignerSupport`, `PackageManagement` and `DotNetCore` keep their GTK-free code in the main
  assembly and move pads, dialogs, option panels and their handlers to a separate add-in, `X.Gtk`, in a `Gtk/` folder,
  built into the same add-in directory and depending on `Quark.Gtk`. `DotNetCore` depends on `CSharpBinding.Core`
  instead of `CSharpBinding`. The other add-ins with a user interface (`CSharpBinding`, `SourceEditor2`,
  `Refactoring`, `UnitTesting`, `VersionControl`, `Xml`, `AspNetCore`, `FSharpBinding` and others) stay
  GTK-only for now; in Modern the variant filter disables them.
- **Xwt engine.** `Quark.Modern.Drawing.AvaloniaEngine` is an Xwt `ToolkitEngineBackend` over the Avalonia dispatcher
  and Skia: it provides the image, font, desktop, window, image builder, drawing context and text layout backends
  that `IdeApp` and `ImageService` use, so stock icons composed by the Ide render without GTK.
- **Presentation.** `ModernPresentationLayer` implements the hosts of `IPresentationLayer` (main loop, dialogs, commands
  and keyboard, desktop, images, theme). `ModernWorkbench` is the shell: custom window chrome, the main menu built
  from the command manager, the main toolbar, docks, document tabs, the start page and the status bar. Its window and
  dock layout is stored under its own preference key, apart from the GTK workbench memento.
- **Design.** The colors, typography, spacing, heights and shadows of the token sheet are resources in
  `Theme/Tokens.axaml`, one theme dictionary per variant; `Theme/Controls.axaml` styles the components after the
  component sheet. The fonts are Inter and JetBrains Mono, embedded under the OFL.
- **Editor.** A Modern document controller, registered ahead of the GTK text editor, edits the Ide
  `TextBufferFileModel` through AvaloniaEdit, so dirty state, saving and the Roslyn open-document tracking come from
  the Ide. Highlighting, diagnostics, the breadcrumb and completion use Roslyn; the editor also has brace folding and
  a minimap. Opening a document at a line goes through a neutral `ICaretNavigator`.
- **Guards.** `scripts/check-assemblies.cs` checks the reference rules of every layer: `MonoDevelop.Core` and
  `MonoDevelop.Ide` reference neither GTK nor Avalonia, `Quark.Modern` references neither GTK nor `Quark.Gtk`,
  `Quark.Gtk` does not reference Avalonia, and the main assemblies of the split add-ins reference none of them. The
  Modern smoke test fails when a GTK assembly is loaded.
- **Release.** Each release publishes two Flatpaks from one template. GTK Legacy keeps the app id
  `io.github.viniciusmorgado.MonoDevelop`; Modern is `io.github.viniciusmorgado.MonoDevelop.Modern`, so both install
  side by side. A payload filter prunes the build to each edition: it starts from the edition's roots, follows
  assembly references and add-in dependencies, and keeps only the packages and native libraries that the remaining
  `deps.json` files reach. Modern ships without GTK#, `Xwt.Gtk3`, `Quark.Gtk` and the GTK-only add-ins; GTK Legacy
  ships without `Quark.Modern`, Avalonia, Skia and TextMate. `scripts/test-flatpak.cs` checks that the other
  presentation is not in the payload.
- **Runtime.** Both editions use `org.gnome.Platform//51` instead of `org.freedesktop.Platform`. `GnomePlatform`
  reads the `org.gnome.desktop.interface` GSettings schema, which only the GNOME runtime installs, and a user with
  both editions downloads one runtime. Modern asks for `--socket=x11`, because Avalonia has no Wayland backend yet.

### Consequences

- Good: the GTK presentation is unchanged and stays the default; users can move to Modern one release at a time.
- Good: the application layer and the split add-ins are checked to compile and load without GTK.
- Bad: two presentations to maintain, and add-ins that are GTK-only are missing from Modern until they are split.
- Bad: Modern runs on XWayland under a Wayland session.

**Amendment (2026-12-09): the debugger.** `Debugger` is split like the other add-ins, into a neutral add-in,
`Debugger.Gtk` and `Debugger.Modern`, so the Modern interface debugs with netcoredbg
([ADR 0032](0032-debugger-presentations.md)). Code editor extensions (`/MonoDevelop/Modern/CodeEditor/Extensions`),
layouts and command bars are part of the Modern shell.
