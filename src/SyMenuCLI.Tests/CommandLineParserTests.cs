//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.CommandLine;
using SyMenuCLI.Domain.Entities;
using System.Xml;
using System.Xml.Serialization;
using Xunit;

namespace SyMenuCLI.Tests
{
	public class CommandLineParserTests
	{
		private readonly CommandLineParser _parser = new CommandLineParser();

		private const string SolutionFileName = "SyMenuCLI.slnx";
		private const string TestFolderName = "test";
		private const string SPSFileName = "Database_Browser_Portable.sps";

		static CommandLineParserTests()
		{
			// The test folder is cleaned once at the beginning of the test run.
			SyMenuCLITestAssemblyFixture.CleanTestFolder();
		}

		private static string GetTestRoot()
		{
			// Resolve the solution root by walking up from the test output folder (bin\Debug\net10.0).
			string directory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			while (!string.IsNullOrEmpty(directory) && !File.Exists(Path.Combine(directory, SolutionFileName)))
			{
				string parent = Path.GetDirectoryName(directory);
				if (string.IsNullOrEmpty(parent))
				{
					break;
				}

				directory = parent;
			}

			return directory;
		}

		private static string GetSPSPath()
		{
			return Path.Combine(GetTestRoot(), TestFolderName, SPSFileName);
		}

		private static string GetDestinationFolder()
		{
			SPSSchema sps = LoadSPSSchema(GetSPSPath());
			string programName = (sps?.ProgramName ?? string.Empty).Replace(" ", "_");
			string version = sps?.Version ?? string.Empty;
			string baseFolderName = programName + "_" + version;

			string candidate = Path.Combine(GetTestRoot(), TestFolderName, baseFolderName);
			string folderName = baseFolderName;
			while (Directory.Exists(candidate))
			{
				folderName = folderName + "_";
				candidate = Path.Combine(GetTestRoot(), TestFolderName, folderName);
			}

			Directory.CreateDirectory(candidate);
			return candidate;
		}

		private static SPSSchema LoadSPSSchema(string spsPath)
		{
			using (var stringReader = new StringReader(File.ReadAllText(spsPath)))
			{
				using (var xmlReader = XmlReader.Create(stringReader))
				{
					var serializer = new XmlSerializer(typeof(SPSSchema));
					return (SPSSchema)serializer.Deserialize(xmlReader);
				}
			}
		}

		[Fact]
		public void Parse_InstallCommandWithPositionalSPSAndOptions_ShouldMapAllOptions()
		{
			// Arrange
			string spsPath = GetSPSPath();
			string destinationFolder = GetDestinationFolder();
			string[] args = new string[] { "--install", "--sps-file", spsPath, "--destination", destinationFolder, "--action", "update" };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.Equal("install", command.Name);
			Assert.Equal(spsPath, command.Options.SPSFilePath);
			Assert.Equal(destinationFolder, command.Options.DestinationFolder);
			Assert.Equal("update", command.Options.Action);
		}

		[Fact]
		public void Parse_DoubleDashInstallCommand_ShouldBeAccepted()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder();
			string[] args = new string[] { "--install", "--sps-file", GetSPSPath(), "--destination", destinationFolder };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.Equal("install", command.Name);
			Assert.Equal(GetSPSPath(), command.Options.SPSFilePath);
			Assert.Equal(destinationFolder, command.Options.DestinationFolder);
		}

		[Fact]
		public void Parse_OptionBeforePositionalArgument_ShouldMapAllOptions()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder();
			string[] args = new string[] { "--install", "--destination", destinationFolder, "Autoruns", "--action", "install" };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.Equal("install", command.Name);
			Assert.Equal("Autoruns", command.Options.SPSId);
			Assert.Null(command.Options.SPSFilePath);
			Assert.Equal(destinationFolder, command.Options.DestinationFolder);
			Assert.Equal("install", command.Options.Action);
		}

		[Fact]
		public void Parse_MissingOptions_ShouldKeepEmptyValues()
		{
			// Arrange
			string[] args = new string[] { "--install" };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.Equal("install", command.Name);
			Assert.Null(command.Options.SPSId);
			Assert.Null(command.Options.SPSFilePath);
			Assert.Null(command.Options.SourcePackagePath);
			Assert.Null(command.Options.DestinationFolder);
			Assert.Null(command.Options.Action);
		}

		[Fact]
		public void Parse_UnknownCommand_ShouldBePreserved()
		{
			// Arrange
			string[] args = new string[] { "--uninstall", "--sps-file", GetSPSPath() };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.Equal("uninstall", command.Name);
			Assert.Equal(GetSPSPath(), command.Options.SPSFilePath);
		}

		[Fact]
		public void Parse_UninstallCommandWithSPSAndDestination_ShouldMapAllOptions()
		{
			// Arrange
			string destinationFolder = @"D:\Sviluppo\SyMenuCLI\test\Autoruns";
			string[] args = new string[] { "--uninstall", "--sps-file", GetSPSPath(), "--destination", destinationFolder };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.Equal("uninstall", command.Name);
			Assert.Equal(GetSPSPath(), command.Options.SPSFilePath);
			Assert.Equal(destinationFolder, command.Options.DestinationFolder);
			Assert.Null(command.Options.SourcePackagePath);
		}

		[Fact]
		public void Parse_BareCommand_ShouldNotBeAccepted()
		{
			// Arrange
			string[] args = new string[] { "install", GetSPSPath() };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.NotEqual("install", command.Name);
		}

		[Fact]
		public void Parse_SingleDashCommand_ShouldNotBeAccepted()
		{
			// Arrange
			string[] args = new string[] { "-install", GetSPSPath() };

			// Act
			ParsedCommand command = _parser.Parse(args);

			// Assert
			Assert.NotEqual("install", command.Name);
		}
	}
}
