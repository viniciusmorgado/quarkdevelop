//
// ModernTestSession.cs
//
// Copyright (c) 2026 MonoDevelop contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using MonoDevelop.Core;
using MonoDevelop.Ide;
using MonoDevelop.Ide.Presentation;
using NUnit.Framework;
using Quark.Modern.Drawing;

namespace Quark.Modern.Tests
{
	[SetUpFixture]
	public class ModernTestSession
	{
		static HeadlessUnitTestSession session;

		[OneTimeSetUp]
		public async Task StartAsync ()
		{
			session = HeadlessUnitTestSession.StartNew (typeof (HeadlessApplication));
			await session.Dispatch (InitializeRuntime, CancellationToken.None);
		}

		static void InitializeRuntime ()
		{
			var configRoot = Path.Combine (AppContext.BaseDirectory, "config");
			Directory.CreateDirectory (configRoot);
			Environment.SetEnvironmentVariable ("MONODEVELOP_PROFILE", configRoot);
			Environment.SetEnvironmentVariable ("MONO_ADDINS_REGISTRY", configRoot);
			Environment.SetEnvironmentVariable ("XDG_CONFIG_HOME", configRoot);
			using (var registry = new Mono.Addins.AddinRegistry (configRoot, AppContext.BaseDirectory))
				registry.Update (null);
			var presentation = new ModernPresentationLayer ();
			DispatchService.Initialize (presentation.CreateMainLoop ());
			NativeHosts.Initialize (presentation);
			Runtime.MainSynchronizationContext = new UiThreadContext ();
			Runtime.Initialize (true);
			Xwt.Application.InitializeAsGuest (typeof (AvaloniaEngine).AssemblyQualifiedName);
		}

		[OneTimeTearDown]
		public void Stop () => session?.Dispose ();

		public static Task<T> OnUiThreadAsync<T> (Func<T> action) => session.Dispatch (action, CancellationToken.None);

		public static Task<T> AwaitOnUiThreadAsync<T> (Func<Task<T>> action) => session.Dispatch (action, CancellationToken.None);
	}

	sealed class UiThreadContext : SynchronizationContext
	{
		public override SynchronizationContext CreateCopy () => this;

		public override void Post (SendOrPostCallback d, object state) => Dispatcher.UIThread.Post (() => d (state));

		public override void Send (SendOrPostCallback d, object state)
		{
			if (Dispatcher.UIThread.CheckAccess ())
				d (state);
			else
				Dispatcher.UIThread.Invoke (() => d (state));
		}
	}

	public class HeadlessApplication : Application
	{
		public override void Initialize ()
		{
			Styles.Add (new Avalonia.Themes.Fluent.FluentTheme ());
			Styles.Add (new Avalonia.Markup.Xaml.Styling.StyleInclude (new Uri ("avares://Quark.Modern.Tests")) {
				Source = new Uri ("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
			});
		}

		public static AppBuilder BuildAvaloniaApp () => AppBuilder.Configure<HeadlessApplication> ().UseSkia ().UseHeadless (new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
	}
}
