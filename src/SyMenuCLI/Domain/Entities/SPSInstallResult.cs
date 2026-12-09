//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The result of a single SPS installation process.
	/// </summary>
	public class SPSInstallResult
	{
		/// <summary>
		/// The final status. Ex. success, failed.
		/// </summary>
		public string Status { get; set; }

		/// <summary>
		/// The action that has been applied.
		/// </summary>
		public string Action { get; set; }

		/// <summary>
		/// The installed program name.
		/// </summary>
		public string ProgramName { get; set; }

		/// <summary>
		/// The installed program version.
		/// </summary>
		public string Version { get; set; }

		/// <summary>
		/// The destination folder.
		/// </summary>
		public string DestinationFolder { get; set; }

		/// <summary>
		/// The package info.
		/// </summary>
		public SPSPackageInfo Package { get; set; }

		/// <summary>
		/// The mapped executables with their installed full paths and parameters.
		/// </summary>
		public List<ExecutableMapping> Executables { get; set; }

		/// <summary>
		/// The list of the occurred errors.
		/// </summary>
		public List<string> Errors { get; set; }

		/// <summary>
		/// The stealth setting of the installed SPS program.
		/// </summary>
		public string Stealth { get; set; }

		/// <summary>
		/// The dependency of the installed SPS program.
		/// </summary>
		public string Dependency { get; set; }

		/// <summary>
		/// The SPS publisher name of the installed program.
		/// </summary>
		public string SPSPublisher { get; set; }

		/// <summary>
		/// The SPS license of the installed program.
		/// </summary>
		public string SPSLicense { get; set; }

		/// <summary>
		/// The SPS program report of the installed program.
		/// </summary>
		public string SPSProgramReport { get; set; }

		/// <summary>
		/// The note of the installed SPS program.
		/// </summary>
		public string Note { get; set; }

		/// <summary>
		/// The VirusTotal permalink of the installed SPS program.
		/// </summary>
		public string VirusTotalPermalink { get; set; }

		/// <summary>
		/// The VirusTotal detection ratio of the installed SPS program.
		/// </summary>
		public string VirusTotalDetectionRatio { get; set; }
	}
}
