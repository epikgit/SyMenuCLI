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
	/// Tests for the CreateFile, CreateFileStart and CreateFileEnd commands of the script after install.
	/// The commands follow the logic of the original SPS scripting engine.
	/// </summary>
	public class SPSAfterInstallScriptRunnerCreateFileTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerCreateFileTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_CreateFile_" + Guid.NewGuid().ToString("N"));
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

		private byte[] ReadBytes(string relativePath)
		{
			return File.ReadAllBytes(Path.Combine(_baseFolder, relativePath));
		}

		private static readonly byte[] Utf8Bom = new byte[] { 0xEF, 0xBB, 0xBF };

		[Fact]
		public async Task CreateFile_CreatesTheFile()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CreateFile file1.ini");

			Assert.Empty(result.Errors);
			Assert.True(Exists("file1.ini"));
			// As in the original engine, the writer adds a line terminator even when the content is empty.
			Assert.Equal(Environment.NewLine, Read("file1.ini"));
		}

		[Fact]
		public async Task CreateFile_PathIsRelativeToTheApplicationFolder()
		{
			Directory.CreateDirectory(Path.Combine(_baseFolder, "Sub Folder"));

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"CreateFile ""Sub Folder\my file.ini""");

			Assert.Empty(result.Errors);
			Assert.True(Exists(Path.Combine("Sub Folder", "my file.ini")));
			Assert.False(File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "my file.ini")));
		}

		[Fact]
		public async Task CreateFile_DoesNotOverwriteAnExistingFile()
		{
			CreateFile("file1.ini", "existing");

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CreateFile file1.ini\nCreateFile file1.ini /UTF8");

			Assert.Empty(result.Errors);
			Assert.Equal("existing", Read("file1.ini"));
		}

		[Fact]
		public async Task CreateFile_AnsiEncodingIsAsciiWithoutBom()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CreateFile ansi.ini /ANSI\nCreateFile default.ini");

			Assert.Empty(result.Errors);
			Assert.Equal(System.Text.Encoding.ASCII.GetBytes(Environment.NewLine), ReadBytes("ansi.ini"));
			Assert.Equal(System.Text.Encoding.ASCII.GetBytes(Environment.NewLine), ReadBytes("default.ini"));
		}

		[Fact]
		public async Task CreateFile_Utf8EncodingWritesTheBom()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CreateFile utf8.ini /UTF8");

			Assert.Empty(result.Errors);
			Assert.Equal(Utf8Bom.Concat(System.Text.Encoding.UTF8.GetBytes(Environment.NewLine)).ToArray(), ReadBytes("utf8.ini"));
		}

		[Fact]
		public async Task CreateFile_UnknownEncodingFallsBackToAnsi()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CreateFile file1.ini /other");

			Assert.Empty(result.Errors);
			Assert.Equal(System.Text.Encoding.ASCII.GetBytes(Environment.NewLine), ReadBytes("file1.ini"));
		}

		[Fact]
		public async Task CreateFile_MissingArgumentReportsError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "CreateFile");

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command CreateFile expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal("Script after install : error in 'CreateFile'", result.Errors[1]);
		}

		[Theory]
		[InlineData(@"CreateFile ..\outside.ini")]
		[InlineData(@"CreateFile ..\App2\sibling.ini")]
		[InlineData(@"CreateFileStart ..\outside.ini")]
		[InlineData(@"CreateFileStart ..\App2\sibling.ini")]
		public async Task CreateFile_FileOutsideTheRootOrInSiblingFolderReportsError(string script)
		{
			Directory.CreateDirectory(Path.Combine(_rootFolder, "App2"));

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script + "\ncontent\nCreateFileEnd");

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The file to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.False(File.Exists(Path.Combine(_rootFolder, "outside.ini")));
			Assert.False(File.Exists(Path.Combine(_rootFolder, "App2", "sibling.ini")));
		}

		[Fact]
		public async Task CreateFile_WriteFailureReportsInternalErrorAndStopsTheScript()
		{
			// The folder of the file does not exist.
			string script = @"CreateFile NoFolder\file1.ini" + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Single(result.Errors);
			Assert.StartsWith($"Script after install : error in 'CreateFile NoFolder\\file1.ini'{Environment.NewLine}Internal error: ", result.Errors[0]);
			Assert.False(DirExists("NewFolder"));
		}

		[Theory]
		[InlineData("CreateFile")]
		[InlineData("CreateFileStart")]
		[InlineData(@"CreateFile ..\App2\sibling.ini")]
		[InlineData(@"CreateFileStart ..\App2\sibling.ini")]
		public async Task CreateFile_RealErrorStopsTheScript(string createFileLine)
		{
			Directory.CreateDirectory(Path.Combine(_rootFolder, "App2"));

			string script = createFileLine + "\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.NotEmpty(result.Errors);
			Assert.StartsWith($"Script after install : error in '{createFileLine}'", result.Errors[result.Errors.Count - 1]);
			Assert.False(DirExists("NewFolder"));
		}

		[Fact]
		public async Task CreateFileStart_WritesTheContentAtCreateFileEnd()
		{
			string script = "CreateFileStart file1.ini\nparamA = 2\npath = ./folder\nCreateFileEnd";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			// As in the original engine, the writer adds a line terminator after the content that already ends with one.
			string expected = "paramA = 2" + Environment.NewLine + "path = ./folder" + Environment.NewLine + Environment.NewLine;
			Assert.Equal(expected, Read("file1.ini"));
		}

		[Fact]
		public async Task CreateFileStart_ContentLinesAreNotExecutedAsCommands()
		{
			string script = "CreateFileStart file1.ini\nMakeDir ShouldNotExist\nCreateFileEnd\nMakeDir Exists";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal("MakeDir ShouldNotExist" + Environment.NewLine + Environment.NewLine, Read("file1.ini"));
			Assert.False(DirExists("ShouldNotExist"));
			Assert.True(DirExists("Exists"));
		}

		[Fact]
		public async Task CreateFileStart_CreateFileEndIsCaseInsensitive()
		{
			string script = "CreateFileStart file1.ini\nline\nCREATEFILEEND\nMakeDir Exists";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal("line" + Environment.NewLine + Environment.NewLine, Read("file1.ini"));
			Assert.True(DirExists("Exists"));
		}

		[Fact]
		public async Task CreateFileStart_EmptyLinesAreSkippedButWhitespaceLinesAreContent()
		{
			// As in the original engine, only the completely empty lines are skipped.
			string script = "CreateFileStart file1.ini\nfirst\n\n   \nsecond\nCreateFileEnd";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			string expected = "first" + Environment.NewLine + "   " + Environment.NewLine + "second" + Environment.NewLine + Environment.NewLine;
			Assert.Equal(expected, Read("file1.ini"));
		}

		[Fact]
		public async Task CreateFileStart_EscapedHashLinesAreUnescapedAndCommentLinesAreSkipped()
		{
			string script = "CreateFileStart file1.ini\n#comment skipped\n\\#comment kept\n\\\\#not unescaped\nCreateFileEnd";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			string expected = "#comment kept" + Environment.NewLine + "\\\\#not unescaped" + Environment.NewLine + Environment.NewLine;
			Assert.Equal(expected, Read("file1.ini"));
		}

		[Fact]
		public async Task CreateFileStart_WindowsLineEndingsInTheScript()
		{
			string script = "CreateFileStart file1.ini\r\nparamA = 2\r\nCreateFileEnd\r\nMakeDir Exists";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal("paramA = 2" + Environment.NewLine + Environment.NewLine, Read("file1.ini"));
			Assert.True(DirExists("Exists"));
		}

		[Fact]
		public async Task CreateFileStart_Utf8EncodingWritesTheBomAndTheNonAsciiCharacters()
		{
			string script = "CreateFileStart file1.ini /UTF8\ncaff\u00e8\nCreateFileEnd";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			byte[] expected = Utf8Bom.Concat(System.Text.Encoding.UTF8.GetBytes("caff\u00e8" + Environment.NewLine + Environment.NewLine)).ToArray();
			Assert.Equal(expected, ReadBytes("file1.ini"));
		}

		[Theory]
		[InlineData("CreateFileStart file1.ini")]
		[InlineData("CreateFileStart file1.ini /ANSI")]
		public async Task CreateFileStart_AnsiEncodingIsAsciiAndNonAsciiCharactersBecomeQuestionMarks(string startLine)
		{
			// The original ANSI encoding is Encoding.ASCII, so the characters out of the ASCII range are not preserved.
			string script = startLine + "\ncaff\u00e8\nCreateFileEnd";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			byte[] expected = System.Text.Encoding.ASCII.GetBytes("caff?" + Environment.NewLine + Environment.NewLine);
			Assert.Equal(expected, ReadBytes("file1.ini"));
		}

		[Fact]
		public async Task CreateFileStart_DoesNotOverwriteAnExistingFileButConsumesTheContent()
		{
			CreateFile("file1.ini", "existing");

			string script = "CreateFileStart file1.ini\nMakeDir ShouldNotExist\nCreateFileEnd\nMakeDir Exists";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal("existing", Read("file1.ini"));
			Assert.False(DirExists("ShouldNotExist"));
			Assert.True(DirExists("Exists"));
		}

		[Fact]
		public async Task CreateFileStart_WithoutCreateFileEndDoesNotWriteTheFile()
		{
			string script = "CreateFileStart file1.ini\nparamA = 2";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.False(Exists("file1.ini"));
		}

		[Fact]
		public async Task CreateFileStart_WriteFailureAtCreateFileEndReportsInternalErrorAndStopsTheScript()
		{
			// The folder of the file does not exist.
			string script = @"CreateFileStart NoFolder\file1.ini" + "\ncontent\nCreateFileEnd\nMakeDir NewFolder";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Single(result.Errors);
			Assert.StartsWith($"Script after install : error in 'CreateFileEnd'{Environment.NewLine}Internal error: ", result.Errors[0]);
			Assert.False(DirExists("NewFolder"));
		}

		[Fact]
		public async Task CreateFileStart_FileCreatedByCreateFileStartIsNotOverwrittenByTheFollowingCreateFile()
		{
			string script = "CreateFileStart file1.ini\ncontent\nCreateFileEnd\nCreateFile file1.ini";
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal("content" + Environment.NewLine + Environment.NewLine, Read("file1.ini"));
		}
	}
}
