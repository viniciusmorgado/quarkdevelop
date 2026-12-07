
using System;
using Mono.Addins;
using Mono.Addins.Description;

[assembly:Addin ("Refactoring",
        Namespace = "MonoDevelop",
        Version = MonoDevelop.BuildInfo.Version,
        Category = "IDE extensions")]

[assembly:AddinName ("Refactoring Support")]
[assembly:AddinDescription ("Provides refactoring support to MonoDevelop")]

[assembly:AddinDependency ("Core", MonoDevelop.BuildInfo.Version)]
[assembly:AddinDependency ("Ide", MonoDevelop.BuildInfo.Version)]
[assembly:AddinDependency ("Quark.Gtk", MonoDevelop.BuildInfo.Version)]
[assembly:AddinDependency ("DesignerSupport", MonoDevelop.BuildInfo.Version)]
[assembly:AddinDependency ("SourceEditor2", MonoDevelop.BuildInfo.Version)]
// No dependency on the Cocoa/WPF TextEditor add-in (excluded on Linux, ADR 0012).
[assembly:AddinDependency ("RegexToolkit", MonoDevelop.BuildInfo.Version)]
