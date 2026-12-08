//
// SlnxTests.cs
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

using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MonoDevelop.Core;
using NUnit.Framework;
using UnitTests;

namespace MonoDevelop.Projects
{
	[TestFixture]
	public class SlnxTests : TestBase
	{
		static readonly string[] DefaultConfigurations = { "Debug", "Release" };

		const string Slnx = "<Solution>\n  <Folder Name=\"/src/\">\n    <Project Path=\"dotnetcore-console/dotnetcore-sdk-console.csproj\" />\n  </Folder>\n</Solution>\n";

		static async Task<string> CreateSlnxAsync ()
		{
			var sample = Util.GetSampleProject ("dotnetcore-console", "dotnetcore-sdk-console.sln");
			var slnx = Path.ChangeExtension (sample, ".slnx");
			await File.WriteAllTextAsync (slnx, Slnx);
			return slnx;
		}

		[Test]
		public async Task AnSlnxIsASolutionWithItsFoldersAndProjects ()
		{
			var file = await CreateSlnxAsync ();

			Assert.IsTrue (Services.ProjectService.IsWorkspaceItemFile (file));
			using var solution = (Solution)await Services.ProjectService.ReadWorkspaceItem (Util.GetMonitor (), file);

			Assert.AreEqual ((FilePath)file, solution.FileName);
			var project = solution.FindProjectByName ("dotnetcore-sdk-console");
			Assert.IsNotNull (project);
			Assert.AreEqual ("src", project.ParentFolder.Name);
			Assert.AreSame (solution.RootFolder, project.ParentFolder.ParentFolder);
			CollectionAssert.IsSubsetOf (DefaultConfigurations, solution.Configurations.Cast<SolutionConfiguration> ().Select (c => c.Id).ToArray ());
		}

		[Test]
		public async Task SavingAnSlnxKeepsTheFormat ()
		{
			var file = await CreateSlnxAsync ();
			using (var solution = (Solution)await Services.ProjectService.ReadWorkspaceItem (Util.GetMonitor (), file)) {
				solution.RootFolder.AddItem (new SolutionFolder { Name = "docs" });
				await solution.SaveAsync (Util.GetMonitor ());
				Assert.AreEqual ((FilePath)file, solution.FileName);
			}

			var text = await File.ReadAllTextAsync (file);
			StringAssert.StartsWith ("<Solution>", text.TrimStart ('﻿'));
			StringAssert.Contains ("Name=\"/docs/\"", text);
			StringAssert.Contains ("dotnetcore-console/dotnetcore-sdk-console.csproj", text);

			using var reloaded = (Solution)await Services.ProjectService.ReadWorkspaceItem (Util.GetMonitor (), file);
			Assert.IsNotNull (reloaded.FindProjectByName ("dotnetcore-sdk-console"));
			Assert.IsTrue (reloaded.RootFolder.Items.OfType<SolutionFolder> ().Any (f => f.Name == "docs"));
		}
	}
}
