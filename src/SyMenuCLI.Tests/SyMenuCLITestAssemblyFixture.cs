//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.Tests
{
	/// <summary>
	/// Helper that cleans the test folder before the tests run.
	/// </summary>
	public static class SyMenuCLITestAssemblyFixture
	{
		private const string SolutionFileName = "SyMenuCLI.slnx";
		private const string TestFolderName = "test";

		public static string GetTestRoot()
		{
			string directory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			while (!string.IsNullOrEmpty(directory) && !File.Exists(Path.Combine(directory, SolutionFileName)))
			{
				string parent = Path.GetDirectoryName(directory);
				if (string.IsNullOrEmpty(parent))
				{
					break;
				}

				directory = parent;
			}

			return directory;
		}

		private static bool _testFolderCleaned = false;

		public static void CleanTestFolder()
		{
			// The test folder is cleaned only once per test run.
			if (_testFolderCleaned)
			{
				return;
			}

			_testFolderCleaned = true;

			string testRoot = Path.Combine(GetTestRoot(), TestFolderName);
			if (!Directory.Exists(testRoot))
			{
				return;
			}

			foreach (string directory in Directory.GetDirectories(testRoot))
			{
				Directory.Delete(directory, true);
			}
		}
	}
}
