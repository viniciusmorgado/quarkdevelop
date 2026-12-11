using Mono.Addins;

[assembly: AddinRoot ("Quark.Gtk",
	Namespace = "MonoDevelop",
	Version = MonoDevelop.BuildInfo.Version,
	CompatVersion = MonoDevelop.BuildInfo.CompatVersion,
	Category = "MonoDevelop Core")]

[assembly: AddinName ("Quark GTK")]
[assembly: AddinProperty ("PresentationLayer", "Gtk")]
[assembly: AddinDescription ("The GTK 3 user interface of the IDE")]

[assembly: AddinDependency ("Core", MonoDevelop.BuildInfo.Version)]
[assembly: AddinDependency ("Ide", MonoDevelop.BuildInfo.Version)]
