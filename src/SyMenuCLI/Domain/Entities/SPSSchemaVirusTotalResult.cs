//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The VirusTotal analysis result of a SPS program.
	/// </summary>
	public class SPSSchemaVirusTotalResult
	{
		/// <summary>
		/// The VirusTotal permalink.
		/// </summary>
		public string Permalink { get; set; }

		/// <summary>
		/// The VirusTotal detection ratio.
		/// </summary>
		public string DetectionRatio { get; set; }
	}
}
