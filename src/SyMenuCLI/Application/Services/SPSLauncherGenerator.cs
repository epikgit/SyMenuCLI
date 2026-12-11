//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using System.Text;

namespace SyMenuCLI.Application.Services
{
	/// <summary>
	/// Generates the .bat launchers of the program executables.
	/// A launcher sets the environment variables and the working directory defined by the script after install and then runs the executable
	/// passing through the command line arguments of the caller. The launchers are generated only when they are needed, so an agent
	/// can run the .bat instead of the executable.
	/// </summary>
	public static class SPSLauncherGenerator
	{
		/// <summary>
		/// The extension added to the executable file name to get the launcher file name. Ex. opencode-cli.exe.bat
		/// </summary>
		private const string LauncherExtension = ".bat";

		/// <summary>
		/// The batch variable that contains the folder of the running .bat, with the trailing separator.
		/// </summary>
		private const string BatchFolderVariable = "%~dp0";

		/// <summary>
		/// The batch variable that contains the drive of the running .bat. It replaces the universal drive identifier (#:) of the SPS.
		/// </summary>
		private const string BatchDriveVariable = "%~d0";

		/// <summary>
		/// Checks if the launchers are needed: at least one environment variable operation or a working directory different from the application folder.
		/// </summary>
		/// <param name="scriptResult">The result of the script after install. It can be null.</param>
		public static bool AreLaunchersNeeded(SPSAfterInstallScriptResult scriptResult)
		{
			if (scriptResult == null)
			{
				return false;
			}

			bool hasEnvVarOperations = scriptResult.EnvVarOperations != null && scriptResult.EnvVarOperations.Any(o => o != null && !string.IsNullOrWhiteSpace(o.Name));
			return hasEnvVarOperations || !IsApplicationFolder(scriptResult.WorkingDirectory);
		}

		/// <summary>
		/// Generates a .bat launcher in the root of the destination folder for each executable, when the launchers are needed,
		/// and updates the executable mappings to point to the generated .bat files.
		/// An existing file with the same name is overwritten, so an update refreshes the launchers.
		/// The mappings are not changed when the launchers are not needed.
		/// </summary>
		/// <param name="executables">The executable mappings. The mappings that need a launcher are updated.</param>
		/// <param name="destinationFolder">The destination folder of the installed program.</param>
		/// <param name="scriptResult">The result of the script after install. It can be null.</param>
		/// <returns>The names of the generated .bat files.</returns>
		public static List<string> Generate(List<ExecutableMapping> executables, string destinationFolder, SPSAfterInstallScriptResult scriptResult)
		{
			List<string> generatedFiles = new List<string>();
			if (executables == null || !AreLaunchersNeeded(scriptResult))
			{
				return generatedFiles;
			}

			HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (ExecutableMapping executable in executables)
			{
				string exeRelativePath = GetExeRelativePath(executable);
				if (string.IsNullOrEmpty(exeRelativePath))
				{
					continue;
				}

				string launcherName = GetUniqueLauncherName(GetFileName(exeRelativePath), usedNames);
				string launcherFullPath = Path.Combine(destinationFolder, launcherName);

				File.WriteAllBytes(launcherFullPath, new UTF8Encoding(false).GetBytes(BuildContent(exeRelativePath, executable.ExeParameters, scriptResult)));
				generatedFiles.Add(launcherName);

				// The launcher runs the executable with its parameters, so the agent must not pass them again.
				executable.ExeFullRelativePath = launcherName;
				executable.ExeParameters = null;
				executable.InstalledFullPath = launcherFullPath;
				executable.CommandLine = string.Empty;
			}

			return generatedFiles;
		}

		/// <summary>
		/// Builds the content of the .bat launcher of an executable.
		/// </summary>
		/// <param name="exeRelativePath">The executable path relative to the destination folder.</param>
		/// <param name="exeParameters">The executable parameters. They are placed before the arguments of the caller.</param>
		/// <param name="scriptResult">The result of the script after install.</param>
		/// <returns>The .bat content with the CRLF line endings.</returns>
		public static string BuildContent(string exeRelativePath, string exeParameters, SPSAfterInstallScriptResult scriptResult)
		{
			StringBuilder content = new StringBuilder();
			content.Append("@echo off\r\n");
			content.Append("setlocal\r\n");

			if (scriptResult?.EnvVarOperations != null)
			{
				foreach (SPSEnvVarOperation operation in scriptResult.EnvVarOperations)
				{
					if (operation == null || string.IsNullOrWhiteSpace(operation.Name))
					{
						continue;
					}

					if (operation.IsAdd)
					{
						content.Append($"set \"{operation.Name}={TranslateRelativePaths(operation.Value)}\"\r\n");
					}
					else
					{
						content.Append($"set \"{operation.Name}=\"\r\n");
					}
				}
			}

			if (!IsApplicationFolder(scriptResult?.WorkingDirectory))
			{
				content.Append($"cd /d \"{BatchFolderVariable}{ToWindowsRelativePath(scriptResult.WorkingDirectory)}\"\r\n");
			}

			string relativePath = ToWindowsRelativePath(exeRelativePath);
			bool isBatch = relativePath.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || relativePath.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);

