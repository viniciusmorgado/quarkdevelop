# 0032 — Debugger split into a neutral add-in and one add-in per presentation

- Status: Accepted
- Date: 2026-12-09

## Context and Problem Statement

The IDE debugs .NET programs with netcoredbg over the Debug Adapter Protocol
([ADR 0016](0016-netcoredbg-debugging.md)). The engine add-ins (`MonoDevelop.Debugger.NetCoreDbg`,
`MonoDevelop.Debugger.VsCodeDebugProtocol`) and `Mono.Debugging` do not use GTK, but they depend on
`MonoDevelop.Debugger`, and that add-in depended on `Quark.Gtk`: about half of its files were GTK pads, dialogs and
visualizers, and `DebuggingService`, the command handlers and the initializer called GTK directly. In the Modern
interface ([ADR 0031](0031-avalonia-presentation.md)) the variant filter therefore disabled the debugger and, with it,
both engines, and the Modern Flatpak shipped without them.

How can the Modern interface debug, with the GTK interface unchanged?

## Considered Options

1. A second debugger add-in for Modern that copies the service and the command handlers.
2. Split `MonoDevelop.Debugger` like the other add-ins with a user interface: a neutral add-in with the service, the
   commands, the value model and the engines' contracts, and one add-in per presentation.

## Decision Outcome

Option 2.

- **Neutral add-in.** `MonoDevelop.Debugger` keeps `DebuggingService`, the command handlers, the execution mode, the
  breakpoint store, the `ObjectValueTreeViewController` over `IObjectValueTreeView`, the command bar `Debug` and the
  layout `Debug`. It references neither GTK nor Avalonia.
- **`IDebuggerPresenter`.** What the service asked of a user interface goes through one contract, registered at
  `/MonoDevelop/Debugging/Presenters`: the exception popup, the busy evaluator, breakpoint properties, the expression
  evaluator, watches, value visualizers, the Debug Application and Attach to Process dialogs, frames without source,
  disassembly and the accessibility announcement of Toggle Breakpoint. Without a registered presenter a logging one is
  used, so the service also runs in test hosts.
- **`MonoDevelop.Debugger.Gtk`.** The GTK pads, dialogs, visualizers, the GTK value tree, the disassembly and
  no-source views and the exception popup move there unchanged, in `MonoDevelop.Debugger/Gtk/`, built into the same
  add-in directory. `GtkDebuggerPresenter` reproduces the previous behaviour. `SourceEditor2` and `HexEditor` depend
  on it.
- **`MonoDevelop.Debugger.Modern`.** In `MonoDevelop.Debugger/Modern/`, depending on `Quark.Modern`:
  - a code editor extension (`/MonoDevelop/Modern/CodeEditor/Extensions`, a new extension point of `Quark.Modern`)
    adds the breakpoint margin, the execution line, the data tip and the exception card, and handles the editor's
    debugger commands (toggle, enable or disable and remove breakpoint, run to cursor, set next statement, add watch),
    because the default handlers work on `ITextView`, which the Modern editor is not;
  - the pads Locals, Watch, Call Stack, Breakpoints, Threads and Immediate, with the ids of the GTK pads, in the
    layout `Debug`. Locals, Watch and the data tip are an Avalonia list under the existing
    `ObjectValueTreeViewController`;
  - `ModernDebuggerPresenter`. Breakpoint properties, value visualizers, Attach to Process, Debug Application and
    disassembly are not in Modern yet: their commands say so.
- **Modern shell.** `CurrentLayout` takes effect (pads of a layout are docked only while it is current), and
  `ShowCommandBar ("Debug")` shows Continue, Pause and the step commands in the toolbar. The code editor reports line
  count changes to the text editor service, which moves the breakpoints.
- **Data tips in Modern** take the expression under the pointer from the Roslyn syntax tree (a variable, `this` or a
  member chain; method calls and assignments are not evaluated). `CSharpBinding`, which has the GTK resolver, is
  GTK-only.
- **Guards.** `scripts/check-assemblies.cs` checks that `MonoDevelop.Debugger` and the engines reference neither GTK
  nor Avalonia, and that `MonoDevelop.Debugger.Modern` references no GTK assembly. The Modern smoke test with
  `MD_SMOKE_DEBUG=1` sets a breakpoint, debugs to it, reads Locals, the call stack and a data tip, steps over and runs
  to the end. With `MD_SMOKE_DEBUG_URL` (and `MD_SMOKE_RUN_PROJECT`, `MD_SMOKE_DEBUG_LINE`) it debugs a web project: an
  HTTP request hits the breakpoint in an endpoint, the response arrives after Continue, and Stop ends the session.
- **Flatpaks.** Both editions ship netcoredbg in `/app/lib/netcoredbg`, linked from `/app/bin`, from the release pinned
  by `scripts/setup.cs` (linux-amd64 and linux-arm64 archives, checked by SHA-256).

### Consequences

- Good: debugging in Modern uses the same service, engines and value model as GTK; a fix in them serves both.
- Good: the debugger and its engines are checked to load without GTK.
- Bad: one more pair of add-ins to keep in step; a presenter method added for one interface has to be implemented by
  the other.
- Bad: until they are built for Modern, breakpoint conditions and hit counts can only be edited in the GTK interface.
