# Quark.Modern: roadmap to feature parity with GTK

- **Recorded:** 2026-12-09.
- **Goal:** every feature that the GTK interface offers today works in the Modern interface, so that Modern can become
  the default and GTK Legacy can follow a deprecation plan.
- **Baseline:** `feat/quark-modern` at the debugger work ([ADR 0032](adr/0032-debugger-presentations.md)).

## Where Modern stands

Modern runs the same `IdeApp`, services and neutral add-ins as GTK ([ADR 0031](adr/0031-avalonia-presentation.md)).
What is missing comes from four structural causes, not from many small gaps:

1. **The editor.** All language features of the GTK interface are `TextEditorExtension`s written against the neutral
   editor abstraction of `MonoDevelop.Ide` (`TextEditor`, `InternalExtensionAPI/ITextEditorImpl.cs`, about 86 members).
   The Modern `CodeEditor` (AvaloniaEdit, about 2,200 lines) does not implement that abstraction: it calls Roslyn
   directly. As a result, none of the existing extensions run in Modern. That includes the toolkit-neutral ones in
   `MonoDevelop.Ide`: default editing commands, brace matching, block-structure folding, URL highlighting and tag
   comments. The completion and parameter windows of `ICompletionHost` throw `NotSupportedException`
   (`Hosting/ModernHosts.cs`).
2. **GTK-bound add-ins.** `AddinVariantFilter` disables every add-in that depends on `Quark.Gtk`, and every add-in that
   depends on one of those. `SourceEditor2` is the root of most chains:
   `Refactoring → SourceEditor2`, `CSharpBinding → Refactoring, SourceEditor2, UnitTesting`,
   `VersionControl → SourceEditor2`, `Xml → SourceEditor2`, `AssemblyBrowser → CSharpBinding`.
   Only `DotNetCore`, `AspNetCore`, `PackageManagement`, `DesignerSupport` and `Debugger` are split into a neutral part
   and a presentation part.
3. **Options panels.** `IOptionsPanel` and every Preferences, Project Options and Solution Options panel live in
   `Quark.Gtk`. The neutral layer has only the extension nodes (`OptionsDialogSection`, `OptionsPanelNode`).
   Modern has no Preferences dialog, and the project and solution options are stubs.
4. **Command handlers and Xwt.** Many core commands get their handler only from the GTK command manifest
   (`Quark.Gtk/ExtensionModel/Commands.addin.xml`), so in Modern their menu items do nothing. Examples: Preferences,
   Recent Files, the document-tab commands, Ctrl+Tab, Go to File/Type and About. Modern also cannot host Xwt widgets
   or windows, so the few Xwt dialogs in neutral code cannot run there: NuGet license acceptance, solution closing,
   the new-solution run configuration and Git credentials.

**Already at parity, or close:**
- the main menu from the extension tree, the main toolbar with Run, Debug and Run With, and light and dark themes;
- New Project and New File, Find and Replace in Files, and quick search over files and commands;
- the Solution Explorer with the core node builders, the Error List, the Output and Search Results pads, and the
  start page;
- build, run and debug of .NET and ASP.NET Core projects. The debugger has its six pads, breakpoint margin, data tips
  and exception card.

## Principles

- **Reuse before rewrite.** A Modern feature takes the existing neutral model and services, and adds only the
  presentation. Code with no GTK in it moves to a neutral assembly with `git mv`; it is not copied.
- **One pattern for add-ins.** Each GTK-bound add-in is split as the debugger was:
  - a neutral main assembly;
  - `X.Gtk` in a `Gtk/` folder;
  - `X.Modern` in a `Modern/` folder.
  `scripts/check-assemblies.cs` enforces the rules for each new neutral assembly.
- **GTK stays unchanged.** In every phase, the GTK suite, smokes and warnings match the baseline. A worse result is
  a regression to fix before merging, never a quarantine.
- **Parity is measured, not estimated.** Phase 0 adds a parity report, and every phase lowers its numbers.

## Phase 0: parity tracking and decisions

Done on 2026-12-10.

