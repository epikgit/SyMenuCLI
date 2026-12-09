//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.CommandLine;
using SyMenuCLI.Commands;
using Xunit;

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Functional tests for the single SPS install flow, including the remote package download.
	/// One install test per supported SPS file.
	/// Before testing, create a test folder in the solution root and download there the required SPS.
	/// </summary>
	/// <remarks>
	/// Real command lines that can be launched from the CLI for the tested scenarios:
	/// <code>--install --sps-file "D:\Sviluppo\SyMenuCLI\test\Autoruns.sps" --destination "D:\Sviluppo\SyMenuCLI\test\Autoruns"</code>
	/// <code>--install --sps-file "D:\Sviluppo\SyMenuCLI\test\Database_Browser_Portable.sps" --destination "D:\Sviluppo\SyMenuCLI\test\Database_Browser_Portable"</code>
	/// <code>--install --sps-file "D:\Sviluppo\SyMenuCLI\test\12-Ants_(x64).sps" --destination "D:\Sviluppo\SyMenuCLI\test\12-Ants_(x64)"</code>
	/// </remarks>
	public class FlowTestsSPSInstallRemote
	{
		private const string SolutionFileName = "SyMenuCLI.slnx";
		private const string TestFolderName = "test";

		static FlowTestsSPSInstallRemote()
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

		private static string GetSPSPath(string spsFileName)
		{
			return Path.Combine(GetTestRoot(), TestFolderName, spsFileName);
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
		/// Runs the complete install flow for the Autoruns SPS using a remote package download.
		/// </summary>
		/// <remarks>
		/// Real command line example:
		/// <code>--install --sps-file "D:\Sviluppo\SyMenuCLI\test\Autoruns.sps" --destination "D:\Sviluppo\SyMenuCLI\test\Autoruns"</code>
		/// </remarks>
		[Fact]
		public async Task Install_Autoruns()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder("Autoruns.sps");
			CommandLineParser parser = new CommandLineParser();
			ParsedCommand command = parser.Parse(new string[] { "--install", "--sps-file", GetSPSPath("Autoruns.sps"), "--destination", destinationFolder });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(0, exitCode);
		}

		/// <summary>
		/// Runs the complete install flow for the Database Browser Portable SPS using a remote package download.
		/// </summary>
		/// <remarks>
		/// Real command line example:
		/// <code>--install --sps-file "D:\Sviluppo\SyMenuCLI\test\Database_Browser_Portable.sps" --destination "D:\Sviluppo\SyMenuCLI\test\Database_Browser_Portable"</code>
		/// </remarks>
		[Fact]
		public async Task Install_DatabaseBrowserPortable()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder("Database_Browser_Portable.sps");
			CommandLineParser parser = new CommandLineParser();
			ParsedCommand command = parser.Parse(new string[] { "--install", "--sps-file", GetSPSPath("Database_Browser_Portable.sps"), "--destination", destinationFolder });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(0, exitCode);
		}

		/// <summary>
		/// Runs the complete install flow for the 12 Ants SPS using a remote package download.
		/// </summary>
		/// <remarks>
		/// Real command line example:
		/// <code>--install --sps-file "D:\Sviluppo\SyMenuCLI\test\12-Ants_(x64).sps" --destination "D:\Sviluppo\SyMenuCLI\test\12-Ants_(x64)"</code>
		/// </remarks>
		[Fact]
		public async Task Install_12Ants()
		{
			// Arrange
			string destinationFolder = GetDestinationFolder("12-Ants_(x64).sps");
			CommandLineParser parser = new CommandLineParser();
			ParsedCommand command = parser.Parse(new string[] { "--install", "--sps-file", GetSPSPath("12-Ants_(x64).sps"), "--destination", destinationFolder });

			// Act
			int exitCode = await InstallCommand.ExecuteAsync(command, CancellationToken.None);

			// Assert
			Assert.Equal(0, exitCode);
		}
	}
}
