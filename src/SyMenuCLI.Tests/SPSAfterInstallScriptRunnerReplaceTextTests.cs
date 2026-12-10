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
	/// Tests for the ReplaceText command of the script after install.
	/// The ReplaceText command follows the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerReplaceTextTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerReplaceTextTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_ReplaceText_" + Guid.NewGuid().ToString("N"));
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

		private string Nl(string text)
		{
			return text.Replace("\n", Environment.NewLine);
		}

		[Fact]
		public async Task ReplaceText_ReplacesTheLineThatStartsWithTheFirstLine()
		{
			CreateFile("file1.ini", "a=1\nb=2\nc=3\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\nb=\nb=99");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("a=1\nb=99\nc=3\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_ReplacesTheWholeLineAndEveryMatchingLine()
		{
			CreateFile("file1.ini", "path=C:\\one\nother=1\npath=C:\\two\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\npath=\npath=.\\data");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("path=.\\data\nother=1\npath=.\\data\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_MatchIsCaseInsensitive()
		{
			CreateFile("file1.ini", "Path=1\nother=2\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\nPATH\npath=3");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("path=3\nother=2\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_LinesAreNotTokenizedAndKeepTheirSpacesAndQuotes()
		{
			CreateFile("file1.ini", "key  =  \"old value\"\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\nkey  =\nkey  =  \"new value\"  # not a comment");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("key  =  \"new value\"  # not a comment\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_FirstLineStartingWithHashIsNotAComment()
		{
			CreateFile("file1.ini", "#x=1\ny=2\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\n#x\n#x=2");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("#x=2\ny=2\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_NoMatchingLineRewritesTheFileUnchanged()
		{
			CreateFile("file1.ini", "a=1\nb=2");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\nz=\nz=9");

			Assert.Empty(result.Errors);
			// The file is rewritten line by line, so the last line gets the line terminator.
			Assert.Equal(Nl("a=1\nb=2\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_QuotedPathWithSpaces()
		{
			CreateFile(Path.Combine("My Folder", "my file.ini"), "a=1\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText \"My Folder\\my file.ini\"\na=\na=2");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("a=2\n"), Read(Path.Combine("My Folder", "my file.ini")));
		}

		[Fact]
		public async Task ReplaceText_ScriptContinuesAfterTheReplacement()
		{
			CreateFile("file1.ini", "a=1\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\na=\na=2\nMakeDir Exists");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("a=2\n"), Read("file1.ini"));
			Assert.True(DirExists("Exists"));
		}

		[Fact]
		public async Task ReplaceText_TwoConsecutiveReplacements()
		{
			CreateFile("file1.ini", "a=1\nb=2\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\na=\na=10\nReplaceText file1.ini\nb=\nb=20");

			Assert.Empty(result.Errors);
			Assert.Equal(Nl("a=10\nb=20\n"), Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_BlankFirstLineAppendsTheSecondLine()
		{
			CreateFile("file1.ini", "a=1");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\n\nnew=line");

			Assert.Empty(result.Errors);
			Assert.Equal("a=1" + Environment.NewLine + "new=line", Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_BlankFirstLineWithWindowsLineEndingsInTheScript()
		{
			CreateFile("file1.ini", "a=1");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\r\n\r\nnew=line");

			Assert.Empty(result.Errors);
			Assert.Equal("a=1" + Environment.NewLine + "new=line", Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_BlankFirstLineAppendsToAMissingFileCreatingIt()
		{
			// As in the original engine, File.AppendAllText creates the file if it does not exist.
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\n\nnew=line");

			Assert.Empty(result.Errors);
			Assert.Equal(Environment.NewLine + "new=line", Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_AppendDoesNotEndTheReplaceModeLikeTheOriginal()
		{
			// The original engine does not reset the replace text mode after an append,
			// so the following lines of the script are appended to the file too instead of being executed.
			// The CLI keeps the same behavior so a possible bug is easier to find in both projects.
			CreateFile("file1.ini", "a=1");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\n\nnew=line\nMakeDir Appended\n\nlast");

			Assert.Empty(result.Errors);
			Assert.Equal("a=1" + Environment.NewLine + "new=line" + Environment.NewLine + "MakeDir Appended" + Environment.NewLine + Environment.NewLine + "last", Read("file1.ini"));
			Assert.False(DirExists("Appended"));
		}

		[Fact]
		public async Task ReplaceText_ScriptEndingBeforeTheSecondLineDoesNothing()
		{
			CreateFile("file1.ini", "a=1\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText file1.ini\na=");

			Assert.Empty(result.Errors);
			Assert.Equal("a=1\n", Read("file1.ini"));
		}

		[Fact]
		public async Task ReplaceText_MissingFileReportsInternalErrorOnTheSecondLineAndStopsTheScript()
		{
			string script = "ReplaceText missing.ini\na=\na=2\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Single(result.Errors);
			Assert.StartsWith($"Script after install : error in 'a=2'{Environment.NewLine}Internal error: ", result.Errors[0]);
			Assert.False(Exists("missing.ini"));
			Assert.False(DirExists("NewFolder"));
		}

		[Fact]
		public async Task ReplaceText_MissingArgumentReportsError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "ReplaceText");

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command ReplaceText expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal("Script after install : error in 'ReplaceText'", result.Errors[1]);
		}

		[Theory]
		[InlineData(@"ReplaceText ..\outside.ini")]
		[InlineData(@"ReplaceText ..\App2\sibling.ini")]
		public async Task ReplaceText_FileOutsideTheRootOrInSiblingFolderReportsError(string script)
		{
			string outsideFile = Path.Combine(_rootFolder, "outside.ini");
			File.WriteAllText(outsideFile, "a=1\n");
			string siblingFolder = Path.Combine(_rootFolder, "App2");
			Directory.CreateDirectory(siblingFolder);
			string siblingFile = Path.Combine(siblingFolder, "sibling.ini");
			File.WriteAllText(siblingFile, "a=1\n");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script + "\na=\na=2");

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The file to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Equal("a=1\n", File.ReadAllText(outsideFile));
			Assert.Equal("a=1\n", File.ReadAllText(siblingFile));
		}

		[Theory]
		[InlineData("ReplaceText")]
		[InlineData(@"ReplaceText ..\App2\sibling.ini")]
		public async Task ReplaceText_RealErrorStopsTheScript(string replaceTextLine)
		{
			Directory.CreateDirectory(Path.Combine(_rootFolder, "App2"));

			string script = replaceTextLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{replaceTextLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(DirExists("NewFolder"));
		}
	}
}
