//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// An environment variable operation defined by the script after install.
	/// </summary>
	public class SPSEnvVarOperation
	{
		/// <summary>
		/// The environment variable name.
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// The environment variable value. It is empty when the variable has to be deleted.
		/// </summary>
		public string Value { get; set; }

		/// <summary>
		/// If true the variable has to be added or updated, otherwise it has to be deleted.
		/// </summary>
		public bool IsAdd { get; set; }
	}
}
