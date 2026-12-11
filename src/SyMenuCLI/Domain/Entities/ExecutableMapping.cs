//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The mapping between an SPS executable and the installed full path with its eventual parameters.
	/// </summary>
	public class ExecutableMapping
	{
		/// <summary>
		/// The executable name.
		/// </summary>
		public string ExeName { get; set; }

		/// <summary>
		/// The executable relative full path inside the installed folder.
		/// </summary>
		public string ExeFullRelativePath { get; set; }

		/// <summary>
		/// The executable parameters.
		/// </summary>
		public string ExeParameters { get; set; }

		/// <summary>
		/// The installed full path of the executable.
		/// </summary>
		public string InstalledFullPath { get; set; }

		/// <summary>
		/// The complete command line to run the executable. It is empty when the executable parameters are not required.
		/// </summary>
		public string CommandLine { get; set; }

		/// <summary>
		/// Gets the executable path relative to the destination folder: the full relative path or, when it is missing, the executable name.
		/// </summary>
		public string GetRelativePath()
		{
			return !string.IsNullOrEmpty(ExeFullRelativePath) ? ExeFullRelativePath : ExeName;
		}
	}
}