- **Parity report** (`scripts/check-parity.cs`, CI step "Parity"). It enables for each presentation the add-ins that
  `AddinVariantFilter` enables, and compares what each one registers:
  - commands with a handler;
  - pads;
  - options panels;
  - document controllers;
  - run configuration editors;
  - editor extensions and tooltip providers.
  
  It also counts the Modern stubs (`Unavailable.Notify`, the Unavailable prompts, `NotSupportedException`). The check
  fails on a missing item that `main/msbuild/Linux/parity-baseline.txt` does not list, so the gap cannot grow. Run
  `-- --list` to see the items, and `-- --update` after closing some.

  **Baseline on 2026-12-10:** GTK registers 576 items and Modern 186. Modern misses 420:

  | Category | Missing |
  |---|---|
  | Commands | 248 |
  | Pads | 7 |
  | Options panels | 79 |
  | Document controllers | 4 |
  | Run configuration editors | 3 |
  | Editor extensions | 52 |
  | Stubs | 27 |
- **[ADR 0033](adr/0033-modern-text-editor-implementation.md): the Modern editor implements the IDE editor
  abstraction.** It adds an Avalonia `ITextEditorImpl` and `ITextEditorFactory`, and moves the GTK-free document
  model into a neutral assembly. The neutral `TextEditorViewContent` becomes the Modern document controller, so the
  existing extensions run unchanged.
- **[ADR 0034](adr/0034-neutral-options-panels.md): neutral options panels.** `IOptionsPanel`, a neutral
  `IOptionsDialog` and the GTK-free logic of the base panels move to `MonoDevelop.Ide`. Each presentation provides
  its dialogs and registers its panels under the same sections and ids.

## Phase 1: editor foundation

The largest phase; most of the later phases depend on it. [ADR 0033](adr/0033-modern-text-editor-implementation.md)
decides the approach. Sized on 2026-12-10, the work goes in this order, and every step ships on its own:

1. **Neutral document and factory, no view yet.** Modern registers an `ITextEditorFactory` whose
   `CreateNewDocument` works, over the neutral `BufferTextDocument` (ADR 0033, amendment). That alone unblocks file
   templates, code templates and Roslyn changes to closed files in Modern. Done on 2026-12-10.
2. **A minimal `ModernTextEditorView` behind a switch.** Load and save, dirty state, caret, selection, point and
   location conversion, scrolling. An `ITextView` over AvaloniaEdit with real `TextViewLines`, the Modern
   `ITextEditorInitializationService` export, `IEditorOperations` from the vendored implementation, and the content
   interfaces `IClipboardHandler`, `IUndoHandler` and `IZoomable`. Keys go to the extension chain.
   `TextEditorViewContent` becomes the controller when the switch is on, with the extensions of `MonoDevelop.Ide`
   only: default commands, brace matcher, folding, URLs, line separators and TextMate. Done on 2026-12-10:
   - the switch is the `QuarkModernTextEditorView` feature switch (`MD_FEATURES_ENABLED=QuarkModernTextEditorView`);
   - typing, Return, Backspace, Delete and Tab go through `IEditorOperations`, so undo is the VS undo history of the
     buffer, and the `EditSession` hooks, selection wrapping and the paste handler run as in GTK;
   - the selection broker follows the AvaloniaEdit caret and selection both ways;
   - syntax highlighting comes from the TextMate definitions and the editor theme, semantic highlighting on top;
   - the marker model and factory are in place (markers track their spans); they are drawn in step 3;
   - `IFoldSegment` over `FoldingManager` came early, from step 4;
   - the editor platform exports the vendored implementations import (smart indentation, editor logging, obscuring
     tips, the brace completion option) moved from `SourceEditor2` to `MonoDevelop.Ide`, so both presentations
     compose them;
   - `ICompletionWidget2` moved to step 5, with the windows that use it.
3. **Markers:** error and generic squiggles, gray-out, usages, URLs, line separators and the matched brace, as
   AvaloniaEdit renderers; message bubbles from the task list. Done on 2026-12-10:
   - one background renderer draws the segment and line markers with the colors of the editor theme, and a line
     transformer dims the gray-out spans;
   - the build errors and warnings of the file show as bubbles at the end of their line, following the
     "Show message bubbles" preference;
   - a click on a link marker activates it, Ctrl+click opens a URL, and the markers get their mouse events;
   - the smart tag (code action) marker is drawn with the code actions of phase 3.
