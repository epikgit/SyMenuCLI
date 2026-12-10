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
	/// Tests for the DelFile command of the script after install.
	/// The DelFile command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerDelFileTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerDelFileTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_DelFile_" + Guid.NewGuid().ToString("N"));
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

		private static async Task<SPSAfterInstallScriptResult> RunScriptAsync(string baseFolder, string script, bool isNewInstall = true)
		{
			SPSAfterInstallScriptRunner runner = new SPSAfterInstallScriptRunner();
			return await runner.RunAsync(baseFolder, script, isNewInstall, CancellationToken.None);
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

		private bool DirExists(string relativePath)
		{
			return Directory.Exists(Path.Combine(_baseFolder, relativePath));
		}

		private string Read(string relativePath)
		{
			return File.ReadAllText(Path.Combine(_baseFolder, relativePath));
		}

		[Fact]
		public async Task DelFile_DeletesFile()
		{
			CreateFile("file1.exe", "one");
			CreateFile("file2.exe", "two");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile file1.exe");

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
			Assert.Equal("two", Read("file2.exe"));
		}

		[Fact]
		public async Task DelFile_DeletesFileInSubFolderWithQuotedPath()
		{
			CreateFile(Path.Combine("My Folder", "my file.txt"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"DelFile ""My Folder\my file.txt""");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("My Folder", "my file.txt")));
			Assert.True(DirExists("My Folder"));
		}

		[Fact]
		public async Task DelFile_WildcardStarDeletesMatchingFiles()
		{
			CreateFile(Path.Combine("Folder", "a.tmp"), "a");
			CreateFile(Path.Combine("Folder", "b.tmp"), "b");
			CreateFile(Path.Combine("Folder", "c.txt"), "c");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"DelFile Folder\*.tmp");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("Folder", "a.tmp")));
			Assert.False(Exists(Path.Combine("Folder", "b.tmp")));
			Assert.Equal("c", Read(Path.Combine("Folder", "c.txt")));
		}

		[Fact]
		public async Task DelFile_WildcardQuestionMarkDeletesMatchingFiles()
		{
			CreateFile("file1.exe", "1");
			CreateFile("file2.txt", "2");
			CreateFile("file10.txt", "10");
			CreateFile("other.txt", "o");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile file?.*");

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
			Assert.False(Exists("file2.txt"));
			Assert.Equal("10", Read("file10.txt"));
			Assert.Equal("o", Read("other.txt"));
		}

		[Fact]
		public async Task DelFile_WildcardDoesNotDeleteFolders()
		{
			CreateFile(Path.Combine("Data", "file.txt"), "file");
			CreateFile(Path.Combine("Data", "Sub", "a.txt"), "a");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"DelFile Data\*");

			Assert.Empty(result.Errors);
			Assert.False(Exists(Path.Combine("Data", "file.txt")));
			Assert.Equal("a", Read(Path.Combine("Data", "Sub", "a.txt")));
		}

		[Fact]
		public async Task DelFile_MissingFileDoesNothingAndDoesNotStopTheScript()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile missing.exe\nDelFile missing?.*\nMakeDir NewFolder");

			Assert.Empty(result.Errors);
			Assert.True(DirExists("NewFolder"));
		}

		[Fact]
		public async Task DelFile_OnFirstInstallDeletesTheFileOnNewInstall()
		{
			CreateFile("file1.exe", "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile file1.exe /onFirstInstall", true);

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
		}

		[Theory]
		[InlineData("DelFile file1.exe /onFirstInstall")]
		[InlineData("DelFile file1.exe /ONFIRSTINSTALL")]
		[InlineData("DelFile file?.exe /onFirstInstall")]
		public async Task DelFile_OnFirstInstallKeepsTheFileOnUpdateAndContinuesWithTheNextCommand(string delFileLine)
		{
			CreateFile("file1.exe", "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, delFileLine + "\nMakeDir NewFolder", false);

			Assert.Empty(result.Errors);
			Assert.Equal("one", Read("file1.exe"));
			Assert.True(DirExists("NewFolder"));
		}

		[Fact]
		public async Task DelFile_WithoutOnFirstInstallDeletesTheFileOnUpdate()
		{
			CreateFile("file1.exe", "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile file1.exe", false);

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
		}

		[Fact]
		public async Task DelFile_UnknownSecondArgumentIsIgnoredAndTheFileIsDeleted()
		{
			CreateFile("file1.exe", "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile file1.exe /other", false);

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.exe"));
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public async Task DelFile_MissingArgumentReportsError(bool isNewInstall)
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelFile", isNewInstall);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command DelFile expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal("Script after install : error in 'DelFile'", result.Errors[1]);
		}

		[Theory]
		[InlineData(@"DelFile ..\outside.txt")]
		[InlineData(@"DelFile ..\App2\sibling.txt")]
		[InlineData(@"DelFile ..\App2\sib*.txt")]
		public async Task DelFile_FileOutsideTheRootOrInSiblingFolderReportsError(string script)
		{
			string outsideFile = Path.Combine(_rootFolder, "outside.txt");
			File.WriteAllText(outsideFile, "outside");
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			string siblingFile = Path.Combine(siblingFolder, "sibling.txt");
			File.WriteAllText(siblingFile, "sibling");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The file to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("outside", File.ReadAllText(outsideFile));
			Assert.Equal("sibling", File.ReadAllText(siblingFile));
		}

		[Fact]
		public async Task DelFile_OnFirstInstallOnUpdateSkipsTheCommandBeforeThePathCheck()
		{
			// As in the original engine, on update the command is skipped before the path check, so no error is reported.
			string outsideFile = Path.Combine(_rootFolder, "outside.txt");
			File.WriteAllText(outsideFile, "outside");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"DelFile ..\outside.txt /onFirstInstall", false);

			Assert.Empty(result.Errors);
			Assert.Equal("outside", File.ReadAllText(outsideFile));
		}

		[Theory]
		[InlineData("DelFile")]
		[InlineData(@"DelFile ..\App2\sibling.txt")]
		public async Task DelFile_RealErrorStopsTheScript(string delFileLine)
		{
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			File.WriteAllText(Path.Combine(siblingFolder, "sibling.txt"), "sibling");

			string script = delFileLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{delFileLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(DirExists("NewFolder"));
		}
	}
}
