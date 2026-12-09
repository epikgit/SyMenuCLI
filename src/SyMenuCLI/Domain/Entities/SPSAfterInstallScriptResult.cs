//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The result of the script after install execution.
	/// </summary>
	public class SPSAfterInstallScriptResult
	{
		/// <summary>
		/// The errors occurred during the execution.
		/// </summary>
		public List<string> Errors { get; set; }

		/// <summary>
		/// The environment variable operations defined by the script.
		/// </summary>
		public List<SPSEnvVarOperation> EnvVarOperations { get; set; }
	}
}