4. **Folding and bookmarks:** `IFoldable` and `IBookmarkBuffer`. Done on 2026-12-10: Toggle Fold, Toggle All
   Folds and Fold Definitions work on the foldings the extensions set (their `FoldingType` is kept); bookmarks are
   line markers that follow the edits, shown in a margin left of the line numbers, with next, previous (both wrap)
   and clear.
5. **IntelliSense windows** (below), with `ICompletionWidget2`, a neutral `TooltipProvider` base and a neutral markup
   model. Done on 2026-12-10:
   - the view implements `ICompletionWidget2` (context, coordinates, completion text with the `|` caret marker, one
     undo step);
   - `ModernCompletionHost` creates Avalonia views for the IDE completion controller: the list (filtering, selection,
     categories, loading footer, preview entry), the declaration tooltip with its overloads, and parameter info; they
     are popups anchored in the editor, so they need no screen geometry;
   - `TooltipItemProvider` in `MonoDevelop.Ide` is the neutral base of the tooltip providers (the GTK
     `TooltipProvider` derives from it); the view shows quick info on hover for any `TooltipItem` whose item is a
     `TooltipInformation`, a string or an error;
   - `TooltipMarkup` in `MonoDevelop.Ide` parses the Pango markup of `TooltipInformation` into runs that Modern
     renders, until `SignatureMarkupCreator` produces the neutral model directly (step 7);
   - found on the way: `BufferTextDocument.OpenUndoGroup` threw (the VS undo history refuses an empty description),
     and `BasicServiceProvider` completed `GetService` before running the `WhenServiceInitialized` callbacks, so
     `IdeServices` could still be empty right after awaiting a service;
   - C# completion itself arrives with step 7, when CSharpBinding loads in Modern.
6. **Edit modes:** text link mode (rename, code fixes, templates), insertion mode, `EditSession` and overlays.
   Done on 2026-12-10:
   - text link mode: the links are drawn with the template colors of the theme, Tab and Shift+Tab move between them,
     Enter accepts and Esc cancels; an edit in one occurrence is copied to the others and to the links that depend on
     it; an edit outside the links ends the mode; the whole session is one undo step, and undo ends the mode first;
   - code templates: the view is the `ICodeTemplateHandler`, so a template opens the link mode on its variables and
     Enter puts the caret on `$end$`;
   - insertion mode: an arrow line marks the chosen point, a help panel shows the operation, Up and Down move, Enter
     accepts and Esc cancels;
   - `EditSession` and the overlays were already in place since step 2.
7. **The CSharpBinding and Refactoring split** (below). `TagBasedSyntaxHighlighting` first loses its casts to GTK line
   types. Then the switch becomes the default, and `ModernTextEditorController` with its factory is removed. Done on
   2026-12-10 (ADR 0033, last amendment):
   - `MonoDevelop.Refactoring` and `CSharpBinding` are neutral add-ins with hidden `.Gtk` companions, and load in
     Modern; their dialogs go through `IRefactoringPresenter`;
   - `TagBasedSyntaxHighlighting` lives in `MonoDevelop.Ide` and highlights C# in both interfaces;
   - the switch is gone: `ModernTextEditorView` opens every text file, the old `CodeEditor` was removed, and the
     debugger extensions, the search panel, Go to Line, the context menu, the minimap and the breadcrumb moved to the
     view;
   - the `modern-smoke-editor` CI step covers the exit list below plus Find References, Rename, comment and format.

The scope, by area:

- **`ITextEditorImpl` for Modern.** It covers:
  - caret, selection and text, with `LocationToPoint` and overlays;
  - text markers (squiggles, usages, search results) and folding through `IFoldable`;
  - `IBookmarkBuffer`, `INavigable`, `IZoomable` and `ISplittable` on the document controller.
  
  As a result, the toolkit-neutral handlers in `ViewCommandHandlers.cs` start working: case change, trailing
  whitespace, fold commands and bookmarks. So does `DefaultCommandTextEditorExtension`, with move or duplicate line,
  join lines, sub-word movement, complete statement and dynamic abbreviation.
- **Editor options from the IDE.** The editor reads `DefaultSourceEditorOptions`, `TextStylePolicy` and
  `.editorconfig` (`EditorConfigService`) for tab size, tabs or spaces, line endings, word wrap, whitespace, the ruler
  and indentation guides. It drops the hard-coded 4 spaces.
