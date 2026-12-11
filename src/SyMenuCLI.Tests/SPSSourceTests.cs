//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Application.Actions;
using SyMenuCLI.CommandLine;
using SyMenuCLI.Commands;
using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using SyMenuCLI.Infrastructure.Diagnostics;
using SyMenuCLI.Infrastructure.Downloading;
using SyMenuCLI.Infrastructure.Feedback;
using SyMenuCLI.Infrastructure.Scripting;
using SyMenuCLI.Infrastructure.Sources;
using SyMenuCLI.Infrastructure.Unpacking;
using Xunit;

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Tests of the SPS sources and of their selection. They do not need the network, the web API or external tools.
	/// </summary>
	public class SPSSourceTests
	{
		private readonly CommandLineParser _parser = new CommandLineParser();

		private const string MinimalSPS = @"<?xml version=""1.0"" encoding=""utf-8""?>
<SPSSchema xmlns=""http://spsconsortium.net/schema/SPS.xsd"">
  <ProgramName>Test Program</ProgramName>
  <Version>1.2.3</Version>
  <PackerFormat>none</PackerFormat>
</SPSSchema>";

		/// <summary>
		/// An SPS source that returns a fixed SPS and remembers the requested id.
		/// </summary>
		private class FakeSPSSource : ISPSSource
		{
			public string RequestedId { get; private set; }

			public Task<SPSSchema> GetAsync(string id, CancellationToken cancellationToken)
			{
				RequestedId = id;
				return Task.FromResult(new SPSSchema { ProgramName = "Fake Program", Version = "9.9", PackerFormat = "none" });
			}
		}

		[Fact]
		public void ResolveSource_WithProgramId_ShouldUseWebApiSource()
		{
			// Arrange
			ParsedCommand command = _parser.Parse(new string[] { "--install", "Autoruns", "--destination", "x" });

			// Act
			ISPSSource source = InstallCommand.ResolveSource(command.Options, out string spsId);

			// Assert
			Assert.IsType<WebApiSPSSource>(source);
			Assert.Equal("Autoruns", spsId);
		}

		[Fact]
		public void ResolveSource_WithSPSFileOption_ShouldUseLocalFileSource()
		{
			// Arrange
			ParsedCommand command = _parser.Parse(new string[] { "--install", "--sps-file", "some.sps", "--destination", "x" });

			// Act
			ISPSSource source = InstallCommand.ResolveSource(command.Options, out string spsId);

			// Assert
			Assert.IsType<LocalFileSPSSource>(source);
			Assert.Equal("some.sps", spsId);
		}

		[Fact]
		public void ResolveSource_WithEmptySPSFileOption_ShouldNotFallBackToWebApiSource()
		{
			// Arrange
			ParsedCommand command = _parser.Parse(new string[] { "--install", "--sps-file" });

			// Act
			ISPSSource source = InstallCommand.ResolveSource(command.Options, out string spsId);

			// Assert
			Assert.IsType<LocalFileSPSSource>(source);
			Assert.True(string.IsNullOrWhiteSpace(spsId));
		}

		[Fact]
		public async Task WebApiSource_GetAsync_ShouldReportThatItIsNotAvailableYet()
		{
			// Arrange
			WebApiSPSSource source = new WebApiSPSSource();

			// Act
			NotImplementedException exception = await Assert.ThrowsAsync<NotImplementedException>(() => source.GetAsync("Autoruns", CancellationToken.None));

			// Assert
			Assert.Contains("not available yet", exception.Message);
			Assert.Equal(WebApiSPSSource.BaseUrlPlaceholder, source.BaseUrl);
		}

		[Fact]
		public async Task LocalFileSource_GetAsync_ShouldReadTheSPSFromTheFile()
		{
			// Arrange
			string spsPath = Path.Combine(Path.GetTempPath(), "SyMenuCLI_test_" + Guid.NewGuid().ToString("N") + ".sps");
			File.WriteAllText(spsPath, MinimalSPS);

			try
			{
				// Act
				SPSSchema sps = await new LocalFileSPSSource().GetAsync(spsPath, CancellationToken.None);

				// Assert
				Assert.Equal("Test Program", sps.ProgramName);
				Assert.Equal("1.2.3", sps.Version);
			}
			finally
			{
				File.Delete(spsPath);
			}
		}

		[Fact]
		public async Task LocalFileSource_GetAsync_WithMissingFile_ShouldThrowFileNotFound()
		{
			// Arrange
			string spsPath = Path.Combine(Path.GetTempPath(), "SyMenuCLI_missing_" + Guid.NewGuid().ToString("N") + ".sps");

			// Act and assert
			await Assert.ThrowsAsync<FileNotFoundException>(() => new LocalFileSPSSource().GetAsync(spsPath, CancellationToken.None));
		}

		[Fact]
		public async Task Processor_ShouldTakeTheSPSFromTheSuppliedSource()
		{
			// Arrange: the processor does not know where the SPS comes from; the package is supplied locally so no network is needed.
			string workFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_test_" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(workFolder);
			string packagePath = Path.Combine(workFolder, "program.exe");
			File.WriteAllText(packagePath, "content");
			string destinationFolder = Path.Combine(workFolder, "installed");

			FakeSPSSource source = new FakeSPSSource();
			SPSProcessor processor = new SPSProcessor(source, new ConsoleFeedbackService(), new HttpSPSPackageDownloader(), new SPSPackageUnpacker(), new SPSAfterInstallScriptRunner());
			SPSInstallRequest request = new SPSInstallRequest { SPSId = "Fake_Program", SourcePackagePath = packagePath, DestinationFolder = destinationFolder, Action = SPSInstallAction.Install };

			try
			{
				// Act
				SPSInstallResult result = await processor.ProcessAsync(request, CancellationToken.None);

				// Assert
				Assert.Equal("success", result.Status);
				Assert.Equal("Fake_Program", source.RequestedId);
				Assert.Equal("Fake Program", result.ProgramName);
				Assert.True(File.Exists(Path.Combine(destinationFolder, "program.exe")));

				// The install marks the destination folder with the spy file that describes the installed program.
				string spyFilePath = Path.Combine(destinationFolder, SPSSpyFile.FileName);
				Assert.True(File.Exists(spyFilePath));
				using (System.Text.Json.JsonDocument spyFile = System.Text.Json.JsonDocument.Parse(File.ReadAllText(spyFilePath)))
				{
					Assert.Equal(1, spyFile.RootElement.GetProperty("schemaVersion").GetInt32());
					Assert.Equal("Fake Program", spyFile.RootElement.GetProperty("programName").GetString());
					Assert.Equal("9.9", spyFile.RootElement.GetProperty("version").GetString());
				}
			}
			finally
			{
				Directory.Delete(workFolder, true);
			}
		}

		/// <summary>
		/// An SPS source that fails when it is asked for an SPS. It proves that the uninstall does not use the SPS definition.
		/// </summary>
		private class FailingSPSSource : ISPSSource
		{
			public Task<SPSSchema> GetAsync(string id, CancellationToken cancellationToken)
			{
				throw new InvalidOperationException("The SPS source must not be used by the uninstall.");
			}
		}

		[Fact]
		public async Task Uninstall_ShouldNotUseTheSPSSource()
		{
			// Arrange
			string workFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_test_" + Guid.NewGuid().ToString("N"));
			string destinationFolder = Path.Combine(workFolder, "installed");
			Directory.CreateDirectory(destinationFolder);
			File.WriteAllBytes(Path.Combine(destinationFolder, SPSSpyFile.FileName), Array.Empty<byte>());

			SPSProcessor processor = new SPSProcessor(new FailingSPSSource(), new ConsoleFeedbackService(), new HttpSPSPackageDownloader(), new SPSPackageUnpacker(), new SPSAfterInstallScriptRunner());
			SPSInstallRequest request = new SPSInstallRequest { DestinationFolder = destinationFolder, Action = SPSInstallAction.Uninstall };

			try
			{
				// Act
				SPSInstallResult result = await processor.ProcessAsync(request, CancellationToken.None);

				// Assert
				Assert.Equal("success", result.Status);
				Assert.Empty(result.Errors);
				Assert.False(Directory.Exists(destinationFolder));
			}
			finally
			{
				if (Directory.Exists(workFolder))
				{
					Directory.Delete(workFolder, true);
				}
			}
		}

		[Fact]
		public async Task InstallCommand_WithProgramId_ShouldFailBecauseTheWebApiIsNotAvailableYet()
		{
			// Arrange
			ParsedCommand command = _parser.Parse(new string[] { "--install", "Autoruns", "--destination", Path.Combine(Path.GetTempPath(), "SyMenuCLI_never_created") });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(1, exitCode);
		}
	}
}
