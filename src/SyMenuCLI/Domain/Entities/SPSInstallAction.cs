//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The action that has to be applied on a single SPS program.
	/// </summary>
	public enum SPSInstallAction
	{
		/// <summary>The program has not to be installed yet.</summary>
		Install = 0,

		/// <summary>An already installed program has to be updated.</summary>
		Update = 1,

		/// <summary>The already installed program has to be removed.</summary>
		Uninstall = 2
	}
}
