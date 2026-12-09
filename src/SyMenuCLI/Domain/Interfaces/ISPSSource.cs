//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;

namespace SyMenuCLI.Domain.Interfaces
{
	/// <summary>
	/// The source of the SPS definitions. It hides to the install pipeline where an SPS comes from.
	/// The production source is the web API, the local file source exists only for debug and tests.
	/// </summary>
	public interface ISPSSource
	{
		/// <summary>
		/// Gets the SPS definition identified by the supplied id.
		/// </summary>
		/// <param name="id">The SPS id. Its meaning depends on the source: for the web API it is the program id (the program name with the spaces replaced by underscores).</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>The SPS definition.</returns>
		Task<SPSSchema> GetAsync(string id, CancellationToken cancellationToken);
	}
}
