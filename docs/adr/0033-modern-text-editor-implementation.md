# 0033 — The Modern text editor implements the IDE editor abstraction

- Status: Accepted
- Date: 2026-12-10

## Context and Problem Statement

The IDE has a toolkit-neutral editor abstraction in `MonoDevelop.Ide`:
- `TextEditor`, the public editor object;
- `ITextEditorImpl`, 101 members plus `Dispose`, the contract that a concrete editor implements;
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
only in Modern, and both editors would drift apart. Option 2 implements one contract of 101 members, and every
feature written against it, existing or new, serves both interfaces.

- **Document model.** `ITextEditorFactory` also creates `ITextDocument`s. GTK creates them with the `TextDocument` of
  `core/Mono.TextEditor.Shared/Mono.TextEditor/Document`: about 5,400 lines over the Visual Studio `ITextBuffer`.
  It is a view over the buffer, not a copy. Its UI couplings are cut before it moves:
  - `TextDocument` calls `Gtk.Application.Invoke`, which becomes `Runtime.RunInMainThread`;
  - it holds the Cairo-drawn `TextLineMarker` and `TextSegmentMarker` and the `TagBasedSyntaxHighlighting` of
    `SourceEditor2`, which become interfaces implemented by each view;
  - `DocumentLine` and `DocumentUpdateRequest` reach `TextEditorData`, `MonoTextEditor` and `TextViewMargin`, and
    those members stay in `SourceEditor2`.

  The document model then moves from the shared project compiled into `SourceEditor2` to a neutral assembly, and both
  factories create the same documents from it.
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
- **Text view.** `TextEditor` asks the MEF export `ITextEditorInitializationService` for its Visual Studio
  `ITextView`. The only export casts the implementation to `SourceEditorView`, so Modern exports its own; exactly one
  loads per process. The Modern view implements `ITextView` over AvaloniaEdit with real `TextViewLines`, so the
  vendored `EditorOperationsImpl` provides `IEditorOperations`. The 13 members of `IMonoDevelopEditorOperations` that
  go beyond it, and undo, are written for Modern; AvaloniaEdit's own undo is switched off so that `TextDocument` keeps
  the only undo stack.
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

**Amendment, 2026-12-10: the document model of Modern.** Sizing the move showed that `TextDocument` is woven into
the GTK editor through its markers, folds, highlighting and line type, so cutting it loose would change the GTK editor
in many places at once. Modern instead gets `BufferTextDocument` in `MonoDevelop.Ide`: an `ITextDocument` over the
Visual Studio `ITextBuffer`, without markers, folds or highlighting, which belong to the view. It is a view over the
buffer, like `TextDocument`, and registers itself on the buffer the same way. The snapshot adapters that both need
(`SnapshotTextSource`, `SnapshotTextReader`, `SnapshotTextSourceVersion`) moved out of `TextDocument` into the same
neutral folder, so they exist once. Both documents pass the same contract tests (`TextDocumentTestBase` and
`ReadonlyTextDocumentTestBase`), which keeps them from drifting apart. `ModernEditorFactory` creates the documents
now; its editor methods throw `NotSupportedException` until `ModernTextEditorView` exists.

**Amendment, 2026-12-10: the first `ModernTextEditorView`.** The view exists behind the `QuarkModernTextEditorView`
feature switch: with it on, the factory of `ModernTextEditorController` offers no controller, so
`TextEditorViewContent` opens the files. Building it settled three points:

- **Undo.** The undo stack is the Visual Studio `ITextUndoHistory` of the buffer, not `TextDocument`'s, which Modern
  does not have. Typed characters, Return, Backspace, Delete and Tab go through the vendored `IEditorOperations`, so
  typing merges into one undo step as in the VS editor, and `OpenUndoGroup` of `BufferTextDocument` opens a
  transaction of that history. AvaloniaEdit's own undo stays off.
- **Editor platform exports.** The vendored operations and feature service import `ISmartIndentationService` and
  `ILoggingServiceInternal`, which `SourceEditor2` exported; they and the obscuring tip manager and the brace
  completion option hold no GTK code, so they moved to `MonoDevelop.Ide` and compose in both presentations.
- **Extensions.** The text editor's extension context loads only the extensions of enabled add-ins: opening and
  editing a file in Modern loads no GTK assembly (checked by the `modern-smoke-view` step of `scripts/ci.cs`).
- **Parity.** Since Modern implements `ITextEditorImpl`, `scripts/check-parity.cs` counts the editor extensions of
  `MonoDevelop.Ide` and their commands as present (the baseline went from 415 to 346 items). Until the switch becomes
  the default, users reach them only with the switch on.

