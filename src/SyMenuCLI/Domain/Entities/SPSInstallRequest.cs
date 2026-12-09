//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The request of a single SPS installation.
	/// </summary>
	public class SPSInstallRequest
	{
		/// <summary>
		/// The id of the SPS program to process. It is resolved by the SPS source (see <see cref="SyMenuCLI.Domain.Interfaces.ISPSSource"/>).
		/// </summary>
		public string SpsId { get; set; }

		/// <summary>
		/// The local full path of the package to install. If it is empty the package is downloaded from the SPS DownloadUrl.
		/// </summary>
		public string SourcePackagePath { get; set; }

		/// <summary>
		/// The destination folder where the package has to be installed.
		/// </summary>
		public string DestinationFolder { get; set; }

		/// <summary>
		/// The action to apply.
		/// </summary>
		public SPSInstallAction Action { get; set; }
	}
}
