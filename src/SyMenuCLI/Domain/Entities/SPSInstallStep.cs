//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// A single step of the installation process with its status and eventual message.
	/// </summary>
	public class SPSInstallStep
	{
		/// <summary>
		/// The step name. Ex. download, unpack, install, scriptAfterInstall.
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// The step status.
		/// </summary>
		public SPSInstallStepStatus Status { get; set; }

		/// <summary>
		/// The eventual error or information message.
		/// </summary>
		public string Message { get; set; }
	}
}