**Amendment, 2026-12-10: the add-in split and the end of the switch.** Step 7 of the roadmap closed the
implementation:

- **Refactoring and CSharpBinding split.** Each became a neutral add-in plus a hidden `.Gtk` add-in in the same
  add-in folder (`MonoDevelop.Refactoring.Gtk`, `MonoDevelop.CSharpBinding.Gtk`), like DotNetCore and AspNetCore. The
  GTK parts (dialogs, option panels, the code generation window, the class outline, the pathed-document and GTK
  navigation extensions, the NUnit source finder) moved with `git mv`. The neutral add-ins load in Modern and
  `scripts/check-assemblies.cs` keeps them free of GTK.
- **Presenters.** The neutral code reaches its UI through `IRefactoringPresenter` (`/MonoDevelop/Refactoring/Presenters`).
  The GTK presenter keeps the old dialogs; without one, the default presenter asks the new name of a rename with
  `MessageService.GetTextResponse` and applies it, and reports that the Fix All preview is not available.
- **Tooltips.** The CSharpBinding tooltip providers derive from the neutral `TooltipItemProvider`; the GTK editor wraps
  them in `TooltipItemAdapter`, which builds the GTK window, so the providers carry no toolkit code.
- **Markup.** `SignatureMarkupCreator` keeps producing its markup string, now without Gdk colors (`HslColor` blending
  and `ToPangoString`). That string is the neutral model: GTK renders it with Pango and Modern with `MarkupText`
  over `TooltipMarkup`. A separate rich-text model was not needed.
- **Highlighting.** `TagBasedSyntaxHighlighting` moved to `MonoDevelop.Ide`; it reaches the line types through the
  internal `ISnapshotDocumentLine` and `IHighlightedTextViewLine`, which the GTK and the Modern lines implement.
- **Host extensions.** The Modern editor extensions of `/MonoDevelop/Modern/CodeEditor/Extensions` (the breakpoint
  margin, the debug line, the data tip and the exception card) run on `ModernTextEditorView` through
  `ICodeEditorHost`, and the view routes commands to them after itself.
- **The switch is gone.** `TextEditorViewContent` opens every text file in Modern. `ModernTextEditorController`, the
  old `CodeEditor` and its own Roslyn completion, classification, diagnostics and navigation were removed; the view
  took over the search panel, Go to Line, the context menu, the minimap and the breadcrumb. Go to Declaration, Find
  References and Rename are the neutral `RefactoryCommands` and `EditCommands`; Ctrl+click runs Go to Declaration.
  The `modern-smoke-editor` step of `scripts/ci.cs` replaces `modern-smoke-view` and checks completion with an
  import, signature help, quick info, `#region` folding, a moved line, Ctrl+click, Find References, Rename, comment
  and format.
- **Found on the way.**
  - C# completion reads `Editor.CaretOffset` on a background thread; the Modern caret now answers there with the
    position it last saw on the UI thread.
  - `ParameterInformationWindowManager` took the screen of `Xwt.MessageDialog.RootWindow`, which Modern does not have;
    it falls back to the window's screen and tolerates none.
  - `ModernMainLoop.Timeout` created its timer on the calling thread, so a reparse requested from a background
    thread never ran; timers now start on the UI thread.
  - Go to Declaration opened the target file with the project of the source file as its owner, and the document
    context only parses a file for its owner project, so the target stayed unparsed and Find References stayed
    disabled until the first edit. `ProjectOperations.JumpTo` now opens the file with the project that contains it.
    The bug was in the shared code, so GTK gets the fix too.

### Consequences

- Good: one contract for both interfaces; the CSharpBinding, Refactoring and Ide tests cover the features that
  Modern runs.
- Good: the GTK interface is unchanged. Its editor, factory and extensions are the same code.
- Bad: AvaloniaEdit has to cover the whole `ITextEditorImpl` model (markers, folding, link edit mode, overlays,
  virtual space), partly through our own renderers. Behaviour that the GTK editor gets from Mono.TextEditor has to be
  reproduced.
- Bad: during the change, two Modern editors exist, and the parity baseline falls only when the switch happens.
- Bad: the implementation also carries a command surface. Commands reach `ITextEditorImpl` before the extension
  chain, and the GTK view handles about 140 of them itself (search, scrollbar, issues and the `TextEditorCommands`).
- Bad: Modern registers no `ITextEditorFactory` today, and `TextEditorFactory` takes the first one without a null
  check. Paths that create documents for closed files (Roslyn changes across files, file templates, code templates)
  therefore cannot work in Modern until the factory lands, which is the first step of the implementation.
