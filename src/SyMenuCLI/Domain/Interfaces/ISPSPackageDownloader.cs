//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;

namespace SyMenuCLI.Domain.Interfaces
{
	/// <summary>
	/// The downloader used to fetch the package of a single SPS program from the web.
	/// </summary>
	public interface ISPSPackageDownloader
	{
		/// <summary>
		/// Downloads the package from the web.
		/// </summary>
		/// <param name="downloadUrl">The download url.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <param name="progressCallback">Optional callback to report the download progress (downloaded bytes, total bytes).</param>
		/// <returns>The package info.</returns>
		Task<SPSPackageInfo> DownloadAsync(string downloadUrl, CancellationToken cancellationToken, Action<long, long> progressCallback = null);
	}
}
