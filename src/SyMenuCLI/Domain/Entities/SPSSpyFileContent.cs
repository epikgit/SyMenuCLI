//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The content of the spy file .sps-install.json. It tells to SyMenuCLI and to the agents what has been installed and how to run it.
	/// The file is written as indented UTF-8 JSON with camelCase property names and it is completely rewritten at every install or update.
	/// The properties without a value are written as empty strings, so every property is always present.
	/// </summary>
	public class SPSSpyFileContent
	{
		/// <summary>
		/// The version of the spy file format.
		/// </summary>
		public int SchemaVersion { get; set; }

		/// <summary>
		/// The SPS program name.
		/// </summary>
		public string ProgramName { get; set; }

		/// <summary>
		/// The installed program version.
		/// </summary>
		public string Version { get; set; }

		/// <summary>
		/// The SPS platform of the installed program.
		/// </summary>
		public string Platform { get; set; }

		/// <summary>
		/// The executables to run to start the installed program.
		/// </summary>
		public List<SPSSpyFileExecutable> Executables { get; set; }

		/// <summary>
		/// The release date with the yyyy-MM-dd format. It is empty when the SPS has no release date.
		/// </summary>
		public string ReleaseDate { get; set; }

		/// <summary>
		/// The SPS category.
		/// </summary>
		public string Category { get; set; }

		/// <summary>
		/// The SPS description.
		/// </summary>
		public string Description { get; set; }

		/// <summary>
		/// The program publisher web site.
		/// </summary>
		public string ProgramPublisherWebSite { get; set; }

		/// <summary>
		/// True if the program can be used from the command line.
		/// </summary>
		public bool HasCommandLine { get; set; }

		/// <summary>
		/// The stealth setting of the SPS.
		/// </summary>
		public string Stealth { get; set; }

		/// <summary>
		/// The dependency of the SPS.
		/// </summary>
		public string Dependency { get; set; }

		/// <summary>
		/// The note of the SPS.
		/// </summary>
		public string Note { get; set; }
	}
}
