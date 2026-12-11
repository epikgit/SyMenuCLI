//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Application.Actions;
using SyMenuCLI.Application.Services;
using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using SyMenuCLI.Infrastructure.Downloading;
using SyMenuCLI.Infrastructure.Feedback;
using SyMenuCLI.Infrastructure.Scripting;
using SyMenuCLI.Infrastructure.Unpacking;
using System.Text;
using Xunit;

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Tests for the generation of the .bat launchers: when they are needed, their name, their content and the executable mappings
	/// that point to them. The last tests run the whole install of a local package to verify the integration with the processor.
	/// </summary>
	public class SPSLauncherGeneratorTests : IDisposable
	{
		private readonly string _rootFolder;
		private readonly string _destinationFolder;

		public SPSLauncherGeneratorTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_Launchers_" + Guid.NewGuid().ToString("N"));
			_destinationFolder = Path.Combine(_rootFolder, "installed");
			Directory.CreateDirectory(_destinationFolder);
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

		private static SPSScriptEnvironmentResult Script(string workingDirectory = null, params SPSEnvVarOperation[] operations)
		{
			return new SPSScriptEnvironmentResult { Errors = new List<string>(), EnvVarOperations = operations.ToList(), WorkingDirectory = workingDirectory };
		}

		private static SPSEnvVarOperation Add(string name, string value)
		{
			return new SPSEnvVarOperation { Name = name, Value = value, IsAdd = true };
		}

		private static SPSEnvVarOperation Del(string name)
		{
			return new SPSEnvVarOperation { Name = name, Value = string.Empty, IsAdd = false };
		}

		private ExecutableMapping Mapping(string name, string relativePath, string parameters = null)
		{
			string installedFullPath = Path.Combine(_destinationFolder, relativePath.Replace('\\', Path.DirectorySeparatorChar));
			return new ExecutableMapping
			{
				ExeName = name,
				ExeFullRelativePath = relativePath,
				ExeParameters = parameters,
				InstalledFullPath = installedFullPath,
				CommandLine = string.IsNullOrWhiteSpace(parameters) ? string.Empty : installedFullPath + " " + parameters
			};
		}

		private string ReadLauncher(string fileName)
		{
			return File.ReadAllText(Path.Combine(_destinationFolder, fileName));
		}

		/// <summary>
		/// Generates the launcher of a single executable through Generate and returns the content of the written .bat file.
		/// </summary>
		private string GenerateSingleLauncher(string exeRelativePath, string parameters, SPSScriptEnvironmentResult script)
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", exeRelativePath, parameters) };
			List<string> generated = SPSLauncherGenerator.Generate(executables, _destinationFolder, script);
			return ReadLauncher(Assert.Single(generated));
		}

		#region When the launchers are needed

		[Fact]
		public void AreLaunchersNeeded_NullScriptResult_False()
		{
			Assert.False(SPSLauncherGenerator.AreLaunchersNeeded(null));
		}

		[Theory]
		[InlineData(null)]
		[InlineData("")]
		[InlineData(".")]
		[InlineData(@".\")]
		public void AreLaunchersNeeded_NoOperationsAndRootWorkingDirectory_False(string workingDirectory)
		{
			Assert.False(SPSLauncherGenerator.AreLaunchersNeeded(Script(workingDirectory)));
		}

		[Fact]
		public void AreLaunchersNeeded_AddVar_True()
		{
			Assert.True(SPSLauncherGenerator.AreLaunchersNeeded(Script(null, Add("A", "1"))));
		}

		[Fact]
		public void AreLaunchersNeeded_DelVar_True()
		{
			Assert.True(SPSLauncherGenerator.AreLaunchersNeeded(Script(null, Del("A"))));
		}

		[Fact]
		public void AreLaunchersNeeded_NonRootWorkingDirectory_True()
		{
			Assert.True(SPSLauncherGenerator.AreLaunchersNeeded(Script("bin")));
		}

		[Fact]
		public void Generate_NoLauncherNeeded_NoFileAndMappingsUnchanged()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", @"bin\app.exe", "/silent") };

			List<string> generated = SPSLauncherGenerator.Generate(executables, _destinationFolder, Script());

			Assert.Empty(generated);
			Assert.Empty(Directory.GetFiles(_destinationFolder));
			Assert.Equal(@"bin\app.exe", executables[0].ExeFullRelativePath);
			Assert.Equal("/silent", executables[0].ExeParameters);
			Assert.Equal(Path.Combine(_destinationFolder, "bin", "app.exe"), executables[0].InstalledFullPath);
			Assert.EndsWith("/silent", executables[0].CommandLine);
		}

		[Fact]
		public void Generate_NullScriptResult_NoFile()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", "app.exe") };

			List<string> generated = SPSLauncherGenerator.Generate(executables, _destinationFolder, null);

			Assert.Empty(generated);
			Assert.Empty(Directory.GetFiles(_destinationFolder));
			Assert.Equal("app.exe", executables[0].ExeFullRelativePath);
		}

		#endregion

		#region Names

		[Theory]
		[InlineData("OpenCode.exe", "OpenCode.exe.bat")]
		[InlineData(@"resources\opencode-cli.exe", "opencode-cli.exe.bat")]
		[InlineData(@".\resources\opencode-cli.exe", "opencode-cli.exe.bat")]
		[InlineData("resources/opencode-cli.exe", "opencode-cli.exe.bat")]
		[InlineData("OpenCode-cli.bat", "OpenCode-cli.bat.bat")]
		public void Generate_LauncherIsNamedAfterTheExecutableFileNameInTheRootFolder(string exeRelativePath, string expectedName)
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", exeRelativePath) };

			List<string> generated = SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			Assert.Equal(new string[] { expectedName }, generated.ToArray());
			Assert.True(File.Exists(Path.Combine(_destinationFolder, expectedName)));
			Assert.Single(Directory.GetFiles(_destinationFolder));
		}

		[Fact]
		public void Generate_LauncherIsCreatedEvenWhenTheExecutableDoesNotExist()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", "missing.exe") };

			SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			Assert.True(File.Exists(Path.Combine(_destinationFolder, "missing.exe.bat")));
		}

		[Fact]
		public void Generate_ExistingLauncherIsOverwritten()
		{
			string launcherPath = Path.Combine(_destinationFolder, "app.exe.bat");
			File.WriteAllText(launcherPath, "old content");
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", "app.exe") };

			SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			string content = File.ReadAllText(launcherPath);
			Assert.DoesNotContain("old content", content);
			Assert.Contains("set \"A=1\"", content);
		}

		[Fact]
		public void Generate_RunningAgainOverwritesTheLauncherWithoutDisambiguation()
		{
			List<ExecutableMapping> first = new List<ExecutableMapping> { Mapping("App", "app.exe") };
			SPSLauncherGenerator.Generate(first, _destinationFolder, Script(null, Add("A", "1")));

			List<ExecutableMapping> second = new List<ExecutableMapping> { Mapping("App", "app.exe") };
			SPSLauncherGenerator.Generate(second, _destinationFolder, Script(null, Add("A", "2")));

			Assert.Single(Directory.GetFiles(_destinationFolder));
			Assert.Equal("app.exe.bat", second[0].ExeFullRelativePath);
			Assert.Contains("set \"A=2\"", ReadLauncher("app.exe.bat"));
		}

		[Fact]
		public void Generate_SameFileNameInTheSameInstallGetsProgressiveSuffix()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping>
			{
				Mapping("App x86", @"x86\app.exe"),
				Mapping("App x64", @"x64\app.exe"),
				Mapping("App with parameters", @"x64\APP.EXE", "--portable"),
				Mapping("Other", "other.exe")
			};

			List<string> generated = SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			Assert.Equal(new string[] { "app.exe.bat", "app.exe.(1).bat", "APP.EXE.(2).bat", "other.exe.bat" }, generated.ToArray());
			Assert.Contains(@"""%~dp0x86\app.exe""", ReadLauncher("app.exe.bat"));
			Assert.Contains(@"""%~dp0x64\app.exe""", ReadLauncher("app.exe.(1).bat"));
			Assert.Contains(@"""%~dp0x64\APP.EXE"" --portable %*", ReadLauncher("APP.EXE.(2).bat"));
			Assert.Equal("app.exe.(1).bat", executables[1].ExeFullRelativePath);
		}

		#endregion

		#region Content

		[Fact]
		public void Generate_ContentAddVarDelVarWorkingDirectoryAndParameters()
		{
			SPSScriptEnvironmentResult script = Script(@"resources\bin", Add("USERPROFILE", @".\USERPROFILE"), Del("OLDVAR"));

			string content = GenerateSingleLauncher(@"resources\opencode-cli.exe", "--port 4096", script);

			string expected = "@echo off\r\n"
				+ "setlocal\r\n"
				+ "set \"USERPROFILE=%~dp0USERPROFILE\"\r\n"
				+ "set \"OLDVAR=\"\r\n"
				+ "cd /d \"%~dp0resources\\bin\"\r\n"
				+ "\"%~dp0resources\\opencode-cli.exe\" --port 4096 %*\r\n"
				+ "exit /b %ERRORLEVEL%\r\n";
			Assert.Equal(expected, content);
		}

		[Fact]
		public void Generate_ContentWithoutWorkingDirectoryAndParametersHasNoCdAndNoExtraSpaces()
		{
			string content = GenerateSingleLauncher("app.exe", null, Script(null, Add("A", "1")));

			string expected = "@echo off\r\n"
				+ "setlocal\r\n"
				+ "set \"A=1\"\r\n"
				+ "\"%~dp0app.exe\" %*\r\n"
				+ "exit /b %ERRORLEVEL%\r\n";
			Assert.Equal(expected, content);
		}

		[Fact]
		public void Generate_ContentOnlyWorkingDirectory()
		{
			string content = GenerateSingleLauncher("app.exe", "   ", Script("bin"));

			string expected = "@echo off\r\n"
				+ "setlocal\r\n"
				+ "cd /d \"%~dp0bin\"\r\n"
				+ "\"%~dp0app.exe\" %*\r\n"
				+ "exit /b %ERRORLEVEL%\r\n";
			Assert.Equal(expected, content);
		}

		[Theory]
		[InlineData("OpenCode-cli.bat")]
		[InlineData("tools/run.CMD")]
		public void Generate_ContentBatchTargetIsCalled(string exeRelativePath)
		{
			string content = GenerateSingleLauncher(exeRelativePath, null, Script(null, Add("A", "1")));

			string expectedTarget = "call \"%~dp0" + exeRelativePath.Replace('/', '\\') + "\" %*\r\n";
			Assert.Contains(expectedTarget, content);
			Assert.EndsWith("exit /b %ERRORLEVEL%\r\n", content);
		}

		[Fact]
		public void Generate_ContentBatchTargetWithParametersIsCalledWithTheParametersBeforeTheArguments()
		{
			string content = GenerateSingleLauncher("OpenCode-cli.bat", "serve", Script(null, Add("A", "1")));

			Assert.Contains("call \"%~dp0OpenCode-cli.bat\" serve %*\r\n", content);
		}

		[Fact]
		public void Generate_ContentExecutableTargetIsNotCalled()
		{
			string content = GenerateSingleLauncher("app.exe", null, Script(null, Add("A", "1")));

			Assert.DoesNotContain("call ", content);
		}

		[Fact]
		public void Generate_ContentTargetLeadingDotSeparatorIsStripped()
		{
			string content = GenerateSingleLauncher(@".\bin\app.exe", null, Script(null, Add("A", "1")));

			Assert.Contains("\"%~dp0bin\\app.exe\" %*\r\n", content);
		}

		[Fact]
		public void Generate_ContentUsesOnlyCrLfLineEndings()
		{
			string content = GenerateSingleLauncher("app.exe", "-x", Script("bin", Add("A", "1"), Del("B")));

			Assert.Equal(content.Count(c => c == '\n'), content.Count(c => c == '\r'));
			Assert.DoesNotContain("\n", content.Replace("\r\n", string.Empty));
		}

		[Fact]
		public void Generate_ContentIgnoresOperationsWithoutName()
		{
			string content = GenerateSingleLauncher("app.exe", null, Script(null, Add("", "1"), Add(" ", "2"), Del(""), Add("OK", "3")));

			Assert.Contains("set \"OK=3\"", content);
			Assert.DoesNotContain("set \"=", content);
			Assert.DoesNotContain("set \" =", content);
		}

		[Fact]
		public void Generate_WritesTheFileAsUtf8WithoutBomAndCrLf()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { Mapping("App", "app.exe") };

			SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			byte[] bytes = File.ReadAllBytes(Path.Combine(_destinationFolder, "app.exe.bat"));
			Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
			string text = new UTF8Encoding(false).GetString(bytes);
			Assert.StartsWith("@echo off\r\nsetlocal\r\n", text);
			Assert.EndsWith("exit /b %ERRORLEVEL%\r\n", text);
		}

		#endregion

		#region Translation of the relative paths of AddVar

		[Theory]
		[InlineData(@".\USERPROFILE", "%~dp0USERPROFILE")]
		[InlineData(@".\", "%~dp0")]
		[InlineData(".", "%~dp0.")]
		[InlineData(@".\User\ProgramFiles", @"%~dp0User\ProgramFiles")]
		[InlineData(@"..\User\Audacious", @"%~dp0..\User\Audacious")]
		[InlineData("..", "%~dp0..")]
		[InlineData("./data", "%~dp0data")]
		[InlineData(@"%PATH%;.\bin", @"%PATH%;%~dp0bin")]
		[InlineData(@".\bin;.\tools;%PATH%", @"%~dp0bin;%~dp0tools;%PATH%")]
		[InlineData(@"%PATH%; .\bin", @"%PATH%; %~dp0bin")]
		[InlineData(@"#:\CustomAppData", @"%~d0\CustomAppData")]
		[InlineData(@"%HOMEPATH%\AppData", @"%HOMEPATH%\AppData")]
		[InlineData(@"D:\Rep", @"D:\Rep")]
		[InlineData("true", "true")]
		[InlineData(@"-Dpath=.\x", @"-Dpath=.\x")]
		[InlineData("", "")]
		[InlineData(null, "")]
		public void Generate_AddVarRelativePathsAreTranslatedInTheLauncher(string value, string expected)
		{
			// The translation of the relative paths is verified in the launcher written by Generate.
			string content = GenerateSingleLauncher("app.exe", null, Script(null, Add("V", value)));

			Assert.Contains($"set \"V={expected}\"\r\n", content);
		}

		#endregion

		#region Executable mappings

		[Fact]
		public void Generate_MappingsPointToTheLaunchersAndParametersAreCleared()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping>
			{
				Mapping("OpenCode", "OpenCode.exe", "--flag"),
				Mapping("OpenCode CLI", @"resources\opencode-cli.exe")
			};

			SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			Assert.Equal("OpenCode", executables[0].ExeName);
			Assert.Equal("OpenCode.exe.bat", executables[0].ExeFullRelativePath);
			Assert.Equal(Path.Combine(_destinationFolder, "OpenCode.exe.bat"), executables[0].InstalledFullPath);
			Assert.True(string.IsNullOrEmpty(executables[0].ExeParameters));
			Assert.Equal(string.Empty, executables[0].CommandLine);

			Assert.Equal("OpenCode CLI", executables[1].ExeName);
			Assert.Equal("opencode-cli.exe.bat", executables[1].ExeFullRelativePath);
			Assert.Equal(Path.Combine(_destinationFolder, "opencode-cli.exe.bat"), executables[1].InstalledFullPath);
			Assert.True(string.IsNullOrEmpty(executables[1].ExeParameters));
			Assert.Equal(string.Empty, executables[1].CommandLine);

			// The parameters have been baked into the launcher.
			Assert.Contains("\"%~dp0OpenCode.exe\" --flag %*", ReadLauncher("OpenCode.exe.bat"));
		}

		[Fact]
		public void Generate_ExecutableWithoutRelativePathUsesTheExeName()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping>
			{
				new ExecutableMapping { ExeName = "tool.exe", ExeFullRelativePath = null, InstalledFullPath = Path.Combine(_destinationFolder, "tool.exe") }
			};

			SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			Assert.Equal("tool.exe.bat", executables[0].ExeFullRelativePath);
			Assert.Contains("\"%~dp0tool.exe\" %*", ReadLauncher("tool.exe.bat"));
		}

		[Fact]
		public void Generate_ExecutableWithoutPathAndNameIsSkipped()
		{
			List<ExecutableMapping> executables = new List<ExecutableMapping> { new ExecutableMapping(), Mapping("App", "app.exe") };

			List<string> generated = SPSLauncherGenerator.Generate(executables, _destinationFolder, Script(null, Add("A", "1")));

			Assert.Equal(new string[] { "app.exe.bat" }, generated.ToArray());
			Assert.Null(executables[0].ExeFullRelativePath);
		}

		[Fact]
		public void Generate_EmptyExecutableList_NoFile()
		{
			List<string> generated = SPSLauncherGenerator.Generate(new List<ExecutableMapping>(), _destinationFolder, Script(null, Add("A", "1")));

			Assert.Empty(generated);
			Assert.Empty(Directory.GetFiles(_destinationFolder));
		}

		#endregion

		#region Install through the processor

		private class ScriptedSPSSource : ISPSSource
		{
			private readonly SPSSchema _sps;

			public ScriptedSPSSource(SPSSchema sps)
			{
				_sps = sps;
			}

			public Task<SPSSchema> GetAsync(string id, CancellationToken cancellationToken)
			{
				return Task.FromResult(_sps);
			}
		}

		private async Task<SPSInstallResult> InstallAsync(string scriptAfterInstall, params SPSSchemaExe[] exes)
		{
			string packagePath = Path.Combine(_rootFolder, "program.exe");
			File.WriteAllText(packagePath, "content");
			string installFolder = Path.Combine(_rootFolder, "target");

			SPSSchema sps = new SPSSchema
			{
				ProgramName = "Launcher Program",
				Version = "1.0",
				PackerFormat = "none",
				ScriptAfterInstall = scriptAfterInstall,
				MainExeNames = exes
			};
			SPSProcessor processor = new SPSProcessor(new ScriptedSPSSource(sps), new ConsoleFeedbackService(), new HttpSPSPackageDownloader(), new SPSPackageUnpacker(), new SPSAfterInstallScriptRunner());
			SPSInstallRequest request = new SPSInstallRequest { SPSId = "Launcher_Program", SourcePackagePath = packagePath, DestinationFolder = installFolder, Action = SPSInstallAction.Install };

			return await processor.ProcessAsync(request, CancellationToken.None);
		}

		[Fact]
		public async Task Install_ScriptWithoutEnvironmentOrWorkingDirectory_KeepsTheOriginalExecutables()
		{
			SPSInstallResult result = await InstallAsync("MakeDir Data\nWorkingDir .\\", new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe", ExeParameters = "/x" });

			Assert.Equal("success", result.Status);
			ExecutableMapping executable = Assert.Single(result.Executables);
			Assert.Equal("program.exe", executable.ExeFullRelativePath);
			Assert.Equal("/x", executable.ExeParameters);
			Assert.Equal(Path.Combine(result.DestinationFolder, "program.exe"), executable.InstalledFullPath);
			Assert.Empty(Directory.GetFiles(result.DestinationFolder, "*.bat"));
		}

		[Fact]
		public async Task Install_ScriptWithoutExecutables_GeneratesNoLauncher()
		{
			SPSInstallResult result = await InstallAsync("AddVar A=1");

			Assert.Equal("success", result.Status);
			Assert.Empty(result.Executables);
			Assert.Empty(Directory.GetFiles(result.DestinationFolder, "*.bat"));
		}

		[Fact]
		public async Task Install_ScriptWithAddVarDelVarAndWorkingDir_GeneratesTheLaunchers()
		{
			string script = "AddVar USERPROFILE=.\\USERPROFILE\nAddVar PATH=%PATH%;.\\bin\nDelVar OLDVAR\nWorkingDir data";

			SPSInstallResult result = await InstallAsync(script,
				new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe", ExeParameters = "/x" },
				new SPSSchemaExe { ExeName = "Program CLI", ExeFullRelativePath = @"resources\program-cli.exe" });

			Assert.Equal("success", result.Status);
			Assert.Equal(2, result.Executables.Count);

			Assert.Equal("program.exe.bat", result.Executables[0].ExeFullRelativePath);
			Assert.Equal(Path.Combine(result.DestinationFolder, "program.exe.bat"), result.Executables[0].InstalledFullPath);
			Assert.True(string.IsNullOrEmpty(result.Executables[0].ExeParameters));
			Assert.Equal("program-cli.exe.bat", result.Executables[1].ExeFullRelativePath);

			string expected = "@echo off\r\n"
				+ "setlocal\r\n"
				+ "set \"USERPROFILE=%~dp0USERPROFILE\"\r\n"
				+ "set \"PATH=%PATH%;%~dp0bin\"\r\n"
				+ "set \"OLDVAR=\"\r\n"
				+ "cd /d \"%~dp0data\"\r\n"
				+ "\"%~dp0program.exe\" /x %*\r\n"
				+ "exit /b %ERRORLEVEL%\r\n";
			Assert.Equal(expected, File.ReadAllText(Path.Combine(result.DestinationFolder, "program.exe.bat")));
			Assert.Contains("\"%~dp0resources\\program-cli.exe\" %*\r\n", File.ReadAllText(Path.Combine(result.DestinationFolder, "program-cli.exe.bat")));
		}

		[Fact]
		public async Task Install_NoTemporaryBatchFileIsLeftOrExecuted()
		{
			string tempFolder = Path.GetTempPath();
			int before = Directory.GetFiles(tempFolder, "SyMenuCLI_*.bat").Length;

			await InstallAsync("AddVar A=1", new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe" });

			Assert.Equal(before, Directory.GetFiles(tempFolder, "SyMenuCLI_*.bat").Length);
		}

		[Fact]
		public async Task Install_ScriptErrorGeneratesNoLauncher()
		{
			SPSInstallResult result = await InstallAsync("AddVar NOEQUAL", new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe" });

			Assert.Equal("failed", result.Status);
			Assert.Empty(Directory.GetFiles(result.DestinationFolder, "*.bat"));
		}

		#endregion
	}
}
