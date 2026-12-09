//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;

namespace SyMenuCLI.Domain.Interfaces
{
	/// <summary>
	/// The feedback service used by the installation process to communicate with the caller.
	/// </summary>
	public interface IFeedbackService
	{
		/// <summary>
		/// Writes a raw progress message.
		/// </summary>
		/// <param name="message">The message to write.</param>
		void WriteProgress(string message);

		/// <summary>
		/// Reports the status of a single installation step.
		/// </summary>
		/// <param name="stepName">The step name. Ex. download, unpack, install, scriptAfterInstall.</param>
		/// <param name="status">The step status.</param>
		/// <param name="message">The eventual error or information message.</param>
		void ReportStep(string stepName, SPSInstallStepStatus status, string message);
	}
}
