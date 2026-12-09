//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Interfaces
{
	/// <summary>
	/// The unpacker used to unpack a package into a destination folder.
	/// </summary>
	public interface ISPSPackageUnpacker
	{
		/// <summary>
		/// Unpacks the package into the destination folder.
		/// </summary>
		/// <param name="packageFullPath">The full path of the package to unpack.</param>
		/// <param name="destinationFolder">The destination folder where the content has to be unpacked.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>True if the unpacking has been executed without errors.</returns>
		Task<bool> UnpackAsync(string packageFullPath, string destinationFolder, string packerFormat, CancellationToken cancellationToken);
	}
}
