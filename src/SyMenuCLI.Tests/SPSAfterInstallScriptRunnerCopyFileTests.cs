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
	/// Tests for the CopyFile command of the script after install.
	/// The CopyFile command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerCopyFileTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerCopyFileTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_CopyFile_" + Guid.NewGuid().ToString("N"));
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
		public async Task CopyFile_SimpleCopy()
		{
			CreateFile("file1.exe", "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyFile file1.exe file2.exe");

			Assert.Empty(result.Errors);
			Assert.Equal("one", Read("file1.exe"));
			Assert.Equal("one", Read("file2.exe"));
		}

		[Fact]
		public async Task CopyFile_OverwritesExistingTarget()
		{
			CreateFile("file1.exe", "one");
			CreateFile("file2.exe", "two");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyFile file1.exe file2.exe");

			Assert.Empty(result.Errors);
			Assert.Equal("one", Read("file1.exe"));
			Assert.Equal("one", Read("file2.exe"));
		}

		[Fact]
		public async Task CopyFile_CopiesFileToRoot()
		{
			CreateFile(Path.Combine("Folder", "file1.exe"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyFile Folder\file1.exe file1.exe");

			Assert.Empty(result.Errors);
			Assert.Equal("one", Read(Path.Combine("Folder", "file1.exe")));
			Assert.Equal("one", Read("file1.exe"));
		}

		[Fact]
		public async Task CopyFile_CopiesFileIntoExistingSubFolder()
		{
			CreateFile("file1.exe", "one");
			Directory.CreateDirectory(Path.Combine(_baseFolder, "Target"));

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyFile file1.exe Target\file1.exe");

			Assert.Empty(result.Errors);
			Assert.Equal("one", Read("file1.exe"));
			Assert.Equal("one", Read(Path.Combine("Target", "file1.exe")));
		}

		[Fact]
		public async Task CopyFile_WildcardStarCopiesFilesToRootKeepingNames()
		{
			CreateFile(Path.Combine("pdfsam", "a.txt"), "a");
			CreateFile(Path.Combine("pdfsam", "b.exe"), "b");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyFile pdfsam\*.* *.*");

			Assert.Empty(result.Errors);
			Assert.Equal("a", Read(Path.Combine("pdfsam", "a.txt")));
			Assert.Equal("b", Read(Path.Combine("pdfsam", "b.exe")));
			Assert.Equal("a", Read("a.txt"));
			Assert.Equal("b", Read("b.exe"));
		}

		[Fact]
		public async Task CopyFile_WildcardQuestionMarkInSourceSelectsMatchingFiles()
		{
			CreateFile(Path.Combine("Folder", "file1.exe"), "1");
			CreateFile(Path.Combine("Folder", "file2.txt"), "2");
			CreateFile(Path.Combine("Folder", "other.txt"), "o");

			// The target mask keeps the character matched by '?' and adds "new" before the extension.
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyFile Folder\file?.* file?new.*");

			Assert.Empty(result.Errors);
			Assert.Equal("1", Read(Path.Combine("Folder", "file1.exe")));
			Assert.Equal("2", Read(Path.Combine("Folder", "file2.txt")));
			Assert.Equal("1", Read("file1new.exe"));
			Assert.Equal("2", Read("file2new.txt"));
			Assert.Equal("o", Read(Path.Combine("Folder", "other.txt")));
		}

		[Fact]
		public async Task CopyFile_WildcardMaskOfDocumentationExampleFollowsHelperResult()
		{
			// The RenFile documentation example "RenFile Folder\file?.* fileRenamed?.*" suggests fileRenamed1.exe,
			// but the original ResolveTargetFileNameWithWildcards drops the character matched by '?'
			// because the literal "Renamed" of the mask consumes it. CopyFile uses the same helper, so the result is fileCopied.exe.
			CreateFile(Path.Combine("Folder", "file1.exe"), "1");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyFile Folder\file?.* fileCopied?.*");

			Assert.Empty(result.Errors);
			Assert.Equal("1", Read(Path.Combine("Folder", "file1.exe")));
			Assert.Equal("1", Read("fileCopied.exe"));
			Assert.False(Exists("fileCopied1.exe"));
		}

		[Fact]
		public async Task CopyFile_QuotedPathsWithSpaces()
		{
			CreateFile(Path.Combine("My Folder", "my file.txt"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CopyFile ""My Folder\my file.txt"" ""my copied file.txt""");

			Assert.Empty(result.Errors);
			Assert.Equal("one", Read(Path.Combine("My Folder", "my file.txt")));
			Assert.Equal("one", Read("my copied file.txt"));
		}

		[Fact]
		public async Task CopyFile_MissingSourceDoesNothingAndReportsNoError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CopyFile missing.exe copied.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists("missing.exe"));
			Assert.False(Exists("copied.exe"));
		}

		[Fact]
		public async Task CopyFile_MissingSourceDoesNotStopTheScript()
		{
			string script = "CopyFile missing.exe copied.exe\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.True(Directory.Exists(Path.Combine(_baseFolder, "NewFolder")));
		}

		[Theory]
		[InlineData("CopyFile file1.exe")]
		[InlineData("CopyFile file1.exe file2.exe extra")]
		public async Task CopyFile_WrongArgumentNumberReportsError(string script)
		{
			CreateFile("file1.exe", "one");
			CreateFile("file2.exe", "two");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command CopyFile expects 2 arguments instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("one", Read("file1.exe"));
			Assert.Equal("two", Read("file2.exe"));
		}

		[Theory]
		[InlineData(@"CopyFile ..\outside.txt inside.txt")]
		[InlineData(@"CopyFile inside.txt ..\outside.txt")]
		public async Task CopyFile_PathEscapingTheRootReportsError(string script)
		{
			string outsideFile = Path.Combine(_rootFolder, "outside.txt");
			File.WriteAllText(outsideFile, "outside");
			CreateFile("inside.txt", "inside");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The file to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("outside", File.ReadAllText(outsideFile));
			Assert.Equal("inside", Read("inside.txt"));
			Assert.False(Exists("outside.txt"));
			Assert.False(File.Exists(Path.Combine(_rootFolder, "inside.txt")));
		}

		[Theory]
		[InlineData(@"CopyFile ..\App2\sibling.txt copied.txt")]
		[InlineData(@"CopyFile inside.txt ..\App2\copied.txt")]
		public async Task CopyFile_SiblingFolderWithTheSamePrefixReportsError(string script)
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
			Assert.StartsWith("The file to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("sibling", File.ReadAllText(siblingFile));
			Assert.Equal("inside", Read("inside.txt"));
			Assert.False(Exists("copied.txt"));
			Assert.False(File.Exists(Path.Combine(siblingFolder, "copied.txt")));
		}

		[Fact]
		public async Task CopyFile_CopyFailureReportsInternalError()
		{
			// A folder with the target name makes File.Copy fail.
			CreateFile("file1.exe", "one");
			Directory.CreateDirectory(Path.Combine(_baseFolder, "file2.exe"));

			string script = "CopyFile file1.exe file2.exe";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Single(result.Errors);
			Assert.StartsWith($"Script after install : error in '{script}'{Environment.NewLine}Internal error: ", result.Errors[0]);
			Assert.Equal("one", Read("file1.exe"));
		}

		[Theory]
		[InlineData("CopyFile file1.exe")]
		[InlineData(@"CopyFile ..\App2\sibling.txt copied.txt")]
		[InlineData("CopyFile file1.exe file2.exe")]
		public async Task CopyFile_RealErrorStopsTheScript(string copyFileLine)
		{
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			File.WriteAllText(Path.Combine(siblingFolder, "sibling.txt"), "sibling");
			CreateFile("file1.exe", "one");
			Directory.CreateDirectory(Path.Combine(_baseFolder, "file2.exe"));

			string script = copyFileLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{copyFileLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(Directory.Exists(Path.Combine(_baseFolder, "NewFolder")));
		}
	}
}
