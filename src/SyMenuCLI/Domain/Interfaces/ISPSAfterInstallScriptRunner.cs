//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;

namespace SyMenuCLI.Domain.Interfaces
{
	/// <summary>
	/// The script after install runner used to execute the operations defined after the installation.
	/// </summary>
	public interface ISPSAfterInstallScriptRunner
	{
		/// <summary>
		/// Runs the script after install.
		/// </summary>
		/// <param name="applicationFolder">The application folder where the script operations start from.</param>
		/// <param name="script">The script to process.</param>
		/// <param name="isNewInstall">If true it is a new installation otherwise it is an update.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>The script execution result with the errors and the environment variable operations.</returns>
		Task<SPSAfterInstallScriptResult> RunAsync(string applicationFolder, string script, bool isNewInstall, CancellationToken cancellationToken);
	}
}
