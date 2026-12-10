# 0033 — The Modern text editor implements the IDE editor abstraction

- Status: Accepted
- Date: 2026-12-10

## Context and Problem Statement

The IDE has a toolkit-neutral editor abstraction in `MonoDevelop.Ide`:
- `TextEditor`, the public editor object;
- `ITextEditorImpl`, about 86 members, the contract that a concrete editor implements;
- `ITextEditorFactory`, registered at `/MonoDevelop/Ide/Editor/EditorFactory`, which creates the documents and the
  editors;
- `TextEditorViewContent`, the document controller of the `TextEditor` factory, which runs the `TextEditorExtension`
  chain of `/MonoDevelop/Ide/TextEditorExtensions`.

All language features of the GTK interface are written against this abstraction as editor extensions, tooltip
providers and command handlers. That covers:
- the default editing commands, brace matching, block-structure folding, URL highlighting and tag comments in
  `MonoDevelop.Ide`;
- completion, parameter info, quick info, highlight usages, on-type formatting, indentation, navigation and code
  generation in `CSharpBinding`;
- quick fixes, analyzers and rename in `Refactoring`;
- the XML editor, DocFood and T4.

The only implementation is `SourceEditorView` in `SourceEditor2`, which draws with GTK and Cairo.

The Modern editor ([ADR 0031](0031-avalonia-presentation.md)) is a separate `CodeEditor` over AvaloniaEdit,
registered by its own controller factory (`ModernTextEditor`) ahead of `TextEditor`. It calls Roslyn directly for
classification, compiler diagnostics, completion, definitions, references and rename, in about 2,200 lines. None of
the extensions above runs in it. `scripts/check-parity.cs` counted, on 2026-12-10:
- 52 editor extensions and tooltip providers that Modern does not host;
- about 60 editor commands that only those extensions handle.

The roadmap ([modern-parity-roadmap.md](../modern-parity-roadmap.md)) asks for parity. How should the Modern
interface get the editor features of GTK?

## Considered Options

1. **Grow `CodeEditor` on Roslyn.** Reimplement each feature directly in Quark.Modern.
2. **Implement `ITextEditorImpl` and `ITextEditorFactory` in Modern over AvaloniaEdit.** The neutral
   `TextEditorViewContent` then becomes the Modern document controller, so the existing extensions run unchanged once
   their add-ins load in Modern.

## Decision Outcome

Option 2. Option 1 would duplicate about 25,000 lines of CSharpBinding, Refactoring and Xml features, each tested
only in Modern, and both editors would drift apart. Option 2 implements one contract of about 86 members, and every
feature written against it, existing or new, serves both interfaces.

- **Document model.** `ITextEditorFactory` also creates `ITextDocument`s. GTK creates them with the `TextDocument` of
  `core/Mono.TextEditor.Shared/Mono.TextEditor/Document`: about 5,400 lines over the Visual Studio `ITextBuffer`, of
  which one file uses GTK. The GTK-free document model moves from the shared project compiled into `SourceEditor2`
  to a neutral assembly. Both factories create the same documents from it.
- **Factory and view.** Quark.Modern registers `ModernEditorFactory` at `/MonoDevelop/Ide/Editor/EditorFactory`.
  The factory of the presentation that loads is the only one registered, because `SourceEditor2` does not load in
  Modern. `ModernTextEditorView` implements `ITextEditorImpl` over AvaloniaEdit:
  - **Document and caret.** The AvaloniaEdit document mirrors the `ITextBuffer` both ways, as `CodeEditor` does now.
    Caret, selection, block selection and the edit modes map to AvaloniaEdit, and positions convert through
    `Xwt.Point` and `Xwt.Rectangle`, which the Xwt engine of Modern provides.
  - **Markers, folding and overlays.** Text markers (squiggles, usages, search results, link mode) and
    `IFoldSegment`s map to AvaloniaEdit background renderers, line transformers and `FoldingManager`. Overlays are
    Avalonia adorners.
  - **Highlighting.** It goes through `SyntaxHighlightingService`, so Roslyn classification and the TextMate grammars
    come from the same providers as in GTK.
  - **Content.** The view and its controller expose the content interfaces that the neutral handlers use:
    `TextEditor`, `ITextView`, `IFoldable`, `IBookmarkBuffer`, `INavigable` and `IZoomable`.
- **Controller.** The neutral `TextEditor` factory and `TextEditorViewContent` serve Modern too. They provide the
  `DocumentContext`, the extension chain, the command routing and the content lookup. `ModernTextEditorController`
  and its factory are removed once the new view passes the Modern editor smoke. Until then, `ModernTextEditor` stays
  ahead of `TextEditor`, so users of the Flatpak never get a half-finished editor.
- **Current `CodeEditor` features.**
  - The parts that are presentation become part of `ModernTextEditorView` or Modern code editor extensions: the
    minimap, the breadcrumb, the theme mapping and the debugger margin of
    [ADR 0032](0032-debugger-presentations.md).
  - The parts that duplicate a neutral feature, such as Roslyn completion, diagnostics, definitions, references and
    rename, are removed when the CSharpBinding and Refactoring extensions that cover them load in Modern.
- **Popups.** The views of `ICompletionHost` are new Avalonia windows over the existing neutral models of
  `MonoDevelop.Ide.CodeCompletion`: the completion list and the parameter information. So is the tooltip window of
  the tooltip providers. These views throw `NotSupportedException` in Modern today. Quick-info markup comes from
  `SignatureMarkupCreator`, which writes Pango markup: it moves to a neutral rich-text model that each presentation
  renders.
- **Add-ins.** `SourceEditor2` keeps the GTK implementation. `CSharpBinding` and `Refactoring` are split like the
  debugger, into a neutral add-in plus `.Gtk`, with the neutral parts depending on neither `SourceEditor2` nor
  `Quark.Gtk`. `CSharpBinding.Core` stays the headless project-type add-in. `Xml`, `DocFood` and `TextTemplating`
  follow in later phases of the roadmap.
- **Guards.**
  - `scripts/check-assemblies.cs` adds the new neutral assemblies to the list that may reference neither GTK nor
    Avalonia.
  - `scripts/check-parity.cs` counts editor extensions and their commands only for a presentation that implements
    `ITextEditorImpl`, so the parity baseline falls as the implementation lands.
  - The Modern smoke gains an editor step: completion with an import, signature help, quick info, folding of a
    `#region`, Ctrl+click and a moved line.

### Consequences

- Good: one contract for both interfaces; the CSharpBinding, Refactoring and Ide tests cover the features that
  Modern runs.
- Good: the GTK interface is unchanged. Its editor, factory and extensions are the same code.
- Bad: AvaloniaEdit has to cover the whole `ITextEditorImpl` model (markers, folding, link edit mode, overlays,
  virtual space), partly through our own renderers. Behaviour that the GTK editor gets from Mono.TextEditor has to be
  reproduced.
- Bad: during the change, two Modern editors exist, and the parity baseline falls only when the switch happens.
