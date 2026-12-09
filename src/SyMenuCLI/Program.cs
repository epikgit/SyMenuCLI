//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.CommandLine;
using SyMenuCLI.Commands;

namespace SyMenuCLI.Cli
{
	/// <summary>
	/// The SyMenu CLI command line entry point.
	/// </summary>
	public static class Program
	{
		public static async Task<int> Main(string[] args)
		{
			try
			{
				CommandLineParser parser = new CommandLineParser();
				ParsedCommand command = parser.Parse(args);

				if (string.Equals(command.Name, "install", StringComparison.OrdinalIgnoreCase) || string.Equals(command.Name, "uninstall", StringComparison.OrdinalIgnoreCase))
				{
					return await InstallCommand.ExecuteAsync(command, CancellationToken.None).ConfigureAwait(false);
				}

				Console.Error.WriteLine($"The command '{command.Name}' is not supported.");
				return 2;
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine($"Fatal error: {ex.Message}");
				return 1;
			}
		}
	}
}
