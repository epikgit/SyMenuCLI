//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using SyMenuCLI.Infrastructure.Helper;
using System.Text;
using System.Text.RegularExpressions;

namespace SyMenuCLI.Infrastructure.Scripting
{
	/// <summary>
	/// The script after install runner. It executes the operations defined by the SPS script after the installation.
	/// </summary>
	public class SPSAfterInstallScriptRunner : ISPSAfterInstallScriptRunner
	{
		public Task<SPSAfterInstallScriptResult> RunAsync(string applicationFolder, string script, bool isNewInstall, CancellationToken cancellationToken)
		{
			return Task.Run(() =>
			{
				List<string> errors = new List<string>();
				List<SPSEnvVarOperation> envVarOperations = new List<SPSEnvVarOperation>();

				if (string.IsNullOrWhiteSpace(script))
				{
					return new SPSAfterInstallScriptResult { Errors = errors, EnvVarOperations = envVarOperations };
				}

				string baseFolder = applicationFolder;
				bool isInFileCreation = false;
				string fileCreationPath = string.Empty;
				string fileCreationEncoding = "ANSI";
				StringBuilder fileCreationBody = new StringBuilder();
				bool isInReplaceText = false;
				string replaceTextPath = string.Empty;

				string[] lines = script.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
				bool isScriptStopped = false;
				foreach (string rawLine in lines)
				{
					string line = rawLine;
					if (string.IsNullOrWhiteSpace(line))
					{
						continue;
					}

					if (isInReplaceText)
					{
						List<string> replaceTokens = Tokenize(line);
						if (replaceTokens.Count >= 2)
						{
							replaceTextPath = Path.Combine(baseFolder, replaceTokens[1]);
						}
						isInReplaceText = false;
						continue;
					}

					if (line.StartsWith("#", StringComparison.Ordinal))
					{
						continue;
					}

					if (isInFileCreation)
					{
						if (line.Trim().Equals("CreateFileEnd", StringComparison.OrdinalIgnoreCase))
						{
							isInFileCreation = false;
							continue;
						}

						string lineContent = line;
						if (lineContent.StartsWith("\\#", StringComparison.Ordinal))
						{
							lineContent = lineContent.Substring(1);
						}

						fileCreationBody.AppendLine(lineContent);
						continue;
					}

					List<string> tokens = Tokenize(line);
					if (tokens.Count == 0)
					{
						continue;
					}

					string command = tokens[0].Trim().ToLower();
					switch (command)
					{
						case "makedir":
							ExecuteFolderCommand(tokens, "MakeDir", baseFolder, errors);
							break;
						case "removedir":
							ExecuteFolderCommand(tokens, "RemoveDir", baseFolder, errors);
							break;
						// Rename a folder or move it or both
						// Example: RenDir Folder FolderRenamed
						case "rendir":
						// Copy an entire dir. Overwrite mode.
						// Example: CopyDir SourceDir TargetDir
						case "copydir":
							isScriptStopped = RenDirCopyDir(tokens.ToArray(), line, baseFolder, errors);
							break;
						// Rename a file or move it or both. Overwrite mode.
						// Example: RenFile File FileRenamed
						case "renfile":
						// Copy a file. Overwrite mode.
						// Example: CopyFile SourceFile TargetFile
						case "copyfile":
							isScriptStopped = RenFileCopyFile(tokens.ToArray(), line, baseFolder, errors);
							break;
						case "delfile":
							ExecuteFileCommand(tokens, "DelFile", baseFolder, errors);
							break;
						case "createfile":
						case "createfilestart":
							ExecuteCreateFileCommand(tokens, ref isInFileCreation, ref fileCreationPath, ref fileCreationBody, ref fileCreationEncoding, errors, command);
							break;
						case "replacetext":
							ExecuteReplaceTextCommand(tokens, ref isInReplaceText, ref replaceTextPath, errors);
							break;
						case "addvar":
							AddEnvVarOperation(tokens, envVarOperations, true);
							break;
						case "delvar":
							AddEnvVarOperation(tokens, envVarOperations, false);
							break;
						case "workingdir":
							AddEnvVarOperation(tokens, envVarOperations, false);
							break;
						default:
							errors.Add($"The script after install command '{command}' is not supported.");
							break;
					}

					if (isScriptStopped)
					{
						// A real RenFile, CopyFile, RenDir or CopyDir error stops the whole script, as in the original engine.
						break;
					}
				}

				return new SPSAfterInstallScriptResult { Errors = errors, EnvVarOperations = envVarOperations };
			}, cancellationToken);
		}

