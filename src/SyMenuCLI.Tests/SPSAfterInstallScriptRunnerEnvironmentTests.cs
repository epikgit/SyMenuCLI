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
	/// Tests for the WorkingDir, AddVar and DelVar commands of the script after install.
	/// The commands follow the logic of the original SPS scripting engine and record the operations in the script result.
	/// </summary>
	public class SPSAfterInstallScriptRunnerEnvironmentTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _baseFolder;

		public SPSAfterInstallScriptRunnerEnvironmentTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_Environment_" + Guid.NewGuid().ToString("N"));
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

		#region WorkingDir

		[Theory]
		[InlineData(@"WorkingDir .\")]
		[InlineData("WorkingDir .")]
		[InlineData(@"WorkingDir "".\""")]
		[InlineData(@"WorkingDir "".""")]
		[InlineData("WorkingDir ./")]
		public async Task WorkingDir_TheApplicationRootFolderIsValidAndIsNotRecorded(string script)
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Null(result.WorkingDirectory);
			Assert.Empty(result.EnvVarOperations);
		}

		[Fact]
		public async Task WorkingDir_SubFolderIsRecordedRelativeWithWindowsSeparator()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "WorkingDir bin");

			Assert.Empty(result.Errors);
			Assert.Equal("bin", result.WorkingDirectory);
		}

		[Theory]
		[InlineData(@"WorkingDir .\bin\x64", @"bin\x64")]
		[InlineData(@"WorkingDir bin\x64\", @"bin\x64")]
		[InlineData(@"WorkingDir ""My Folder\Sub Folder""", @"My Folder\Sub Folder")]
		[InlineData(@"WorkingDir bin\..\tools", "tools")]
		public async Task WorkingDir_NestedFoldersAreRecordedRelativeWithWindowsSeparator(string script, string expected)
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal(expected, result.WorkingDirectory);
		}

		[Fact]
		public async Task WorkingDir_DoesNotNeedToExistAndIsNotCreated()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "WorkingDir NotCreated");

			Assert.Empty(result.Errors);
			Assert.Equal("NotCreated", result.WorkingDirectory);
			Assert.False(Directory.Exists(Path.Combine(_baseFolder, "NotCreated")));
		}

		[Fact]
		public async Task WorkingDir_TheLastCommandWins()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "WorkingDir first\nWorkingDir second");
			Assert.Equal("second", result.WorkingDirectory);

			// Going back to the root folder clears the working directory.
			result = await RunScriptAsync(_baseFolder, @"WorkingDir first" + "\n" + @"WorkingDir .\");
			Assert.Empty(result.Errors);
			Assert.Null(result.WorkingDirectory);
		}

		[Fact]
		public async Task WorkingDir_IsNotRecordedAsEnvironmentVariableOperation()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "WorkingDir bin\nAddVar A=1");

			Assert.Single(result.EnvVarOperations);
			Assert.Equal("A", result.EnvVarOperations[0].Name);
		}

		[Theory]
		[InlineData(@"WorkingDir ..\Outside")]
		[InlineData(@"WorkingDir ..\App2")]
		[InlineData(@"WorkingDir ..\App2\bin")]
		[InlineData("WorkingDir ..")]
		[InlineData(@"WorkingDir ..\")]
		[InlineData(@"WorkingDir bin\..\..")]
		public async Task WorkingDir_FolderOutsideTheRootOrInSiblingOrParentFolderReportsError(string script)
		{
			// The sibling folder App2 starts with the same prefix as the base folder App,
			// but it is outside the application root folder.
			Directory.CreateDirectory(Path.Combine(_rootFolder, "App2"));

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The folder to script", result.Errors[0]);
			Assert.Contains("can't be outside the application root folder", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Null(result.WorkingDirectory);
		}

		[Theory]
		[InlineData("WorkingDir")]
		[InlineData("WorkingDir a b")]
		public async Task WorkingDir_WrongArgumentNumberReportsError(string script)
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command WorkingDir expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Null(result.WorkingDirectory);
		}

		[Fact]
		public async Task WorkingDir_ErrorStopsTheScript()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"WorkingDir ..\Outside" + "\nMakeDir AfterError\nAddVar A=1");

			Assert.Equal(2, result.Errors.Count);
			Assert.False(Directory.Exists(Path.Combine(_baseFolder, "AfterError")));
			Assert.Empty(result.EnvVarOperations);
		}

		[Fact]
		public async Task WorkingDir_IsCaseInsensitiveAsCommand()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "WORKINGDIR bin");

			Assert.Empty(result.Errors);
			Assert.Equal("bin", result.WorkingDirectory);
		}

		[Fact]
		public async Task RemoveDirAndMakeDir_StillRejectTheRootFolderItself()
		{
			// The relaxed check of WorkingDir must not allow the other folder commands to delete the application root folder.
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "RemoveDir .");

			Assert.Equal(2, result.Errors.Count);
			Assert.True(Directory.Exists(_baseFolder));
		}

		#endregion

		#region AddVar

		[Fact]
		public async Task AddVar_RecordsTheOperation()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"AddVar USERPROFILE=.\USERPROFILE");

			Assert.Empty(result.Errors);
			SPSEnvVarOperation operation = Assert.Single(result.EnvVarOperations);
			Assert.Equal("USERPROFILE", operation.Name);
			Assert.Equal(@".\USERPROFILE", operation.Value);
			Assert.True(operation.IsAdd);
			Assert.Null(result.WorkingDirectory);
		}

		[Fact]
		public async Task AddVar_ValueWithSpacesAndEqualSignsIsKeptWhole()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "AddVar OPTIONS=-Dkey=value with spaces");

			Assert.Empty(result.Errors);
			SPSEnvVarOperation operation = Assert.Single(result.EnvVarOperations);
			Assert.Equal("OPTIONS", operation.Name);
			Assert.Equal("-Dkey=value with spaces", operation.Value);
		}

		[Fact]
		public async Task AddVar_QuotedDefinitionHasNoQuotes()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, @"AddVar ""MY_VAR=.\My Folder""");

			Assert.Empty(result.Errors);
			SPSEnvVarOperation operation = Assert.Single(result.EnvVarOperations);
			Assert.Equal("MY_VAR", operation.Name);
			Assert.Equal(@".\My Folder", operation.Value);
		}

		[Fact]
		public async Task AddVar_EmptyValueIsAllowed()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "AddVar EMPTY=");

			Assert.Empty(result.Errors);
			SPSEnvVarOperation operation = Assert.Single(result.EnvVarOperations);
			Assert.Equal("EMPTY", operation.Name);
			Assert.Equal(string.Empty, operation.Value);
			Assert.True(operation.IsAdd);
		}

		[Fact]
		public async Task AddVar_ReferencesToOtherVariablesAreKeptAsWritten()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "AddVar HOMEPATH=.\\\nAddVar APPDATA=%HOMEPATH%\\AppData");

			Assert.Empty(result.Errors);
			Assert.Equal(2, result.EnvVarOperations.Count);
			Assert.Equal(@".\", result.EnvVarOperations[0].Value);
			Assert.Equal(@"%HOMEPATH%\AppData", result.EnvVarOperations[1].Value);
		}

		[Fact]
		public async Task AddVar_MissingEqualSignReportsExactError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "AddVar NOEQUAL");

			Assert.Equal(2, result.Errors.Count);
			Assert.Equal("The command AddVar expects the environment variable is set with the equal sign", result.Errors[0]);
			Assert.Equal("Script after install : error in 'AddVar NOEQUAL'", result.Errors[1]);
			Assert.Empty(result.EnvVarOperations);
		}

		[Fact]
		public async Task AddVar_MissingArgumentReportsError()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "AddVar");

			Assert.Equal(2, result.Errors.Count);
			Assert.Equal("The command AddVar expects 1 argument instead it received 'AddVar'", result.Errors[0]);
			Assert.Equal("Script after install : error in 'AddVar'", result.Errors[1]);
		}

		[Fact]
		public async Task AddVar_ErrorStopsTheScript()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "AddVar A=1\nAddVar NOEQUAL\nAddVar B=2\nMakeDir AfterError");

			Assert.Equal(2, result.Errors.Count);
			SPSEnvVarOperation operation = Assert.Single(result.EnvVarOperations);
			Assert.Equal("A", operation.Name);
			Assert.False(Directory.Exists(Path.Combine(_baseFolder, "AfterError")));
		}

		#endregion

		#region DelVar

		[Fact]
		public async Task DelVar_RecordsTheOperation()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelVar MyFirstVar");

			Assert.Empty(result.Errors);
			SPSEnvVarOperation operation = Assert.Single(result.EnvVarOperations);
			Assert.Equal("MyFirstVar", operation.Name);
			Assert.Equal(string.Empty, operation.Value);
			Assert.False(operation.IsAdd);
			Assert.Null(result.WorkingDirectory);
		}

		[Theory]
		[InlineData("DelVar")]
		[InlineData("DelVar A B")]
		public async Task DelVar_WrongArgumentNumberReportsError(string script)
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Equal(2, result.Errors.Count);
			Assert.StartsWith("The command DelVar expects 1 argument instead it received", result.Errors[0]);
			Assert.Equal($"Script after install : error in '{script}'", result.Errors[1]);
			Assert.Empty(result.EnvVarOperations);
		}

		[Fact]
		public async Task DelVar_ErrorStopsTheScript()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, "DelVar A B\nMakeDir AfterError");

			Assert.Equal(2, result.Errors.Count);
			Assert.False(Directory.Exists(Path.Combine(_baseFolder, "AfterError")));
		}

		#endregion

		[Fact]
		public async Task Operations_KeepTheScriptOrder()
		{
			string script = "AddVar A=1\nDelVar B\nWorkingDir bin\nAddVar C=3\nDelVar A";

			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, script);

			Assert.Empty(result.Errors);
			Assert.Equal(new string[] { "A", "B", "C", "A" }, result.EnvVarOperations.Select(o => o.Name).ToArray());
			Assert.Equal(new bool[] { true, false, true, false }, result.EnvVarOperations.Select(o => o.IsAdd).ToArray());
			Assert.Equal("bin", result.WorkingDirectory);
		}

		[Fact]
		public async Task EmptyScript_HasNoOperationsAndNoWorkingDirectory()
		{
			SPSAfterInstallScriptResult result = await RunScriptAsync(_baseFolder, string.Empty);

			Assert.Empty(result.Errors);
			Assert.Empty(result.EnvVarOperations);
			Assert.Null(result.WorkingDirectory);
		}
	}
}
