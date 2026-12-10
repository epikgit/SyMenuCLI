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
	/// Tests for the CopyDir command of the script after install.
	/// The CopyDir command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerCopyDirTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerCopyDirTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_CopyDir_" + Guid.NewGuid().ToString("N"));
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
		public async Task CopyDir_SimpleCopy()
		{
			CreateFile(Path.Combine("Folder1", "a.txt"), "a");
			CreateFile(Path.Combine("Folder1", "Sub", "b.txt"), "b");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyDir Folder1 Folder2");

			Assert.Empty(result.Errors);
			Assert.Equal("a", Read(Path.Combine("Folder1", "a.txt")));
			Assert.Equal("a", Read(Path.Combine("Folder2", "a.txt")));
			Assert.Equal("b", Read(Path.Combine("Folder2", "Sub", "b.txt")));
		}

		[Fact]
		public async Task CopyDir_CopiesSubFolderToRoot()
		{
			CreateFile(Path.Combine("Folder", "Folder1", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyDir Folder\Folder1 Folder2");

			Assert.Empty(result.Errors);
			Assert.Equal("a", Read(Path.Combine("Folder", "Folder1", "a.txt")));
			Assert.Equal("a", Read(Path.Combine("Folder2", "a.txt")));
		}

		[Fact]
		public async Task CopyDir_CopiesFolderIntoExistingSubFolder()
		{
			CreateFile(Path.Combine("Source", "a.txt"), "a");
			CreateFolder(Path.Combine("Parent", "Target"));

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyDir Source Parent\Target\Source");

			Assert.Empty(result.Errors);
			Assert.Equal("a", Read(Path.Combine("Source", "a.txt")));
			Assert.Equal("a", Read(Path.Combine("Parent", "Target", "Source", "a.txt")));
		}

		[Fact]
		public async Task CopyDir_OverwritesExistingTargetFolder()
		{
			CreateFile(Path.Combine("Folder1", "a.txt"), "new");
			CreateFile(Path.Combine("Folder2", "a.txt"), "old");
			CreateFile(Path.Combine("Folder2", "onlyInTarget.txt"), "old");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyDir Folder1 Folder2");

			Assert.Empty(result.Errors);
			Assert.Equal("new", Read(Path.Combine("Folder1", "a.txt")));
			Assert.Equal("new", Read(Path.Combine("Folder2", "a.txt")));
			// The original engine deletes the whole target folder before the copy, so files that exist only in the target are removed.
			Assert.False(FileExists(Path.Combine("Folder2", "onlyInTarget.txt")));
		}

		[Fact]
		public async Task CopyDir_ExistingTargetIsKeptWhenSourceIsMissing()
		{
			CreateFile(Path.Combine("Folder2", "a.txt"), "old");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyDir Folder1 Folder2");

			Assert.Empty(result.Errors);
			Assert.Equal("old", Read(Path.Combine("Folder2", "a.txt")));
		}

		[Fact]
		public async Task CopyDir_QuotedPathsWithSpaces()
		{
			CreateFile(Path.Combine("My Folder", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyDir ""My Folder"" ""My Copied Folder""");

			Assert.Empty(result.Errors);
			Assert.Equal("a", Read(Path.Combine("My Folder", "a.txt")));
			Assert.Equal("a", Read(Path.Combine("My Copied Folder", "a.txt")));
		}

		[Fact]
		public async Task CopyDir_MissingSourceDoesNothingAndReportsNoError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyDir Missing Copied");

			Assert.Empty(result.Errors);
			Assert.False(FolderExists("Missing"));
			Assert.False(FolderExists("Copied"));
		}

		[Fact]
		public async Task CopyDir_MissingSourceDoesNotStopTheScript()
		{
			string script = "CopyDir Missing Copied\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.True(FolderExists("NewFolder"));
		}

		[Theory]
		[InlineData("CopyDir Folder1")]
		[InlineData("CopyDir Folder1 Folder2 extra")]
		public async Task CopyDir_WrongArgumentNumberReportsError(string script)
		{
			CreateFile(Path.Combine("Folder1", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command CopyDir expects 2 arguments instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("a", Read(Path.Combine("Folder1", "a.txt")));
			Assert.False(FolderExists("Folder2"));
		}

		[Theory]
		[InlineData(@"CopyDir ..\Outside Inside")]
		[InlineData(@"CopyDir Inside ..\Outside")]
		public async Task CopyDir_PathEscapingTheRootReportsError(string script)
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
		[InlineData(@"CopyDir ..\App2 Copied")]
		[InlineData(@"CopyDir Inside ..\App2")]
		public async Task CopyDir_SiblingFolderWithTheSamePrefixReportsError(string script)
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
			Assert.False(FolderExists("Copied"));
		}

		[Fact]
		public async Task CopyDir_FailureInsideCopyHelperReportsNoErrorAndDoesNotStopTheScript()
		{
			// A file with the target name makes the creation of the target folder fail.
			// CopyFilesAndSubFromFolderToFolder catches its own exceptions and only writes them to the debug output,
			// so, as in the original engine, no error is reported and the script continues.
			CreateFile(Path.Combine("Folder1", "a.txt"), "a");
			CreateFile("Folder2", "file");

			string script = "CopyDir Folder1 Folder2\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal("a", Read(Path.Combine("Folder1", "a.txt")));
			Assert.Equal("file", Read("Folder2"));
			Assert.True(FolderExists("NewFolder"));
		}

		[Theory]
		[InlineData("CopyDir Folder1")]
		[InlineData(@"CopyDir ..\App2 Copied")]
		public async Task CopyDir_RealErrorStopsTheScript(string copyDirLine)
		{
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			CreateFile(Path.Combine("Folder1", "a.txt"), "a");
			CreateFile("Folder2", "file");

			string script = copyDirLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{copyDirLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(FolderExists("NewFolder"));
		}
	}
}
