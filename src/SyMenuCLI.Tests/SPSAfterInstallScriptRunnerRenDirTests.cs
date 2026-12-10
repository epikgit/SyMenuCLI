//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Infrastructure.Scripting;
using Xunit;

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Tests for the RenDir command of the script after install.
	/// The RenDir command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerRenDirTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerRenDirTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_RenDir_" + Guid.NewGuid().ToString("N"));
			_baseFolder = Path.Combine(_rootFolder, "App");
			Directory.CreateDirectory(_baseFolder);
		}

		public void Dispose()
		{
			try
			{
				Directory.Delete(_rootFolder, true);
			}
			catch
			{
			}
		}

		private static async Task<SPSAfterInstallScriptResult> RunScriptAsync(string baseFolder, string script)
		{
			SPSAfterInstallScriptRunner runner = new SPSAfterInstallScriptRunner();
			return await runner.RunAsync(baseFolder, script, true, CancellationToken.None);
		}

		private string CreateFolder(string relativePath)
		{
			string fullPath = Path.Combine(_baseFolder, relativePath);
			Directory.CreateDirectory(fullPath);
			return fullPath;
		}

		private string CreateFile(string relativePath, string content = "")
		{
			string fullPath = Path.Combine(_baseFolder, relativePath);
			Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
			File.WriteAllText(fullPath, content);
			return fullPath;
		}

		private bool FolderExists(string relativePath)
		{
			return Directory.Exists(Path.Combine(_baseFolder, relativePath));
		}

		private bool FileExists(string relativePath)
		{
			return File.Exists(Path.Combine(_baseFolder, relativePath));
		}

		private string Read(string relativePath)
		{
			return File.ReadAllText(Path.Combine(_baseFolder, relativePath));
		}

		[Fact]
		public async Task RenDir_SimpleRename()
		{
			CreateFile(Path.Combine("Folder", "a.txt"), "a");
			CreateFile(Path.Combine("Folder", "Sub", "b.txt"), "b");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenDir Folder FolderRenamed");

			Assert.Empty(result.Errors);
			Assert.False(FolderExists("Folder"));
			Assert.Equal("a", Read(Path.Combine("FolderRenamed", "a.txt")));
			Assert.Equal("b", Read(Path.Combine("FolderRenamed", "Sub", "b.txt")));
		}

		[Fact]
		public async Task RenDir_MovesSubFolderToRoot()
		{
			CreateFile(Path.Combine("Folder", "SubFolder", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenDir Folder\SubFolder SubFolder");

			Assert.Empty(result.Errors);
			Assert.True(FolderExists("Folder"));
			Assert.False(FolderExists(Path.Combine("Folder", "SubFolder")));
			Assert.Equal("a", Read(Path.Combine("SubFolder", "a.txt")));
		}

		[Fact]
		public async Task RenDir_MovesFolderIntoExistingSubFolder()
		{
			CreateFile(Path.Combine("Source", "a.txt"), "a");
			CreateFolder(Path.Combine("Parent", "Target"));

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenDir Source Parent\Target\Source");

			Assert.Empty(result.Errors);
			Assert.False(FolderExists("Source"));
			Assert.Equal("a", Read(Path.Combine("Parent", "Target", "Source", "a.txt")));
		}

		[Fact]
		public async Task RenDir_OverwritesExistingTargetFolder()
		{
			CreateFile(Path.Combine("Folder", "a.txt"), "new");
			CreateFile(Path.Combine("FolderRenamed", "a.txt"), "old");
			CreateFile(Path.Combine("FolderRenamed", "onlyInTarget.txt"), "old");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenDir Folder FolderRenamed");

			Assert.Empty(result.Errors);
			Assert.False(FolderExists("Folder"));
			Assert.Equal("new", Read(Path.Combine("FolderRenamed", "a.txt")));
			// The original engine deletes the whole target folder before the move, so files that exist only in the target are removed.
			Assert.False(FileExists(Path.Combine("FolderRenamed", "onlyInTarget.txt")));
		}

		[Fact]
		public async Task RenDir_ExistingTargetIsKeptWhenSourceIsMissing()
		{
			CreateFile(Path.Combine("FolderRenamed", "a.txt"), "old");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenDir Folder FolderRenamed");

			Assert.Empty(result.Errors);
			Assert.Equal("old", Read(Path.Combine("FolderRenamed", "a.txt")));
		}

		[Fact]
		public async Task RenDir_QuotedPathsWithSpaces()
		{
			CreateFile(Path.Combine("My Folder", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenDir ""My Folder"" ""My Renamed Folder""");

			Assert.Empty(result.Errors);
			Assert.False(FolderExists("My Folder"));
			Assert.Equal("a", Read(Path.Combine("My Renamed Folder", "a.txt")));
		}

		[Fact]
		public async Task RenDir_MissingSourceDoesNothingAndReportsNoError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenDir Missing MissingRenamed");

			Assert.Empty(result.Errors);
			Assert.False(FolderExists("Missing"));
			Assert.False(FolderExists("MissingRenamed"));
		}

		[Fact]
		public async Task RenDir_MissingSourceDoesNotStopTheScript()
		{
			string script = "RenDir Missing MissingRenamed\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.True(FolderExists("NewFolder"));
		}

		[Theory]
		[InlineData("RenDir Folder")]
		[InlineData("RenDir Folder FolderRenamed extra")]
		public async Task RenDir_WrongArgumentNumberReportsError(string script)
		{
			CreateFile(Path.Combine("Folder", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command RenDir expects 2 arguments instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.True(FolderExists("Folder"));
			Assert.False(FolderExists("FolderRenamed"));
		}

		[Theory]
		[InlineData(@"RenDir ..\Outside Inside")]
		[InlineData(@"RenDir Inside ..\Outside")]
		public async Task RenDir_PathEscapingTheRootReportsError(string script)
		{
			string outsideFolder = Path.Combine(_rootFolder, "Outside");
			Directory.CreateDirectory(outsideFolder);
			File.WriteAllText(Path.Combine(outsideFolder, "a.txt"), "outside");
			CreateFile(Path.Combine("Inside", "a.txt"), "inside");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The folder to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("outside", File.ReadAllText(Path.Combine(outsideFolder, "a.txt")));
			Assert.Equal("inside", Read(Path.Combine("Inside", "a.txt")));
			Assert.False(FolderExists("Outside"));
			Assert.False(Directory.Exists(Path.Combine(_rootFolder, "Inside")));
		}

		[Theory]
		[InlineData(@"RenDir ..\App2 Moved")]
		[InlineData(@"RenDir Inside ..\App2")]
		public async Task RenDir_SiblingFolderWithTheSamePrefixReportsError(string script)
		{
			// The sibling folder App2 starts with the same prefix as the base folder App,
			// but it is outside the application root folder.
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			File.WriteAllText(Path.Combine(siblingFolder, "a.txt"), "sibling");
			CreateFile(Path.Combine("Inside", "a.txt"), "inside");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The folder to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("sibling", File.ReadAllText(Path.Combine(siblingFolder, "a.txt")));
			Assert.Equal("inside", Read(Path.Combine("Inside", "a.txt")));
			Assert.False(FolderExists("Moved"));
		}

		[Fact]
		public async Task RenDir_MoveFailureReportsInternalError()
		{
			// A file with the target name makes Directory.Move fail.
			CreateFile(Path.Combine("Folder", "a.txt"), "a");
			CreateFile("FolderRenamed", "file");

			string script = "RenDir Folder FolderRenamed";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Single(result.Errors);
			Assert.StartsWith($"Script after install : error in '{script}'{Environment.NewLine}Internal error: ", result.Errors[0]);
			Assert.True(FolderExists("Folder"));
		}

		[Theory]
		[InlineData("RenDir Folder")]
		[InlineData(@"RenDir ..\App2 Moved")]
		[InlineData("RenDir Folder FolderRenamed")]
		public async Task RenDir_RealErrorStopsTheScript(string renDirLine)
		{
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			CreateFile(Path.Combine("Folder", "a.txt"), "a");
			CreateFile("FolderRenamed", "file");

			string script = renDirLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{renDirLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(FolderExists("NewFolder"));
		}
	}
}
