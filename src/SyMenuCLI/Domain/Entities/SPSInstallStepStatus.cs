//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The status of a single step of the installation process.
	/// </summary>
	public enum SPSInstallStepStatus
	{
		/// <summary>The step is still in execution.</summary>
		Running = 0,

		/// <summary>The step has been executed without errors.</summary>
		Success = 1,

		/// <summary>The step has been executed with errors.</summary>
		Failed = 2,

		/// <summary>The step has not been executed.</summary>
		Skipped = 3
	}
}
