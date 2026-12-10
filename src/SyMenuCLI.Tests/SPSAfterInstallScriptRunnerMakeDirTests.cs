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
	/// Tests for the MakeDir command of the script after install.
	/// The MakeDir command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerMakeDirTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerMakeDirTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_MakeDir_" + Guid.NewGuid().ToString("N"));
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
		public async Task MakeDir_CreatesFolder()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "MakeDir NewFolder");

			Assert.Empty(result.Errors);
			Assert.True(DirExists("NewFolder"));
		}

		[Fact]
		public async Task MakeDir_CreatesNestedFoldersWithSpacesInQuotedPath()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"MakeDir ""New Folder\New Sub Folder""");

			Assert.Empty(result.Errors);
			Assert.True(DirExists(Path.Combine("New Folder", "New Sub Folder")));
		}

		[Fact]
		public async Task MakeDir_ExistingFolderIsNotAnErrorAndKeepsItsContent()
		{
			CreateFile(Path.Combine("Existing", "file.txt"), "content");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "MakeDir Existing\nMakeDir Other");

			Assert.Empty(result.Errors);
			Assert.Equal("content", Read(Path.Combine("Existing", "file.txt")));
			Assert.True(DirExists("Other"));
		}

		[Fact]
		public async Task MakeDir_BlankLinesAreIgnored()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "\nMakeDir A\n\n\nMakeDir B\n");

			Assert.Empty(result.Errors);
			Assert.True(DirExists("A"));
			Assert.True(DirExists("B"));
		}

		[Theory]
		[InlineData("MakeDir")]
		[InlineData("MakeDir A B")]
		public async Task MakeDir_WrongArgumentNumberReportsError(string script)
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command MakeDir expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.False(DirExists("A"));
		}

		[Theory]
		[InlineData(@"MakeDir ..\Outside")]
		[InlineData(@"MakeDir ..\App2\NewFolder")]
		public async Task MakeDir_FolderOutsideTheRootOrInSiblingFolderReportsError(string script)
		{
			// The sibling folder App2 starts with the same prefix as the base folder App,
			// but it is outside the application root folder.
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The folder to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.False(Directory.Exists(Path.Combine(_rootFolder, "Outside")));
			Assert.False(Directory.Exists(Path.Combine(siblingFolder, "NewFolder")));
		}

		[Fact]
		public async Task MakeDir_CreationFailureReportsInternalErrorAndStopsTheScript()
		{
			// A file with the folder name makes Directory.CreateDirectory fail.
			CreateFile("blocked", "file");

			string script = "MakeDir blocked\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Single(result.Errors);
			Assert.StartsWith($"Script after install : error in 'MakeDir blocked'{Environment.NewLine}Internal error: ", result.Errors[0]);
			Assert.False(DirExists("NewFolder"));
		}

		[Theory]
		[InlineData("MakeDir")]
		[InlineData(@"MakeDir ..\App2\NewFolder")]
		public async Task MakeDir_RealErrorStopsTheScript(string makeDirLine)
		{
			Directory.CreateDirectory(Path.Combine(_rootFolder, "App2"));

			string script = makeDirLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{makeDirLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(DirExists("NewFolder"));
		}
	}
}