- **IntelliSense windows** for `ICompletionHost` in Avalonia:
  - the completion list, with Roslyn `GetChangeAsync`, suggestion mode, commit characters and MRU;
  - parameter info (signature help);
  - quick info tooltips.
- **Split `SourceEditor2`, `Refactoring` and `CSharpBinding`.**
  - The neutral parts are:
    - CSharpBinding: the indent engine and on-type formatting, the navigation handlers, `CSharpBraceMatcher`,
      `HighlightUsagesExtension`, `CSharpAmbience` and the completion and tooltip providers;
    - Refactoring: `RefactoringService` and the rename and diagnostic runners.
  - The GTK parts move to `.Gtk` add-ins, and `CSharpBinding` stops depending on `SourceEditor2`.
  - `SignatureMarkupCreator` loses its Pango markup in favour of a neutral rich-text model that both presentations
    render.
  - The Roslyn MEF exports of CSharpBinding and Refactoring load in Modern.
- **Features this brings to Modern:**
  - matching-bracket highlight and Go to Matching Brace;
  - Roslyn block-structure folding, with `#region`, usings and comments;
  - highlight usages and move to the next or previous usage;
  - on-type formatting, smart indentation and paste formatting;
  - quick info;
  - Ctrl+click Go to Definition, Go to Implementation and Go to Base;
  - Find Derived, Implementing, Overloads and Extension Methods;
  - caret-level navigation history;
  - next and previous error;
  - bookmarks, zoom and word wrap.
- **Navigate To.** QuickSearch reads the `SearchCategory` extension point, so it gains Types and Members
  (`RoslynSearchCategory`), Search Solution and NuGet packages. The GotoFile, GotoType and NavigateTo commands get
  Modern handlers.
- **Exit:**
  - the editor smoke runs completion with an import, signature help, quick info, folding of a `#region`, Ctrl+click
    and a move line;
  - the CSharpBinding and Refactoring tests run in the Modern variant;
  - the GTK suite matches the baseline.

## Phase 2: workbench essentials

**Progress, 2026-12-10.** Done:
- the options contract in `MonoDevelop.Ide`;
- `OptionsDialogModel`;
- the Preferences command in both interfaces;
- in Modern, the Visual Style, Author Information, Load/Save, Build and Errors and Warnings panels, with the same
  keys as GTK.

Default Policies still only reports that it is not available in Modern.

- **Options framework (ADR 0034) and the Preferences dialog.** Panels come in priority order:
  1. Text Editor (General, Markers and Rulers, Behavior), IntelliSense, Fonts, Key Bindings and Visual Style
     (theme and UI language);
  2. Load/Save, Build, Author Information, Tasks, External Tools and Standard Header;
  3. Code Formatting, with the C# and Text Style policies and the C# profile editor;
  4. Debugger, NuGet (General and Sources) and .NET Core SDK.
  
  Default Policies, Apply Policy and Export/Import Policy come along with the policy panels.
- **Project and Solution Options:**
  - General, Build, Output, Configurations and Configuration Mappings, Run Configurations (with the run
    configuration editors of Process, Assembly, DotNetCore and AspNetCore), Custom Commands and Assembly Signing;
  - the C# Compiler and Code Generation panels, from the CSharpBinding split;
  - the per-solution policies.
- **Commands whose handler only GTK has:**
  - Recent Files and Recent Solutions;
  - the document-tab menu: Close All, Close Others, Close to the Right, Pin, Reopen Closed and Copy Path;
  - Ctrl+Tab and Next/Previous Document, Ctrl+1 to 9, and the Window menu list;
  - File > New File;
  - Help, About (with the version information), Open Log Directory and Tip of the Day.
- **Project dialogs behind the presenter stubs:**
  - Edit References: assemblies, projects and packages;
  - Confirm Project Delete, with delete from disk;
  - Add External File: copy, move or link;
  - Include New Files;
  - Export Solution and File Format.
  
  The dirty-files close prompt gets its per-file checklist. A messages dialog and a multi-task progress dialog
  replace the status-bar fallbacks.
- **Xwt dialogs in neutral code** become presenter interfaces with GTK and Modern implementations. These are license
  acceptance, solution closing, the new-solution run configuration and Git credentials. Modern does not get an Xwt
  widget backend.
