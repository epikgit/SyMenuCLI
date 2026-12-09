//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The spy file that marks a folder as installed by SyMenuCLI. It has a fixed name and for now it is created empty.
	/// </summary>
	public static class SPSSpyFile
	{
		/// <summary>
		/// The fixed name of the spy file stored in the destination folder of the installed program.
		/// </summary>
		public const string FileName = ".sps-install.json";
	}
}