			// A .bat or .cmd target has to be called, otherwise the execution does not come back to this launcher.
			content.Append(isBatch ? "call " : string.Empty);
			content.Append($"\"{BatchFolderVariable}{relativePath}\"");
			if (!string.IsNullOrWhiteSpace(exeParameters))
			{
				content.Append(' ').Append(exeParameters.Trim());
			}

			content.Append(" %*\r\n");
			content.Append("exit /b %ERRORLEVEL%\r\n");

			return content.ToString();
		}

		/// <summary>
		/// Translates the relative paths of an AddVar value to paths relative to the .bat folder.
		/// Each segment of the value separated by ';' that starts with a relative path is translated:
		/// '.\bin' becomes '%~dp0bin', '..\User' becomes '%~dp0..\User', '.' becomes '%~dp0.' and the universal drive '#:\Data' becomes '%~d0\Data'.
		/// The other values, ex. %HOMEPATH%\AppData or D:\Rep, are left unchanged.
		/// </summary>
		/// <param name="value">The AddVar value.</param>
		public static string TranslateRelativePaths(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return string.Empty;
			}

			string[] segments = value.Split(';');
			for (int i = 0; i < segments.Length; i++)
			{
				string segment = segments[i];
				string trimmed = segment.TrimStart();
				string leadingSpaces = segment.Substring(0, segment.Length - trimmed.Length);

				if (trimmed == "." || trimmed == "..")
				{
					segments[i] = leadingSpaces + BatchFolderVariable + trimmed;
				}
				else if (trimmed.StartsWith(".\\", StringComparison.Ordinal) || trimmed.StartsWith("./", StringComparison.Ordinal))
				{
					segments[i] = leadingSpaces + BatchFolderVariable + trimmed.Substring(2);
				}
				else if (trimmed.StartsWith("..\\", StringComparison.Ordinal) || trimmed.StartsWith("../", StringComparison.Ordinal))
				{
					segments[i] = leadingSpaces + BatchFolderVariable + trimmed;
				}
				else if (trimmed.StartsWith("#:", StringComparison.Ordinal))
				{
					segments[i] = leadingSpaces + BatchDriveVariable + trimmed.Substring(2);
				}
			}

			return string.Join(";", segments);
		}

		/// <summary>
		/// Gets the executable path relative to the destination folder: the full relative path or, when it is missing, the executable name.
		/// </summary>
		/// <param name="executable">The executable mapping.</param>
		public static string GetExeRelativePath(ExecutableMapping executable)
		{
			if (executable == null)
			{
				return null;
			}

			return !string.IsNullOrEmpty(executable.ExeFullRelativePath) ? executable.ExeFullRelativePath : executable.ExeName;
		}

		/// <summary>
		/// Converts a path to a relative path with the Windows separator '\' and without the leading '.\'.
		/// The SPS paths are Windows paths, so the conversion does not depend on the operating system that generates the launcher.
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
		private static string GetFileName(string path)
		{
			string windowsPath = ToWindowsRelativePath(path);
			return windowsPath.Substring(windowsPath.LastIndexOf('\\') + 1);
		}

		/// <summary>
		/// Gets a launcher name that is not used yet in the same installation: name.bat, name.(1).bat, name.(2).bat...
		/// The comparison is case insensitive as the Windows file system.
		/// </summary>
		private static string GetUniqueLauncherName(string exeFileName, HashSet<string> usedNames)
		{
			string launcherName = exeFileName + LauncherExtension;
			int index = 1;
			while (!usedNames.Add(launcherName))
			{
				launcherName = $"{exeFileName}.({index}){LauncherExtension}";
				index++;
			}

			return launcherName;
		}

		private static bool IsApplicationFolder(string workingDirectory)
		{
			if (string.IsNullOrWhiteSpace(workingDirectory))
			{
				return true;
			}

			string relativePath = ToWindowsRelativePath(workingDirectory);
			return relativePath.Length == 0 || relativePath == ".";
		}
	}
}