- **Status bar:**
  - error and warning counters with click-through;
  - the cancel button for the running operation;
  - status icons.
- **Exit:**
  - the parity report shows no command with a core-only GTK handler;
  - Preferences, Project Options and Solution Options open in Modern, and save the same keys and MSBuild properties as
    GTK (checked by tests that compare the files written).

## Phase 3: code actions and refactoring

- Quick fix and refactoring lightbulb (Alt+Enter), the Quick Fix context submenu, and Fix All with preview.
- Analyzer diagnostics in the editor: IDE analyzers, code style, Info and Hidden severities, unnecessary code faded.
  Also the Code Issues pad, Analyze Solution or Project, and the Source Analysis panels.
- Rename with preview and conflicts; Extract Method.
- The Roslyn dialogs: Change Signature, Extract Interface, Generate Type and Pick Members.
- Code generation (Alt+Insert) with insertion points; Remove and Sort Usings; package suggestions for unknown types.
- Code snippets: Tab expansion, link mode, Insert Template and Surround With, and the Code Snippets panel.
- DocFood: `///` expansion and Insert Documentation Comments.
- **Exit:**
  - the smoke applies a quick fix, an extract method and a snippet;
  - the Refactoring tests run in the Modern variant.

## Phase 4: .NET workflows

- **NuGet.**
  - The Manage NuGet Packages dialog: browse, installed, updates and consolidate, with Select Projects.
  - Add Package Source.
  - `PackageManagement.Gtk` stops depending on `Refactoring`, and `PackageManagement.Modern` registers the dialog
    presenter.
- **.NET Core and ASP.NET Core.**
  - `DotNetCore.Modern`: the Runtime Options panel and the SDK location panel. Migrate to New Format moves to neutral.
  - `AspNetCore.Modern`: Publish to Folder with publish profiles, and New Scaffolding. Scaffolding needs the Modern
    `RunWizard` host.
  - The commands declared only in the GTK manifest move to the neutral one.
- **Execution modes.** Run With custom parameters, the custom execution mode manager, the execution mode selector and
  Ctrl+Run prompting.
- **Unit testing.**
  - Split `UnitTesting`: the VsTest provider and `UnitTestService` leave the GTK code.
  - The Unit Tests and Test Results pads (the chart comes later), and Run and Debug of tests, all tests and failed
    tests.
  - Test markers in the editor, with Run, Debug and Select Test at Caret; Go to Failure, Rerun and Show Source.
  - The Unit Testing layout and the NUnit/VsTest options.
- **Exit:**
  - the Modern smoke adds a package to the warden-like Web fixture, publishes it to a folder, and runs and debugs one
    test from the editor marker.

## Phase 5: version control

- **Shell prerequisite:** multi-view documents. `ShellViewContainer` gets the view switcher, with tabs for Source,
  Changes, Blame and Log, and split modes. The diff and merge views are built on the Phase 1 editor.
- **Split** `VersionControl`, `VersionControl.Git` and `ChangeLogAddIn`: `VersionControlService`, the repositories and
  the commands leave the GTK code.
- **Features:**
  - status, and Review and Commit with the commit-dialog extensions;
  - Diff, Blame, Log and Merge views;
  - Revert, Add/Remove, Ignore, Update, Publish, Checkout and Create Patch, and Resolve Conflicts;
  - Git: Push, Pull and Fetch; Switch Branch; Manage Branches and Remotes; Merge, Rebase and Stash;
  - the solution-pad overlays;
  - the Version Control, Commit Message Style and Git options.
- **Exit:** the Modern smoke commits a change in a temporary repository, shows its diff and blame, and switches
  branches.

## Phase 6: shell depth

- **Docking:**
  - drag to re-dock, with placeholders;
  - floating pads and auto-hide bars;
  - nested pad groups and relative placements (`Right Bottom`; `Center` stops being mapped to Bottom);
  - pad tab indicators (working, errors, new data) and pad toolbars.
- **Layouts:** New Layout, the layout selector, and the pad arrangement saved per layout.
- **Document area:**
  - drag to reorder, tab overflow and tear-off;
  - side-by-side editors and Next/Previous Notebook;
  - Toggle Maximize.