		private void ExecuteFolderCommand(List<string> tokens, string command, string baseFolder, List<string> errors)
		{
			if (tokens.Count < 2)
			{
				errors.Add($"The script after install command '{command}' expects at least one argument.");
				return;
			}

			string sourcePath = Path.Combine(baseFolder, tokens[1]);

			if (command.Equals("makedir", StringComparison.OrdinalIgnoreCase))
			{
				if (!Directory.Exists(sourcePath))
				{
					Directory.CreateDirectory(sourcePath);
				}
				return;
			}

			if (command.Equals("removedir", StringComparison.OrdinalIgnoreCase))
			{
				if (Directory.Exists(sourcePath))
				{
					Directory.Delete(sourcePath, true);
				}
				return;
			}

			errors.Add($"The script after install command '{command}' is not supported.");
		}

		private void ExecuteFileCommand(List<string> tokens, string command, string baseFolder, List<string> errors)
		{
			if (tokens.Count < 2)
			{
				errors.Add($"The script after install command '{command}' expects at least one argument.");
				return;
			}

			string sourcePath = Path.Combine(baseFolder, tokens[1]);

			if (command.Equals("delfile", StringComparison.OrdinalIgnoreCase))
			{
				if (File.Exists(sourcePath))
				{
					File.Delete(sourcePath);
				}
				return;
			}

			errors.Add($"The script after install command '{command}' is not supported.");
		}

		private void ExecuteCreateFileCommand(List<string> tokens, ref bool isInFileCreation, ref string fileCreationPath, ref StringBuilder fileCreationBody, ref string fileCreationEncoding, List<string> errors, string command)
		{
			if (tokens.Count < 2)
			{
				errors.Add("The script after install create file commands expect at least one argument.");
				return;
			}

			string fullPath = Path.Combine(string.Empty, tokens[1]);
			fileCreationPath = fullPath;

			if (tokens.Count >= 3 && tokens[2].Equals("/utf8", StringComparison.OrdinalIgnoreCase))
			{
				fileCreationEncoding = "UTF8";
			}
			else
			{
				fileCreationEncoding = "ANSI";
			}

			if (!isInFileCreation)
			{
				isInFileCreation = true;
				fileCreationBody = new StringBuilder();
				if (command.Equals("createfilestart", StringComparison.OrdinalIgnoreCase))
				{
					isInFileCreation = true;
				}
				else
				{
					File.WriteAllText(fullPath, string.Empty, fileCreationEncoding.Equals("UTF8", StringComparison.OrdinalIgnoreCase) ? System.Text.Encoding.UTF8 : System.Text.Encoding.ASCII);
					isInFileCreation = false;
				}
			}
		}

		private void ExecuteReplaceTextCommand(List<string> tokens, ref bool isInReplaceText, ref string replaceTextPath, List<string> errors)
		{
			if (tokens.Count < 2)
			{
				errors.Add("The script after install replace text command expects at least one argument.");
				return;
			}

			replaceTextPath = Path.Combine(string.Empty, tokens[1]);
			isInReplaceText = true;

			string[] fileLines = File.ReadAllLines(replaceTextPath);
			string secondLine = tokens.Count >= 3 ? tokens[2] : string.Empty;

			if (secondLine == string.Empty)
			{
				isInReplaceText = false;
				return;
			}

			string firstLine = tokens.Count >= 3 ? tokens[2] : string.Empty;
			if (tokens.Count < 3)
			{
				isInReplaceText = false;
				return;
			}

			StringBuilder targetLines = new StringBuilder();
			foreach (string currentLine in fileLines)
			{
				if (currentLine.StartsWith(firstLine, StringComparison.OrdinalIgnoreCase))
				{
					targetLines.AppendLine(secondLine);
				}
				else
				{
					targetLines.AppendLine(currentLine);
				}
			}

			File.WriteAllText(replaceTextPath, targetLines.ToString());
			isInReplaceText = false;
		}

		private void AddEnvVarOperation(List<string> tokens, List<SPSEnvVarOperation> envVarOperations, bool isAdd)
		{
			string envVarValue = tokens.Count >= 2 ? tokens[1] : string.Empty;
			string name = envVarValue.Split('=').First();
			string value = envVarValue.Contains("=") ? envVarValue.Split('=').Skip(1).First() : string.Empty;

			SPSEnvVarOperation operation = new SPSEnvVarOperation { Name = name, Value = value, IsAdd = isAdd };
			envVarOperations.Add(operation);
		}

