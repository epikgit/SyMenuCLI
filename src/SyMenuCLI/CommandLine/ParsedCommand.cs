//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.CommandLine
{
	/// <summary>
	/// The parsed command with its options.
	/// </summary>
	public class ParsedCommand
	{
		/// <summary>
		/// The command name. Ex. install.
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// The command options.
		/// </summary>
		public InstallCommandOptions Options { get; set; }
	}
}