- **Pads:**
  - the Solution Explorer: multiple selection, drag and drop, Cut/Copy/Paste, inline rename, Show All Files and the
    display options;
  - the Classes pad and the Task List (comments and user tasks);
  - the Toolbox, and an editable property grid in the Properties pad;
  - the Document Outline for any `IOutlinedDocument`, with sorting and caret sync;
  - the structured build output view;
  - Output: Stop, Pin and search; Search Results: Pin and multiple pads; Error List: columns and Copy.
- **Start page:** pin and remove recent items, the welcome options, and "show on startup".
- **Main toolbar:** run configuration and execution target selectors, configurations with platforms, and the build
  status area.
- **Exit:** the parity report shows no missing pad, and the dock and layout state round-trips through restarts (tested).

## Phase 7: debugger leftovers

- Breakpoint properties, with conditions, hit counts, tracepoints, and function and exception breakpoints. The icon
  margin menu: new breakpoint, properties, disable all and clear all.
- Value visualizers and preview visualizers, Attach to Process, Debug Application and Disassembly, plus the no-source
  view (browse for source).
- Pinned watches, the busy-evaluator and expression evaluator dialogs, and the Debugger options and Debug Source
  Files panels.
- **Exit:** the Modern debug smoke stops at a conditional breakpoint and attaches to a running process.

## Phase 8: other languages and tools

- **Highlighting and themes.** The TextMate grammar engine of `MonoDevelop.Ide.Editor.Highlighting`, or
  `AvaloniaEdit.TextMate`, already referenced. It covers TS, shell, YAML, C/C++, diff and others, plus the 13 editor
  color themes, theme import and language bundles.
- **Xml split:** XML completion with schemas, auto-closing tags, the path bar and outline, validation and XSLT, the
  formatter and policy, MSBuild project-file completion, and the XML Schemas panel.
- **Further splits:**
  - TextTemplating (T4);
  - the Regex Toolkit;
  - the Assembly Browser, which also gives Go to Definition into metadata;
  - the Hex editor;
  - Gettext;
  - Packaging (NuGet package project options);
  - F# Interactive and the F# panels, after T154.
- Printing and print preview, the add-in manager, and the remaining About and Help items.
- **Exit:** every add-in of the solution loads in Modern, or is recorded in this document as GTK-only by decision.

## Phase 9: close-out

- The parity report is at zero, or each remaining item has a recorded decision.
- Accessibility of the Modern shell and editor, with screen reader checks, and a Modern replacement for the GTK
  AutoTest automation used by GUI tests.
- Wayland: it depends on Avalonia's backend and is tracked apart. Until then, Modern runs on XWayland.
- An ADR that makes Modern the default interface, with the deprecation plan for GTK Legacy (release notes and
  `BREAKING-CHANGES.md`).

## Order and dependencies

| Phase | Depends on | Size (GTK lines it replaces or adapts) |
|---|---|---|
| 0. Tracking and ADRs | none | small |
| 1. Editor foundation | 0 | XL: SourceEditor2 48.7k, CSharpBinding 40k, Refactoring 16k (mostly reused) |
| 2. Workbench essentials | 0 (Preferences needs ADR 0034) | L: about 70 panels and 30 dialogs |
| 3. Code actions and refactoring | 1 | L: about 9k |
| 4. .NET workflows | 1 (CSharpBinding split), 2 (panels, wizard host) | L: NuGet.Gtk 4k, UnitTesting 8.4k, DotNetCore/AspNetCore.Gtk 2.6k |
| 5. Version control | 1 (diff/merge views), 2 (panels) | XL: VersionControl 19.2k, Git 8.3k |
| 6. Shell depth | 2 | L: docking 8.5k, notebook 3.2k |
| 7. Debugger leftovers | 1, 2 | M: from Debugger.Gtk 14.7k |
| 8. Other languages and tools | 1 | XL: Xml 13.6k, F# 14.2k, others about 30k |
| 9. Close-out | all | M |

Phases 2 and 6 touch only the shell, so they can run in parallel with phase 1. Phases 3, 4 and 5 can run in parallel
once phase 1 is done.

For daily C# and ASP.NET Core work, the order of value is 1, then 2, then 4 (NuGet and tests), then 3.
