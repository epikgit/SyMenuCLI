//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// An executable listed in the spy file. It is the executable an agent has to run to start the installed program.
	/// </summary>
	public class SPSSpyFileExecutable
	{
		/// <summary>
		/// The executable name.
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// The path relative to the program installation folder, with the Windows separator '\'.
		/// It points to the generated .bat launcher in the root folder when a launcher has been generated for the executable.
		/// </summary>
		public string RelativePath { get; set; }

		/// <summary>
		/// The parameters to pass to the executable. It is empty when they are already part of a generated .bat launcher.
		/// </summary>
		public string Parameters { get; set; }
	}
}
