namespace MonoDevelop.FSharp

open MonoDevelop.Components
open Quark.Gtk.Components
open MonoDevelop.Ide.Gui.Dialogs
open Quark.Gtk.Gui.Dialogs

type FSharpFormattingPolicyPanel() =
    inherit MimeTypePolicyOptionsPanel<FSharpFormattingPolicy>()
    let mutable policy = DefaultFSharpFormatting.policy
    let mutable panel  = None
    override __.CreatePanelWidget() =
        let widget = new FSharpFormattingPolicyPanelWidget()
        panel <- widget |> Some
        widget.Initialize()
        GtkControlExtensions.ToControl widget

    override __.LoadFrom(p : FSharpFormattingPolicy) =
        let formats = p.Formats |> function null -> ResizeArray<FSharpFormattingSettings>() | _ -> ResizeArray<FSharpFormattingSettings>(p.Formats)
        policy <- { p with DefaultFormat=p.DefaultFormat; Formats=formats }
        panel |> Option.iter (fun widget -> widget.SetFormat (policy))

    override __.GetPolicy() =
        panel |> Option.iter (fun widget -> widget.CommitPendingChanges ())
        policy
