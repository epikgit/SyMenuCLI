//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace SyMenuCLI.Infrastructure.Helper
{
	/// <summary>
	/// Files and folders functions.
	/// </summary>
	public class FilesFoldersHelper
	{
		/// <summary>
		/// Get folder that host file path passed as parameter.
		/// Return string.empty if encounters problem in conversion.
		/// </summary>
		/// <param name="filePath"></param>
		public static string GetFolderFromFile(string filePath)
		{
			string folderPath = string.Empty;

			if (string.IsNullOrEmpty(filePath)) return folderPath;

			filePath = filePath.Trim();

			filePath = RelativePathResolve(filePath);

			try
			{
				FileInfo file = new FileInfo(filePath);
				folderPath = file.Directory.FullName;
			}
			catch { }

			return folderPath;
		}

		/// <summary>
		/// Resolve a relative path.
		/// </summary>
		/// <param name="relativePath">Relative path to translate in absolute.</param>
		private static string RelativePathResolve(string relativePath)
		{
			if (string.IsNullOrEmpty(relativePath))
			{
				return relativePath;
			}

			// Checks if is a relative path 
			bool hasEnclosingQuotes = false;

			if (relativePath.StartsWith("\""))
			{
				hasEnclosingQuotes = true;
				relativePath = relativePath.Replace("\"", "");
			}

			// Escaping the . with ^ leave the . to the next interpreter. It only remove the first ^
			if (relativePath.StartsWith("^.") || relativePath.StartsWith("^^."))
			{
				relativePath = relativePath.Substring(1);
			}

			// To resolve environment Variable
			if (relativePath.Contains("%"))
			{
				relativePath = Environment.ExpandEnvironmentVariables(relativePath);
			}

			if (hasEnclosingQuotes)
			{
				relativePath = "\"" + relativePath + "\"";
			}

			// Replace escaped \
			// It had caused an error on every network path and I can't remember why I added it in the 4.13v
			//if (relativePath.Contains("\\\\"))
			//{
			//	relativePath = relativePath.Replace("\\\\", "\\");
			//}
			return relativePath;
		}

		/// <summary>
		/// Extracts the file version in a string form from a file.
		/// If nothing has found, it returns string.empty.
		/// </summary>
		/// <param name="fullPath">The full path of the program.</param>
		public static string GetFileVersion(string fullPath)
		{
			string version = string.Empty;

			if (string.IsNullOrEmpty(fullPath))
			{
				return version;
			}

			FileInfo file = new FileInfo(fullPath);

			if (!file.Exists)
			{
				return version;
			}

			try
			{
				// Extract the version and description
				var versionInfo = FileVersionInfo.GetVersionInfo(file.FullName);

				// Check the product version
				version = string.IsNullOrEmpty(versionInfo.ProductVersion) ? string.Empty : versionInfo.ProductVersion;
				version = version.Replace(", ", ".");
				version = version.Replace(",", ".");


				// Check file version
				//string fileVersion = string.IsNullOrEmpty(versionInfo.FileVersion) ? string.Empty : versionInfo.FileVersion;
				// Mount the version by hand
				string fileVersion = $"{versionInfo.FileMajorPart}.{versionInfo.FileMinorPart}.{versionInfo.FileBuildPart}.{versionInfo.FilePrivatePart}";
				if (fileVersion == null || fileVersion.Replace(".", string.Empty) == string.Empty)
				{
					fileVersion = string.Empty;
				}
				// Just in case only a part of the version is filled
				fileVersion = fileVersion.Replace("...", ".");
				fileVersion = fileVersion.Replace("..", ".");

				// Check the major
				// I can't use ProductMajorPart because it doesn't extract the major from the ProductVersion but from the FileVersion (???)
				int fileVersionMajor = versionInfo.FileMajorPart;
				int productVersionMajor = 0;

				if (version != string.Empty)
				{
					if (version.IndexOf('.') > -1)
					{
						version = version.Substring(0, version.IndexOf('.'));
						int.TryParse(version, out productVersionMajor);
					}
				}

				// Chose the most recent major version
				if (fileVersionMajor > productVersionMajor)
				{
					version = fileVersion;
				}

				// Choose the longer one
				if (fileVersion.Length > version.Length)
				{
					version = fileVersion;
				}

				// Check if the build number is present 
				if (version.Where(sep => sep == '.').Count() == 3)
				{
					// Remove the build number if it's longher than 2 chars or equal to 0
					if ((version.Substring(version.LastIndexOf('.') + 1).Length > 2) || version.EndsWith(".0"))
					{
						version = version.Substring(0, version.LastIndexOf('.'));
					}
				}
			}
			catch
			{ }

			return version;
		}

		/// <summary>
		/// Moves files and sub folders with their content from sourceFolder to targetFolder.
		/// </summary>
		/// <param name="sourceFolder">The folder which content has to be moved.</param>
		/// <param name="targetFolder">The target folder.</param>
		public static void MoveFilesAndSubFromFolderToFolder(DirectoryInfo sourceFolder, DirectoryInfo targetFolder)
		{
			MoveCopyFilesAndSubFromFolderToFolder(sourceFolder, targetFolder, true);
		}

		/// <summary>
		/// Move an entire folder from a location to another.
		/// The target location is created in this procedure.
		/// </summary>
		/// <param name="sourceFolder"></param>
		/// <param name="targetFolder"></param>
		public static void MoveFolderToAnotherLocation(DirectoryInfo sourceFolder, DirectoryInfo targetFolder)
		{
			bool moveSuccessfull = true;
			try
			{
				if (sourceFolder.Exists && !targetFolder.Exists)
				{
					sourceFolder.MoveTo(targetFolder.FullName);
				}
			}
			catch (System.Exception ex)
			{
				Debug.WriteLine("SPSBuilder.Helper.FilsFoldersHelper.MoveFolderToAnotherLocation failure because of MsMpEng.exe" + Environment.NewLine + ex.ToString());
				moveSuccessfull = false;
			}

			if (!moveSuccessfull)
			{
				// Try again harder because the MS antimalware is often locking the unzipped files
				MoveCopyFilesAndSubFromFolderToFolder(sourceFolder, targetFolder, false);
				System.Threading.Thread.Sleep(3000);
				SafelyDeleteFolder(sourceFolder);
			}
		}

		/// <summary>
		/// Copies files and sub folders with their content from sourceFolder to targetFolder.
		/// </summary>
		/// <param name="sourceFolder">The folder which content has to be moved.</param>
		/// <param name="targetFolder">The target folder.</param>
		public static void CopyFilesAndSubFromFolderToFolder(DirectoryInfo sourceFolder, DirectoryInfo targetFolder)
		{
			MoveCopyFilesAndSubFromFolderToFolder(sourceFolder, targetFolder, false);
		}

		private static void MoveCopyFilesAndSubFromFolderToFolder(DirectoryInfo sourceFolder, DirectoryInfo targetFolder, bool deleteOriginal)
		{
			try
			{
				if (sourceFolder.Exists)
				{

					if (!targetFolder.Exists)
					{
						targetFolder.Create();
						targetFolder.Refresh();
					}

					//System.Console.WriteLine(string.Format("sourctFolder = {0}, targetFolder = {1}", sourceFolder, targetFolder));
					MoveCopyFilesFromFolderToFolder(sourceFolder, targetFolder, deleteOriginal);

					DirectoryInfo[] folders = sourceFolder.GetDirectories();

					// Copy the directories and preserve destination folder if already exist.
					foreach (DirectoryInfo directoryInfoSourceSub in folders)
					{
						DirectoryInfo directoryInfoTargetSub = new DirectoryInfo(Path.Combine(targetFolder.FullName, directoryInfoSourceSub.Name));
						MoveCopyFilesAndSubFromFolderToFolder(directoryInfoSourceSub, directoryInfoTargetSub, deleteOriginal);
						if (deleteOriginal)
						{
							try
							{
								directoryInfoSourceSub.Delete();
							}
							catch(System.Exception ex)
							{
								// Puts the library on safe for strange permission on deleting folders
								Debug.WriteLine("error");
							}
						}
					}
				}
			}
			catch (System.Exception ex)
			{
				Debug.WriteLine(ex);
			}
		}

		/// <summary>
		/// Moves files from sourceFolder to targetFolder.
		/// </summary>
		/// <param name="sourceFolder">The folder which content has to be moved.</param>
		/// <param name="targetFolder">The target folder.</param>
		public static void MoveFilesFromFolderToFolder(DirectoryInfo sourceFolder, DirectoryInfo targetFolder)
		{
			MoveCopyFilesFromFolderToFolder(sourceFolder, targetFolder, true);
		}

		/// <summary>
		/// Copy files from sourceFolder to targetFolder.
		/// </summary>
		/// <param name="sourceFolder">The folder which content has to be moved.</param>
		/// <param name="targetFolder">The target folder.</param>
		public static void CopyFilesFromFolderToFolder(DirectoryInfo sourceFolder, DirectoryInfo targetFolder)
		{
			MoveCopyFilesFromFolderToFolder(sourceFolder, targetFolder, false);
		}

		private static void MoveCopyFilesFromFolderToFolder(DirectoryInfo sourceFolder, DirectoryInfo targetFolder, bool deleteOriginal)
		{
			if (sourceFolder.Exists)
			{
				FileInfo[] files = sourceFolder.GetFiles();

				// Copy the files and overwrite destination files if they already exist.
				foreach (FileInfo currentFile in files)
				{
					currentFile.CopyTo(Path.Combine(targetFolder.FullName, currentFile.Name), true);

					if (deleteOriginal)
					{
						try
						{
							currentFile.Delete();
						}
						catch
						{
							// Puts the library on safe for strange permission on deleting files
						}
					}
				}
			}
		}

		/// <summary>
		/// Delete a folder if it exists.
		/// Return true in case the folder doesn't exist or when it succeded in deleting it.
		/// </summary>
		/// <param name="folderToDelete">The folder to safe delete.</param>
		public static bool SafelyDeleteFolder(DirectoryInfo folderToDelete)
		{
			if (folderToDelete.Exists)
			{
				try
				{
					folderToDelete.Delete(true);
				}
				catch (UnauthorizedAccessException)
				{
					try
					{
						// Tries to change the read only attribute to every files
						var files = folderToDelete.GetFiles("*", SearchOption.AllDirectories);
						foreach (var file in files)
						{
							File.SetAttributes(file.FullName, File.GetAttributes(file.FullName) & ~FileAttributes.ReadOnly);
						}
						folderToDelete.Delete(true);
					}
					catch
					{
						return false;
					}
				}
				catch (Exception)
				{
					return false;
				}
			}
			return true;
		}


		/// <summary>
		/// The wildcarded path resolution can be done only if the fullPath really exists.
		/// The returned list is a set of absolute paths without the wildcards.
		/// </summary>
		/// <param name="fullPath"></param>
		public static List<string> ResolveAbsolutePathWithWilcards(string fullPath)
		{
			List<string> resolvedPaths = new List<string>();

			if (!string.IsNullOrEmpty(fullPath))
			{
				try
				{
					// Resolves wildcards
					if (fullPath.IndexOfAny(new char[] { '*', '?' }, 0) > -1)
					{
						// It extracts the pattern part
						string pattern = Path.GetFileName(fullPath);

						// Gets the parent folder
						string parentFolder = fullPath.Substring(0, fullPath.Length - pattern.Length);

						if (Directory.Exists(parentFolder))
						{
							resolvedPaths.AddRange(Directory.GetFiles(parentFolder, pattern, SearchOption.TopDirectoryOnly));
							resolvedPaths.AddRange(Directory.GetDirectories(parentFolder, pattern, SearchOption.TopDirectoryOnly));
						}
					}
					else
					{
						resolvedPaths.Add(fullPath);
					}
				}
				catch
				{

				}
			}
			return resolvedPaths;
		}

		/// <summary>
		/// The wildcarded path resolution can be done only if the combined rootFolder and relativePath really exist.
		/// The returned list is a set of relative paths without the wildcards.
		/// </summary>
		/// <param name="rootFolder"></param>
		/// <param name="relativePath"></param>
		public static List<string> ResolveRelativePathWithWilcards(string rootFolder, string relativePath)
		{
			string resolvedParentFolder = null;
			string unresolvedParentFolder = null;

			if (!string.IsNullOrEmpty(rootFolder) && !string.IsNullOrEmpty(relativePath))
			{
				string pattern = Path.GetFileName(relativePath);
				resolvedParentFolder = Path.Combine(rootFolder, relativePath);
				unresolvedParentFolder = relativePath.Substring(0, relativePath.Length - pattern.Length);
			}

			List<string> resolvedPaths = ResolveAbsolutePathWithWilcards(resolvedParentFolder);
			List<string> relativePathsWildcardsResolved = new List<string>();
			foreach (string s in resolvedPaths)
			{
				relativePathsWildcardsResolved.Add(Path.Combine(unresolvedParentFolder, Path.GetFileName(s)));
			}
			return relativePathsWildcardsResolved;
		}

		/// <summary>
		/// Returns a filename based on the sourcefile and the targetMask, as used in the second argument in rename/copy operations.
		/// targetMask may contain wildcards (* and ?).
		/// 
		/// This follows the rules of: http://superuser.com/questions/475874/how-does-the-windows-rename-command-interpret-wildcards
		/// </summary>
		/// <param name="sourcefile">filename to change to target without wildcards</param>
		/// <param name="targetMask">mask with wildcards</param>
		/// <returns>a valid target filename given sourcefile and targetMask</returns>
		public static string ResolveTargetFileNameWithWildcards(string sourcefile, string targetMask)
		{
			try
			{
				// Validation
				if (string.IsNullOrEmpty(sourcefile) || string.IsNullOrEmpty(targetMask) || sourcefile.Contains("*") || sourcefile.Contains("?"))
				{
					return targetMask;
				}

				// Mo wildcards
				if (!targetMask.Contains("*") && !targetMask.Contains("?"))
				{
					return targetMask;
				}

				// Puts the source file in the same directory than the target mask
				// othewise it fails in case of asymmetric folder deepth
				sourcefile = Path.Combine(Path.GetDirectoryName(targetMask), Path.GetFileName(sourcefile));

				var maskReader = new StringReader(targetMask);
				var sourceReader = new StringReader(sourcefile);
				var targetBuilder = new StringBuilder();

				while (maskReader.Peek() != -1)
				{
					int current = maskReader.Read();
					int sourcePeek = sourceReader.Peek();
					switch (current)
					{
						case '*':
							int next = maskReader.Read();
							switch (next)
							{
								case -1:
								case '?':
									// Append all remaining characters from sourcefile
									targetBuilder.Append(sourceReader.ReadToEnd());
									break;
								default:
									// Read source until the last occurrance of 'next'.
									// We cannot seek in the StringReader, so we will create a new StringReader if needed
									string sourceTail = sourceReader.ReadToEnd();
									int lastIndexOf = sourceTail.LastIndexOf((char)next);
									// If not found, append everything and the 'next' char
									if (lastIndexOf == -1)
									{
										targetBuilder.Append(sourceTail);
										targetBuilder.Append((char)next);

									}
									else
									{
										string toAppend = sourceTail.Substring(0, lastIndexOf + 1);
										string rest = sourceTail.Substring(lastIndexOf + 1);
										sourceReader.Dispose();
										// go on with the rest...
										sourceReader = new StringReader(rest);
										targetBuilder.Append(toAppend);
									}
									break;
							}

							break;
						case '?':
							if (sourcePeek != -1 && sourcePeek != '.')
							{
								targetBuilder.Append((char)sourceReader.Read());
							}
							break;
						case '.':
							// eat all characters until the dot is found
							while (sourcePeek != -1 && sourcePeek != '.')
							{
								sourceReader.Read();
								sourcePeek = sourceReader.Peek();
							}

							targetBuilder.Append('.');
							// need to eat the . when we peeked it
							if (sourcePeek == '.')
								sourceReader.Read();

							break;
						default:
							if (sourcePeek != '.') sourceReader.Read(); // also consume the source's char if not .
							targetBuilder.Append((char)current);
							break;
					}
				}

				sourceReader.Dispose();
				maskReader.Dispose();
				return targetBuilder.ToString().TrimEnd('.', ' ');
			}
			catch { }
			return targetMask;
		}

		#region SyMenuCLI path helpers

		// The methods of this region have been added for SyMenuCLI; the rest of the class follows SPS Builder.
		// They handle the paths written in the .sps files, which use the Windows separator '\', and they accept both the '\'
		// and the '/' separators regardless of the host operating system. In this way a path from an .sps file is handled
		// identically when SyMenuCLI runs on Windows, Linux or macOS.

		/// <summary>
		/// Converts a path to a relative path with the Windows separator '\', without the leading '.\' and without the trailing '\'.
		/// Both the '\' and the '/' separators are accepted, regardless of the host operating system.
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
		/// Gets the file name of a path. Both the '\' and the '/' separators are accepted, regardless of the host operating system.
		/// </summary>
		/// <param name="path">The path.</param>
		public static string GetFileName(string path)
		{
			string windowsPath = ToWindowsRelativePath(path);
			return windowsPath.Substring(windowsPath.LastIndexOf('\\') + 1);
		}

		/// <summary>
		/// Removes the trailing directory separators of a full path, both '\' and '/', regardless of the host operating system,
		/// keeping the root of the file system ('/' or 'C:\').
		/// </summary>
		/// <param name="fullPath">The full path.</param>
		public static string TrimTrailingSeparators(string fullPath)
		{
			string root = Path.GetPathRoot(fullPath);
			string trimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			return trimmed.Length < root.Length ? root : trimmed;
		}

		#endregion
	}
}