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

		/// <summary>
		/// The working directory defined by the script, relative to the application folder and with the Windows separator '\'.
		/// It is null when the script does not define it or when it is the application folder itself (.\).
		/// </summary>
		public string WorkingDirectory { get; set; }
	}
}
