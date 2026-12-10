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
	/// Tests for the RemoveDir command of the script after install.
	/// The RemoveDir command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerRemoveDirTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerRemoveDirTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_RemoveDir_" + Guid.NewGuid().ToString("N"));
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
		public async Task RemoveDir_RemovesFolderWithAllItsElements()
		{
			CreateFile(Path.Combine("Temp", "file.txt"), "one");
			CreateFile(Path.Combine("Temp", "Sub", "file2.txt"), "two");
			CreateFile("keep.txt", "keep");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RemoveDir Temp");

			Assert.Empty(result.Errors);
			Assert.False(DirExists("Temp"));
			Assert.Equal("keep", Read("keep.txt"));
		}

		[Fact]
		public async Task RemoveDir_QuotedPathWithSpaces()
		{
			CreateFile(Path.Combine("Temp Folder", "Sub Folder", "file.txt"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RemoveDir ""Temp Folder\Sub Folder""");

			Assert.Empty(result.Errors);
			Assert.False(DirExists(Path.Combine("Temp Folder", "Sub Folder")));
			Assert.True(DirExists("Temp Folder"));
		}

		[Fact]
		public async Task RemoveDir_WildcardQuestionMarkRemovesMatchingFolders()
		{
			CreateFile(Path.Combine("Dir1", "a.txt"), "a");
			CreateFile(Path.Combine("Dir2", "b.txt"), "b");
			CreateFile(Path.Combine("Directory", "c.txt"), "c");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RemoveDir Dir?");

			Assert.Empty(result.Errors);
			Assert.False(DirExists("Dir1"));
			Assert.False(DirExists("Dir2"));
			Assert.True(DirExists("Directory"));
		}

		[Fact]
		public async Task RemoveDir_WildcardStarRemovesTheSubFoldersAndKeepsTheFiles()
		{
			// The wildcard matches files and folders, but only the folders are removed.
			CreateFile(Path.Combine("Data", "Sub1", "a.txt"), "a");
			CreateFile(Path.Combine("Data", "Sub2", "b.txt"), "b");
			CreateFile(Path.Combine("Data", "file.txt"), "file");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"RemoveDir Data\*");

			Assert.Empty(result.Errors);
			Assert.False(DirExists(Path.Combine("Data", "Sub1")));
			Assert.False(DirExists(Path.Combine("Data", "Sub2")));
			Assert.Equal("file", Read(Path.Combine("Data", "file.txt")));
		}

		[Fact]
		public async Task RemoveDir_MissingFolderDoesNothingAndDoesNotStopTheScript()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RemoveDir Missing\nRemoveDir Missing?\nMakeDir NewFolder");

			Assert.Empty(result.Errors);
			Assert.True(DirExists("NewFolder"));
		}

		[Theory]
		[InlineData("RemoveDir")]
		[InlineData("RemoveDir A B")]
		public async Task RemoveDir_WrongArgumentNumberReportsError(string script)
		{
			CreateFile(Path.Combine("A", "file.txt"), "one");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command RemoveDir expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.True(DirExists("A"));
		}

		[Theory]
		[InlineData(@"RemoveDir ..\Outside")]
		[InlineData(@"RemoveDir ..\App2\Sibling")]
		[InlineData(@"RemoveDir ..\App2\Sib*")]
		public async Task RemoveDir_FolderOutsideTheRootOrInSiblingFolderReportsError(string script)
		{
			string outsideFolder = Path.Combine(_rootFolder, "Outside");
			Directory.CreateDirectory(outsideFolder);
			File.WriteAllText(Path.Combine(outsideFolder, "file.txt"), "outside");
			string siblingFolder = Path.Combine(_rootFolder, "App2", "Sibling");
			Directory.CreateDirectory(siblingFolder);
			File.WriteAllText(Path.Combine(siblingFolder, "file.txt"), "sibling");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The folder to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("outside", File.ReadAllText(Path.Combine(outsideFolder, "file.txt")));
			Assert.Equal("sibling", File.ReadAllText(Path.Combine(siblingFolder, "file.txt")));
		}

		[Theory]
		[InlineData("RemoveDir")]
		[InlineData(@"RemoveDir ..\App2\Sibling")]
		public async Task RemoveDir_RealErrorStopsTheScript(string removeDirLine)
		{
			Directory.CreateDirectory(Path.Combine(_rootFolder, "App2", "Sibling"));

			string script = removeDirLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{removeDirLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(DirExists("NewFolder"));
		}
	}
}
