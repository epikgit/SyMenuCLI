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
	/// Tests for the RenFile command of the script after install.
	/// The RenFile command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerRenFileTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerRenFileTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_RenFile_" + Guid.NewGuid().ToString("N"));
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

		private string CreateFile(string relativePath, string content = "")
		{
			string fullPath = Path.Combine(_baseFolder, relativePath);
			Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
			File.WriteAllText(fullPath, content);
			return fullPath;
		}

		private bool Exists(string relativePath)
		{
			return File.Exists(Path.Combine(_baseFolder, relativePath));
		}

		private string Read(string relativePath)
		{
			return File.ReadAllText(Path.Combine(_baseFolder, relativePath));
		}

		[Fact]
		public async Task RenFile_SimpleRename()
		{
			CreateFile("file1.exe", "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenFile file1.exe file2.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
			Assert.Equal("one", Read("file2.exe"));
		}

		[Fact]
		public async Task RenFile_OverwritesExistingTarget()
		{
			CreateFile("file1.exe", "one");
			CreateFile("file2.exe", "two");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenFile file1.exe file2.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
			Assert.Equal("one", Read("file2.exe"));
		}

		[Fact]
		public async Task RenFile_MovesFileToRoot()
		{
			CreateFile(Path.Combine("Folder", "file1.exe"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenFile Folder\file1.exe file1.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("Folder", "file1.exe")));
			Assert.Equal("one", Read("file1.exe"));
		}

		[Fact]
		public async Task RenFile_MovesAndRenamesFile()
		{
			CreateFile(Path.Combine("Folder", "file1.exe"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenFile Folder\file1.exe file2.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("Folder", "file1.exe")));
			Assert.Equal("one", Read("file2.exe"));
		}

		[Fact]
		public async Task RenFile_WildcardStarMovesFilesToRootKeepingNames()
		{
			CreateFile(Path.Combine("pdfsam", "a.txt"), "a");
			CreateFile(Path.Combine("pdfsam", "b.exe"), "b");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenFile pdfsam\*.* *.*");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("pdfsam", "a.txt")));
			Assert.False(Exists(Path.Combine("pdfsam", "b.exe")));
			Assert.Equal("a", Read("a.txt"));
			Assert.Equal("b", Read("b.exe"));
		}

		[Fact]
		public async Task RenFile_WildcardQuestionMarkInSourceSelectsMatchingFiles()
		{
			CreateFile(Path.Combine("Folder", "file1.exe"), "1");
			CreateFile(Path.Combine("Folder", "file2.txt"), "2");
			CreateFile(Path.Combine("Folder", "other.txt"), "o");

			// The target mask keeps the character matched by '?' and adds "new" before the extension.
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenFile Folder\file?.* file?new.*");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("Folder", "file1.exe")));
			Assert.False(Exists(Path.Combine("Folder", "file2.txt")));
			Assert.Equal("1", Read("file1new.exe"));
			Assert.Equal("2", Read("file2new.txt"));
			Assert.Equal("o", Read(Path.Combine("Folder", "other.txt")));
		}

		[Fact]
		public async Task RenFile_WildcardMaskOfDocumentationExampleFollowsHelperResult()
		{
			// The documentation example "RenFile Folder\file?.* fileRenamed?.*" suggests fileRenamed1.exe,
			// but the original ResolveTargetFileNameWithWildcards drops the character matched by '?'
			// because the literal "Renamed" of the mask consumes it. The result is fileRenamed.exe.
			CreateFile(Path.Combine("Folder", "file1.exe"), "1");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenFile Folder\file?.* fileRenamed?.*");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("Folder", "file1.exe")));
			Assert.Equal("1", Read("fileRenamed.exe"));
			Assert.False(Exists("fileRenamed1.exe"));
		}

		[Fact]
		public async Task RenFile_QuotedPathsWithSpaces()
		{
			CreateFile(Path.Combine("My Folder", "my file.txt"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RenFile ""My Folder\my file.txt"" ""my renamed file.txt""");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("My Folder", "my file.txt")));
			Assert.Equal("one", Read("my renamed file.txt"));
		}

		[Fact]
		public async Task RenFile_MissingSourceDoesNothingAndReportsNoError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RenFile missing.exe renamed.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists("missing.exe"));
			Assert.False(Exists("renamed.exe"));
		}

		[Theory]
		[InlineData("RenFile file1.exe")]
		[InlineData("RenFile file1.exe file2.exe extra")]
		public async Task RenFile_WrongArgumentNumberReportsError(string script)
		{
			CreateFile("file1.exe", "one");
			CreateFile("file2.exe", "two");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command RenFile expects 2 arguments instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("one", Read("file1.exe"));
			Assert.Equal("two", Read("file2.exe"));
		}

		[Theory]
		[InlineData(@"RenFile ..\outside.txt inside.txt", "outside.txt", "inside.txt")]
		[InlineData(@"RenFile inside.txt ..\outside.txt", "inside.txt", "outside.txt")]
		public async Task RenFile_PathEscapingTheRootReportsError(string script, string sourceName, string targetName)
		{
			string outsideFile = Path.Combine(_rootFolder, "outside.txt");
			File.WriteAllText(outsideFile, "outside");
			CreateFile("inside.txt", "inside");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("outside", File.ReadAllText(outsideFile));
			Assert.Equal("inside", Read("inside.txt"));
			if (sourceName == "inside.txt")
			{
				// The target is outside the root: it must not have been created by the move.
				Assert.False(Exists(targetName));
			}
		}

		[Theory]
		[InlineData(@"RenFile ..\App2\sibling.txt moved.txt")]
		[InlineData(@"RenFile inside.txt ..\App2\moved.txt")]
		public async Task RenFile_SiblingFolderWithTheSamePrefixReportsError(string script)
		{
			// The sibling folder App2 starts with the same prefix as the base folder App,
			// but it is outside the application root folder.
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			string siblingFile = Path.Combine(siblingFolder, "sibling.txt");
			File.WriteAllText(siblingFile, "sibling");
			CreateFile("inside.txt", "inside");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("sibling", File.ReadAllText(siblingFile));
			Assert.Equal("inside", Read("inside.txt"));
			Assert.False(Exists("moved.txt"));
			Assert.False(File.Exists(Path.Combine(siblingFolder, "moved.txt")));
		}

		[Theory]
		[InlineData("RenFile file1.exe")]
		[InlineData(@"RenFile ..\App2\sibling.txt moved.txt")]
		public async Task RenFile_RealErrorStopsTheScript(string renFileLine)
		{
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			File.WriteAllText(Path.Combine(siblingFolder, "sibling.txt"), "sibling");

			string script = renFileLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.Equal($"Script after install : error in '{renFileLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(Directory.Exists(Path.Combine(_baseFolder, "NewFolder")));
		}

		[Fact]
		public async Task RenFile_MissingSourceDoesNotStopTheScript()
		{
			string script = "RenFile missing.exe renamed.exe\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.True(Directory.Exists(Path.Combine(_baseFolder, "NewFolder")));
		}
	}
}
