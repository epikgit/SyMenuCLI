//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.CommandLine;
using SyMenuCLI.Commands;
using SyMenuCLI.Domain.Entities;
using Xunit;

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Functional tests for the uninstall flow.
	/// The uninstall works only on the destination folder and deletes it only when it contains the SyMenuCLI spy file.
	/// </summary>
	public class FlowTestsSPSUninstall
	{
		private const string SolutionFileName = "SyMenuCLI.slnx";
		private const string TestFolderName = "test";

		static FlowTestsSPSUninstall()
		{
			// The test folder is cleaned once at the beginning of the test run.
			SyMenuCLITestAssemblyFixture.CleanTestFolder();
		}

		private static string GetTestRoot()
		{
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

		private static string GetDestinationFolder(string spsFileName)
		{
			string baseFolderName = Path.GetFileNameWithoutExtension(spsFileName);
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

		/// <summary>
		/// Runs the uninstall flow for an existing destination folder that contains the spy file and verifies the folder has been removed.
		/// </summary>
		[Fact]
		public async Task Uninstall_RemovingExistingDestinationFolderWithSpyFile_ShouldReturnSuccess()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder("Autoruns.sps");
			File.WriteAllText(Path.Combine(destinationFolder, "file.txt"), "content");
			File.WriteAllBytes(Path.Combine(destinationFolder, SPSSpyFile.FileName), Array.Empty<byte>());
			CommandLineParser parser = new CommandLineParser();
			ParsedCommand command = parser.Parse(new string[] { "--uninstall", "--destination", destinationFolder });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(0, exitCode);
			Assert.False(Directory.Exists(destinationFolder));
		}

		/// <summary>
		/// Runs the uninstall flow for an existing destination folder that does not contain the spy file and verifies that the folder is not deleted.
		/// </summary>
		[Fact]
		public async Task Uninstall_RemovingDestinationFolderWithoutSpyFile_ShouldReturnFailure()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder("Autoruns.sps");
			string filePath = Path.Combine(destinationFolder, "file.txt");
			File.WriteAllText(filePath, "content");
			CommandLineParser parser = new CommandLineParser();
			ParsedCommand command = parser.Parse(new string[] { "--uninstall", "--destination", destinationFolder });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(1, exitCode);
			Assert.True(Directory.Exists(destinationFolder));
			Assert.True(File.Exists(filePath));
		}

		/// <summary>
		/// Runs the uninstall flow for a destination folder that has not been installed yet and verifies a success result.
		/// </summary>
		[Fact]
		public async Task Uninstall_RemovingMissingDestinationFolder_ShouldReturnSuccess()
		{
			// Arrange
			string destinationFolder = Path.Combine(GetTestRoot(), TestFolderName, "NotInstalled_Autoruns");
			CommandLineParser parser = new CommandLineParser();
			ParsedCommand command = parser.Parse(new string[] { "--uninstall", "--destination", destinationFolder });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(0, exitCode);
			Assert.False(Directory.Exists(destinationFolder));
		}
	}
}
