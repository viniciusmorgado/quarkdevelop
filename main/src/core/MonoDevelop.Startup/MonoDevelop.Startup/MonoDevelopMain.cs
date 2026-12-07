//
// IdeStartup.cs
//
// Author:
//   Lluis Sanchez Gual
//
// Copyright (C) 2014 Xamarin Inc (http://xamarin.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
// 
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Quark.Gtk;

namespace MonoDevelop.Startup
{
	public class MonoDevelopMain
	{
		[STAThread]
		public static int Main (string[] args)
		{
			// The SDK's MSBuild must be registered before any method that uses Microsoft.Build types is
			// compiled (ADR 0008), so IdeStartup runs in a separate, non-inlined method.
			MonoDevelop.Core.Assemblies.MSBuildRegistration.EnsureRegistered ();
			var userInterface = UserInterfaceOption.Take (ref args, Environment.GetEnvironmentVariable (UserInterfaceOption.EnvironmentVariable));
			switch (userInterface) {
			case UserInterfaceOption.Gtk:
				return RunGtk (args);
			case UserInterfaceOption.Modern:
				return RunModern (args);
			default:
				Console.Error.WriteLine ($"Unknown user interface '{userInterface}': use --ui=gtk or --ui=modern.");
				return 2;
			}
		}

		[MethodImpl (MethodImplOptions.NoInlining)]
		static int RunGtk (string[] args)
		{
			return GtkIdeStartup.Main (args);
		}

		[MethodImpl (MethodImplOptions.NoInlining)]
		static int RunModern (string[] args)
		{
			return Quark.Modern.ModernIdeStartup.Main (args);
		}
	}
}