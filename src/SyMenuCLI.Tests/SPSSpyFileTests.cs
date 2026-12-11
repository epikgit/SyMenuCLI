//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Application.Actions;
using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using SyMenuCLI.Infrastructure.Downloading;
using SyMenuCLI.Infrastructure.Feedback;
using SyMenuCLI.Infrastructure.Scripting;
using SyMenuCLI.Infrastructure.Unpacking;
using System.Text;
using System.Text.Json;
using Xunit;

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Tests for the spy file .sps-install.json: its JSON content, its writing and its use by the install.
	/// </summary>
	public class SPSSpyFileTests : IDisposable
	{
		private readonly string _rootFolder;

		public SPSSpyFileTests()
		{
			_rootFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_SpyFile_" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_rootFolder);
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

		private static SPSSchema FullSPS()
		{
			return new SPSSchema
			{
				ProgramName = "OpenCode",
				Version = "1.2.3",
				Platform = "Windows",
				ReleaseDate = new DateTime(2026, 12, 9, 15, 30, 0),
				Category = "Development",
				Description = "An AI coding agent & more",
				ProgramPublisherWebSite = "https://opencode.ai",
				HasCommandLine = true,
				Stealth = "Stealth",
				Dependency = "Visual C++ 2015",
				Note = "Closing the window leaves the daemon running."
			};
		}

		private static ExecutableMapping Mapping(string name, string relativePath, string parameters = null)
		{
			return new ExecutableMapping { ExeName = name, ExeFullRelativePath = relativePath, ExeParameters = parameters, InstalledFullPath = "ignored", CommandLine = "ignored" };
		}

		private JsonDocument WriteAndRead(SPSSchema sps, params ExecutableMapping[] executables)
		{
			SPSSpyFile.Write(_rootFolder, sps, executables);
			return JsonDocument.Parse(File.ReadAllText(Path.Combine(_rootFolder, SPSSpyFile.FileName)));
		}

		[Fact]
		public void FileName_IsTheAgreedOne()
		{
			Assert.Equal(".sps-install.json", SPSSpyFile.FileName);
		}

		[Fact]
		public void Write_AllTheFieldsArePresentWithTheExpectedNamesAndValues()
		{
			using JsonDocument document = WriteAndRead(FullSPS(), Mapping("OpenCode", "OpenCode.exe", "--flag"));
			JsonElement root = document.RootElement;

			Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
			Assert.Equal("OpenCode", root.GetProperty("programName").GetString());
			Assert.Equal("1.2.3", root.GetProperty("version").GetString());
			Assert.Equal("Windows", root.GetProperty("platform").GetString());
			Assert.Equal("2026-12-09", root.GetProperty("releaseDate").GetString());
			Assert.Equal("Development", root.GetProperty("category").GetString());
			Assert.Equal("An AI coding agent & more", root.GetProperty("description").GetString());
			Assert.Equal("https://opencode.ai", root.GetProperty("programPublisherWebSite").GetString());
			Assert.True(root.GetProperty("hasCommandLine").GetBoolean());
			Assert.Equal("Stealth", root.GetProperty("stealth").GetString());
			Assert.Equal("Visual C++ 2015", root.GetProperty("dependency").GetString());
			Assert.Equal("Closing the window leaves the daemon running.", root.GetProperty("note").GetString());

			JsonElement executable = Assert.Single(root.GetProperty("executables").EnumerateArray());
			Assert.Equal("OpenCode", executable.GetProperty("name").GetString());
			Assert.Equal("OpenCode.exe", executable.GetProperty("relativePath").GetString());
			Assert.Equal("--flag", executable.GetProperty("parameters").GetString());
		}

		[Fact]
		public void Write_OnlyTheAgreedFieldsAreWritten()
		{
			using JsonDocument document = WriteAndRead(FullSPS(), Mapping("OpenCode", "OpenCode.exe"));

			string[] propertyNames = document.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
			string[] expected = new string[]
			{
				"schemaVersion", "programName", "version", "platform", "executables", "releaseDate", "category",
				"description", "programPublisherWebSite", "hasCommandLine", "stealth", "dependency", "note"
			};
			Assert.Equal(expected, propertyNames);

			// The SPS id and the launcher tracking are not part of the spy file.
			string[] executableNames = document.RootElement.GetProperty("executables")[0].EnumerateObject().Select(p => p.Name).ToArray();
			Assert.Equal(new string[] { "name", "relativePath", "parameters" }, executableNames);
		}

		[Fact]
		public void Write_ReleaseDateWithoutTimeUsesTheInvariantFormat()
		{
			SPSSchema sps = FullSPS();
			sps.ReleaseDate = new DateTime(2026, 1, 5, 23, 59, 59);

			using JsonDocument document = WriteAndRead(sps);

			Assert.Equal("2026-01-05", document.RootElement.GetProperty("releaseDate").GetString());
		}

		[Fact]
		public void Write_DefaultReleaseDateIsEmpty()
		{
			SPSSchema sps = FullSPS();
			sps.ReleaseDate = default;

			using JsonDocument document = WriteAndRead(sps);

			Assert.Equal(string.Empty, document.RootElement.GetProperty("releaseDate").GetString());
		}

		[Fact]
		public void Write_MissingOptionalFieldsAreEmptyStringsAndHasCommandLineIsFalse()
		{
			SPSSchema sps = new SPSSchema { ProgramName = "Minimal", Version = "1.0" };

			using JsonDocument document = WriteAndRead(sps, Mapping(null, "app.exe"));
			JsonElement root = document.RootElement;

			Assert.Equal("Minimal", root.GetProperty("programName").GetString());
			foreach (string name in new string[] { "platform", "releaseDate", "category", "description", "programPublisherWebSite", "stealth", "dependency", "note" })
			{
				Assert.Equal(JsonValueKind.String, root.GetProperty(name).ValueKind);
				Assert.Equal(string.Empty, root.GetProperty(name).GetString());
			}

			Assert.False(root.GetProperty("hasCommandLine").GetBoolean());

			JsonElement executable = root.GetProperty("executables")[0];
			Assert.Equal(string.Empty, executable.GetProperty("name").GetString());
			Assert.Equal("app.exe", executable.GetProperty("relativePath").GetString());
			Assert.Equal(string.Empty, executable.GetProperty("parameters").GetString());
		}

		[Fact]
		public void Write_NoExecutablesIsAnEmptyArray()
		{
			using JsonDocument document = WriteAndRead(FullSPS());

			Assert.Equal(JsonValueKind.Array, document.RootElement.GetProperty("executables").ValueKind);
			Assert.Equal(0, document.RootElement.GetProperty("executables").GetArrayLength());
		}

		[Fact]
		public void Write_NullExecutableListAndNullSPSAreHandled()
		{
			SPSSpyFile.Write(_rootFolder, null, null);

			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_rootFolder, SPSSpyFile.FileName)));
			Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
			Assert.Equal(string.Empty, document.RootElement.GetProperty("programName").GetString());
			Assert.Equal(0, document.RootElement.GetProperty("executables").GetArrayLength());
		}

		[Theory]
		[InlineData(@"resources\opencode-cli.exe", @"resources\opencode-cli.exe")]
		[InlineData(@".\resources\opencode-cli.exe", @"resources\opencode-cli.exe")]
		[InlineData("./resources/opencode-cli.exe", @"resources\opencode-cli.exe")]
		[InlineData("OpenCode.exe", "OpenCode.exe")]
		public void Write_ExecutablePathsAreRelativeWithWindowsSeparators(string relativePath, string expected)
		{
			using JsonDocument document = WriteAndRead(FullSPS(), Mapping("App", relativePath));

			Assert.Equal(expected, document.RootElement.GetProperty("executables")[0].GetProperty("relativePath").GetString());
		}

		[Fact]
		public void Write_ExecutableWithoutRelativePathUsesTheName()
		{
			using JsonDocument document = WriteAndRead(FullSPS(), Mapping("tool.exe", null));

			Assert.Equal("tool.exe", document.RootElement.GetProperty("executables")[0].GetProperty("relativePath").GetString());
		}

		[Fact]
		public void Write_ExecutablesKeepTheOrder()
		{
			using JsonDocument document = WriteAndRead(FullSPS(), Mapping("First", "a.exe"), Mapping("Second", "b.exe"), Mapping("Third", "c.exe"));

			string[] names = document.RootElement.GetProperty("executables").EnumerateArray().Select(e => e.GetProperty("name").GetString()).ToArray();
			Assert.Equal(new string[] { "First", "Second", "Third" }, names);
		}

		[Fact]
		public void Write_IsIndentedUtf8WithoutBomAndNotEscapingTextForAgents()
		{
			SPSSchema sps = FullSPS();
			sps.Description = "Caffè & <tools> \"quoted\"";

			SPSSpyFile.Write(_rootFolder, sps, new ExecutableMapping[] { Mapping("App", "app.exe") });

			byte[] bytes = File.ReadAllBytes(Path.Combine(_rootFolder, SPSSpyFile.FileName));
			Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);

			string text = new UTF8Encoding(false, true).GetString(bytes);
			Assert.Contains("\n  \"schemaVersion\": 1,", text);
			Assert.Contains("Caffè & <tools> \\\"quoted\\\"", text);

			using JsonDocument document = JsonDocument.Parse(text);
			Assert.Equal("Caffè & <tools> \"quoted\"", document.RootElement.GetProperty("description").GetString());
		}

		[Fact]
		public void Write_OverwritesThePreviousFileCompletely()
		{
			string spyFilePath = Path.Combine(_rootFolder, SPSSpyFile.FileName);
			File.WriteAllText(spyFilePath, new string('x', 100000));
			SPSSpyFile.Write(_rootFolder, FullSPS(), new ExecutableMapping[] { Mapping("OpenCode", "OpenCode.exe"), Mapping("CLI", @"bin\cli.exe") });
			SPSSchema updated = FullSPS();
			updated.Version = "2.0.0";
			updated.Note = null;

			SPSSpyFile.Write(_rootFolder, updated, new ExecutableMapping[] { Mapping("OpenCode", "OpenCode.exe") });

			string text = File.ReadAllText(spyFilePath);
			Assert.DoesNotContain("xxxx", text);
			using JsonDocument document = JsonDocument.Parse(text);
			Assert.Equal("2.0.0", document.RootElement.GetProperty("version").GetString());
			Assert.Equal(string.Empty, document.RootElement.GetProperty("note").GetString());
			Assert.Equal(1, document.RootElement.GetProperty("executables").GetArrayLength());
		}

		#region Install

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

		private async Task<SPSInstallResult> InstallAsync(SPSSchema sps, string installFolder)
		{
			string packagePath = Path.Combine(_rootFolder, "program.exe");
			File.WriteAllText(packagePath, "content");

			SPSProcessor processor = new SPSProcessor(new ScriptedSPSSource(sps), new ConsoleFeedbackService(), new HttpSPSPackageDownloader(), new SPSPackageUnpacker(), new SPSAfterInstallScriptRunner());
			SPSInstallRequest request = new SPSInstallRequest { SPSId = "Spy_Program", SourcePackagePath = packagePath, DestinationFolder = installFolder, Action = SPSInstallAction.Install };
			return await processor.ProcessAsync(request, CancellationToken.None);
		}

		private static SPSSchema InstallSPS(string scriptAfterInstall, params SPSSchemaExe[] exes)
		{
			SPSSchema sps = FullSPS();
			sps.PackerFormat = "none";
			sps.ScriptAfterInstall = scriptAfterInstall;
			sps.MainExeNames = exes;
			return sps;
		}

		private static JsonDocument ReadSpyFile(string installFolder)
		{
			return JsonDocument.Parse(File.ReadAllText(Path.Combine(installFolder, SPSSpyFile.FileName)));
		}

		[Fact]
		public async Task Install_WritesTheSpyFileWithTheOriginalExecutablesWhenNoLauncherIsNeeded()
		{
			string installFolder = Path.Combine(_rootFolder, "target");

			SPSInstallResult result = await InstallAsync(InstallSPS("MakeDir Data", new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = @"bin\program.exe", ExeParameters = "/x" }), installFolder);

			Assert.Equal("success", result.Status);
			using JsonDocument document = ReadSpyFile(installFolder);
			Assert.Equal("OpenCode", document.RootElement.GetProperty("programName").GetString());
			JsonElement executable = Assert.Single(document.RootElement.GetProperty("executables").EnumerateArray());
			Assert.Equal("Program", executable.GetProperty("name").GetString());
			Assert.Equal(@"bin\program.exe", executable.GetProperty("relativePath").GetString());
			Assert.Equal("/x", executable.GetProperty("parameters").GetString());
		}

		[Fact]
		public async Task Install_WithoutScriptWritesTheSpyFile()
		{
			string installFolder = Path.Combine(_rootFolder, "target");

			SPSInstallResult result = await InstallAsync(InstallSPS(null, new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe" }), installFolder);

			Assert.Equal("success", result.Status);
			using JsonDocument document = ReadSpyFile(installFolder);
			Assert.Equal("program.exe", document.RootElement.GetProperty("executables")[0].GetProperty("relativePath").GetString());
		}

		[Fact]
		public async Task Install_SpyFileReflectsTheGeneratedLaunchersAndClearsTheirParameters()
		{
			string installFolder = Path.Combine(_rootFolder, "target");
			SPSSchema sps = InstallSPS("AddVar USERPROFILE=.\\USERPROFILE",
				new SPSSchemaExe { ExeName = "OpenCode", ExeFullRelativePath = "OpenCode.exe", ExeParameters = "--flag" },
				new SPSSchemaExe { ExeName = "OpenCode CLI", ExeFullRelativePath = @"resources\opencode-cli.exe" });

			SPSInstallResult result = await InstallAsync(sps, installFolder);

			Assert.Equal("success", result.Status);
			using JsonDocument document = ReadSpyFile(installFolder);
			JsonElement[] executables = document.RootElement.GetProperty("executables").EnumerateArray().ToArray();
			Assert.Equal(2, executables.Length);
			Assert.Equal("OpenCode", executables[0].GetProperty("name").GetString());
			Assert.Equal("OpenCode.exe.bat", executables[0].GetProperty("relativePath").GetString());
			Assert.Equal(string.Empty, executables[0].GetProperty("parameters").GetString());
			Assert.Equal("OpenCode CLI", executables[1].GetProperty("name").GetString());
			Assert.Equal("opencode-cli.exe.bat", executables[1].GetProperty("relativePath").GetString());
			Assert.True(File.Exists(Path.Combine(installFolder, "OpenCode.exe.bat")));
			Assert.True(File.Exists(Path.Combine(installFolder, "opencode-cli.exe.bat")));

			// The spy file and the install result describe the same executables.
			Assert.Equal(result.Executables.Select(e => e.ExeFullRelativePath).ToArray(), executables.Select(e => e.GetProperty("relativePath").GetString()).ToArray());
		}

		[Fact]
		public async Task Install_UpdateRewritesTheSpyFileCompletely()
		{
			string installFolder = Path.Combine(_rootFolder, "target");
			SPSSchema first = InstallSPS(null, new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe" });
			first.Version = "1.0";
			await InstallAsync(first, installFolder);

			SPSSchema second = InstallSPS("AddVar A=1", new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe" });
			second.Version = "2.0";
			SPSInstallResult result = await InstallAsync(second, installFolder);

			Assert.Equal("success", result.Status);
			using JsonDocument document = ReadSpyFile(installFolder);
			Assert.Equal("2.0", document.RootElement.GetProperty("version").GetString());
			Assert.Equal("program.exe.bat", document.RootElement.GetProperty("executables")[0].GetProperty("relativePath").GetString());
		}

		[Fact]
		public async Task Install_FailedScriptStillLeavesAValidSpyFileSoTheFolderCanBeUninstalled()
		{
			string installFolder = Path.Combine(_rootFolder, "target");

			SPSInstallResult result = await InstallAsync(InstallSPS("AddVar NOEQUAL", new SPSSchemaExe { ExeName = "Program", ExeFullRelativePath = "program.exe" }), installFolder);

			Assert.Equal("failed", result.Status);
			using JsonDocument document = ReadSpyFile(installFolder);
			Assert.Equal("program.exe", document.RootElement.GetProperty("executables")[0].GetProperty("relativePath").GetString());
		}

		[Fact]
		public async Task Uninstall_StillOnlyNeedsTheSpyFileToBePresent()
		{
			string installFolder = Path.Combine(_rootFolder, "target");
			Directory.CreateDirectory(installFolder);
			File.WriteAllText(Path.Combine(installFolder, SPSSpyFile.FileName), "not even json");

			SPSProcessor processor = new SPSProcessor(new ScriptedSPSSource(null), new ConsoleFeedbackService(), new HttpSPSPackageDownloader(), new SPSPackageUnpacker(), new SPSAfterInstallScriptRunner());
			SPSInstallResult result = await processor.ProcessAsync(new SPSInstallRequest { DestinationFolder = installFolder, Action = SPSInstallAction.Uninstall }, CancellationToken.None);

			Assert.Equal("success", result.Status);
			Assert.False(Directory.Exists(installFolder));
		}

		#endregion
	}
}
