//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The information about the package (the downloadable archive or the local file) used during an installation.
	/// </summary>
	public class SPSPackageInfo
	{
		/// <summary>
		/// The full path of the package file. It is set when the package is a local file.
		/// </summary>
		public string FullPath { get; set; }

		/// <summary>
		/// The download url of the package. It is set when the package comes from the web.
		/// </summary>
		public string SourceUrl { get; set; }

		/// <summary>
		/// The package size in bytes.
		/// </summary>
		public long SizeBytes { get; set; }

		/// <summary>
		/// If true the package comes from a remote source, otherwise it is a local file.
		/// </summary>
		public bool IsRemote { get; set; }
	}
}
