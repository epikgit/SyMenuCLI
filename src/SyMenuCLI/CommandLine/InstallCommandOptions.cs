//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.CommandLine
{
	/// <summary>
	/// The options of the install command.
	/// </summary>
	public class InstallCommandOptions
	{
		/// <summary>
		/// The id of the SPS program (the program name with the spaces replaced by underscores). It is resolved through the web API.
		/// </summary>
		public string SpsId { get; set; }

		/// <summary>
		/// DEBUG/TEST ONLY. The local full path of an SPS definition file (option --sps-file).
		/// When it is set the SPS is read from the file instead of the web API.
		/// It is null when the option has not been specified.
		/// </summary>
		public string SpsFilePath { get; set; }

		/// <summary>
		/// The local full path of the package to install. If it is empty the package is downloaded from the SPS DownloadUrl.
		/// </summary>
		public string SourcePackagePath { get; set; }

		/// <summary>
		/// The destination folder where the package has to be installed.
		/// </summary>
		public string DestinationFolder { get; set; }

		/// <summary>
		/// The action to apply. Ex. install, update.
		/// </summary>
		public string Action { get; set; }
	}
}
