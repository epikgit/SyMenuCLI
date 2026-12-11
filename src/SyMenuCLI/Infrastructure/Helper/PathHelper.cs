//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Infrastructure.Helper
{
	/// <summary>
	/// Generic path helpers shared by the components of SyMenuCLI.
	/// Unlike FilesFoldersHelper, which follows SPS Builder, these helpers are specific to SyMenuCLI and do not depend on the operating system:
	/// the SPS paths are Windows paths even when SyMenuCLI runs on Linux or macOS.
	/// </summary>
	public static class PathHelper
	{
		/// <summary>
		/// Converts a path to a relative path with the Windows separator '\', without the leading '.\' and without the trailing '\'.
		/// A path that is only '.' is returned as '.'.
		/// </summary>
		/// <param name="path">The path.</param>
		public static string ToWindowsRelativePath(string path)
		{
			string windowsPath = (path ?? string.Empty).Trim().Replace('/', '\\');
			while (windowsPath.StartsWith(".\\", StringComparison.Ordinal))
			{
				windowsPath = windowsPath.Substring(2);
			}

			return windowsPath.TrimEnd('\\');
		}

		/// <summary>
		/// Gets the file name of a path with the Windows or the Unix separator, whatever the operating system is.
		/// </summary>
		/// <param name="path">The path.</param>
		public static string GetFileName(string path)
		{
			string windowsPath = ToWindowsRelativePath(path);
			return windowsPath.Substring(windowsPath.LastIndexOf('\\') + 1);
		}

		/// <summary>
		/// Removes the trailing directory separators of a full path, keeping the root of the file system ('/' or 'C:\').
		/// </summary>
		/// <param name="fullPath">The full path.</param>
		public static string TrimTrailingSeparators(string fullPath)
		{
			string root = Path.GetPathRoot(fullPath);
			string trimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			return trimmed.Length < root.Length ? root : trimmed;
		}
	}
}