		private List<string> Tokenize(string line)
		{
			return Regex.Matches(line, @"""([^""]*)""|\S+")
				.Cast<Match>()
				.Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[0].Value)
				.ToList();
		}

		#region Folder commands

		/// <summary>
		/// RenDir - Rename a folder or move it or both
		/// CopyDir - Copy an entire dir. Overwrite mode.
		/// 
		/// It follows the RenDir and CopyDir logic of the original SPS scripting engine (SPSScriptingEngine).
		/// As in the original, the target folder is deleted with SafelyDeleteFolder when both the target and the source folder exist,
		/// because Directory.Move has no overload with overwrite.
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.
		/// A missing source folder is not an error.</returns>
		private bool RenDirCopyDir(string[] tokens, string line, string baseFolder, List<string> errors)
		{
			bool isError = false;

			try
			{
				string command = tokens[0].ToLower();

				CheckCommandArgumentNumber(tokens, 3, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string sourcePath = NormalizeScriptPathSeparators(tokens[1]);
				string targetPath = NormalizeScriptPathSeparators(tokens[2]);

				// Creates the full folder name
				string fullFolderName1 = Path.Combine(baseFolder, sourcePath);
				string fullFolderName2 = Path.Combine(baseFolder, targetPath);

				CheckCommandFolderPaths(tokens, baseFolder, fullFolderName1, errors);
				CheckCommandFolderPaths(tokens, baseFolder, fullFolderName2, errors);

				// Delete the target dir if it already exists (overwrite mode)
				if (Directory.Exists(fullFolderName2) && Directory.Exists(fullFolderName1))
				{
					FilesFoldersHelper.SafelyDeleteFolder(new DirectoryInfo(fullFolderName2));
				}

				// Command
				if (command == "rendir" && Directory.Exists(fullFolderName1))
				{
					Directory.Move(fullFolderName1, fullFolderName2);
				}

				// Command
				if (command == "copydir" && Directory.Exists(fullFolderName1))
				{
					FilesFoldersHelper.CopyFilesAndSubFromFolderToFolder(new DirectoryInfo(fullFolderName1), new DirectoryInfo(fullFolderName2));
				}
			}
			catch (Exception ex)
			{
				isError = true;

				if (_IsCheckingInError)
				{
					// Intentional error
					errors.Add($"Script after install : error in '{line}'");
				}
				else
				{
					// Not intentional error
					errors.Add($"Script after install : error in '{line}'{Environment.NewLine}Internal error: {ex.Message}");
				}
			}
			finally
			{
				_IsCheckingInError = false;
			}

			return isError;
		}

		#endregion

		#region File commands

		/// <summary>
		/// RenFile - Rename a file or move it or both. Overwrite mode.
		/// CopyFile - Copy a file. Overwrite mode.
		/// 
		/// It follows the RenFile and CopyFile logic of the original SPS scripting engine (SPSScriptingEngine).
		/// Unlike the original, the target file is overwritten with the File.Move or File.Copy overload with overwrite
		/// instead of deleting it before the move or the copy.
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.
		/// A missing source file is not an error.</returns>
		private bool RenFileCopyFile(string[] tokens, string line, string baseFolder, List<string> errors)
		{
			bool isError = false;

			try
			{
				string command = tokens[0].ToLower();

				CheckCommandArgumentNumber(tokens, 3, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string sourcePath = NormalizeScriptPathSeparators(tokens[1]);
				string targetPath = NormalizeScriptPathSeparators(tokens[2]);

				// Resolve path according to wildcards
				List<string> pathList = FilesFoldersHelper.ResolveRelativePathWithWilcards(baseFolder, sourcePath);

				foreach (string currentPath in pathList)
				{
					// Creates the full file name
					string fullFileName1 = Path.Combine(baseFolder, currentPath);
					string fullFileName2 = Path.Combine(baseFolder, targetPath); // Still can contain the wildcards

					fullFileName2 = FilesFoldersHelper.ResolveTargetFileNameWithWildcards(fullFileName1, fullFileName2);

					CheckCommandFilePaths(tokens, baseFolder, fullFileName1, errors);
					CheckCommandFilePaths(tokens, baseFolder, fullFileName2, errors);

					// Command
					if (command == "renfile" && File.Exists(fullFileName1))
					{
						// Overwrite mode.
						// The original engine deletes the target file before the move if it already exists.
						File.Move(fullFileName1, fullFileName2, true);
					}

					// Command
					if (command == "copyfile" && File.Exists(fullFileName1))
					{
						// Overwrite mode.
						// The original engine deletes the target file before the copy if it already exists.
						File.Copy(fullFileName1, fullFileName2, true);
					}
				}
			}
			catch (Exception ex)
			{
				isError = true;

				if (_IsCheckingInError)
				{
					// Intentional error
					errors.Add($"Script after install : error in '{line}'");
				}
				else
				{
					// Not intentional error
					errors.Add($"Script after install : error in '{line}'{Environment.NewLine}Internal error: {ex.Message}");
				}
			}
			finally
			{
				_IsCheckingInError = false;
			}

			return isError;
		}

		#endregion

		#region Cross platform path adaptation

		/// <summary>
		/// Normalizes the path separators used by the SPS scripts.
		/// The SPS scripts use the Windows separator '\' that is not a separator on Linux and macOS.
		/// On Windows the path is left unchanged.
		/// </summary>
		/// <param name="scriptPath">The path written in the script.</param>
		private static string NormalizeScriptPathSeparators(string scriptPath)
		{
			if (string.IsNullOrEmpty(scriptPath) || OperatingSystem.IsWindows())
			{
				return scriptPath;
			}

			return scriptPath.Replace('\\', Path.DirectorySeparatorChar);
		}

		#endregion

		#region Partial Checks

		private bool _IsCheckingInError { get; set; }

		/// <summary>
		/// Checks the expected token number including the command.
		/// </summary>
		/// <param name="tokens"></param>
		/// <param name="expectedTokenNumber"></param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		private void CheckCommandArgumentNumber(string[] tokens, int expectedTokenNumber, List<string> errors)
		{
			if (tokens.Length != expectedTokenNumber)
			{
				_IsCheckingInError = true;
				// The ending for the wordk argument/arguments
				string stringEnding = expectedTokenNumber == 2 ? string.Empty : "s";
				errors.Add($"The command {tokens[0]} expects {expectedTokenNumber - 1} argument{stringEnding} instead it received '{string.Join(" ", tokens)}'");
				throw new Exception();
			}
		}

		/// <summary>
		/// Checks if the scripting folder is inside the app root folder.
		/// </summary>
		/// <param name="tokens"></param>
		/// <param name="fullPathBaseApp"></param>
		/// <param name="fullPathScriptFolder"></param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		private void CheckCommandFolderPaths(string[] tokens, string fullPathBaseApp, string fullPathScriptFolder, List<string> errors)
		{
			// Checks if the folder is not outside the program root
			// The trailing separator avoids that a sibling folder with the same prefix (for example App2 next to App) is considered inside the root.
			string fullPathBaseAppWithSeparator = Path.GetFullPath(fullPathBaseApp);
			if (!fullPathBaseAppWithSeparator.EndsWith(Path.DirectorySeparatorChar))
			{
				fullPathBaseAppWithSeparator += Path.DirectorySeparatorChar;
			}

			if (!Path.GetFullPath(fullPathScriptFolder).StartsWith(fullPathBaseAppWithSeparator, StringComparison.OrdinalIgnoreCase))
			{
				_IsCheckingInError = true;
				errors.Add($"The folder to script '{fullPathScriptFolder}' can't be outside the application root folder {fullPathBaseApp}. ('{string.Join(" ", tokens)}')");
				throw new Exception();
			}
		}

		/// <summary>
		/// Checks if the scripting file is inside the app root folder.
		/// </summary>
		/// <param name="tokens"></param>
		/// <param name="fullPathBaseApp"></param>
		/// <param name="fullPathScriptFile"></param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		private void CheckCommandFilePaths(string[] tokens, string fullPathBaseApp, string fullPathScriptFile, List<string> errors)
		{
			// Checks if the folder is not outside the program root
			// The trailing separator avoids that a sibling folder with the same prefix (for example App2 next to App) is considered inside the root.
			string fullPathBaseAppWithSeparator = Path.GetFullPath(fullPathBaseApp);
			if (!fullPathBaseAppWithSeparator.EndsWith(Path.DirectorySeparatorChar))
			{
				fullPathBaseAppWithSeparator += Path.DirectorySeparatorChar;
			}

			if (!Path.GetFullPath(fullPathScriptFile).StartsWith(fullPathBaseAppWithSeparator, StringComparison.OrdinalIgnoreCase))
			{
				_IsCheckingInError = true;
				errors.Add($"The file to script '{fullPathScriptFile}' can't be outside the application root folder {fullPathBaseApp}. ('{string.Join(" ", tokens)}')");
				throw new Exception();
			}
		}

		#endregion
	}
}
