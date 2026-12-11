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
				CreateFileData createFileData = null;
				bool isInReplaceText = false;
				ReplaceTextData replaceTextData = null;
				string workingDirectory = null;

				string[] lines = script.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
				bool isScriptStopped = false;
				foreach (string rawLine in lines)
				{
					string line = rawLine;

					// Replaces text
					// The empty lines are not excluded before this point because an empty line with ReplaceText can be used as a text to be appended
					if (isInReplaceText)
					{
						isScriptStopped = ReplaceTextAction(replaceTextData, line, errors, ref isInReplaceText);
						if (isScriptStopped)
						{
							break;
						}
						continue;
					}

					// If it's an empty entry it ignores it
					if (string.IsNullOrEmpty(line))
					{
						continue;
					}

					// Checks for comment
					if (line.StartsWith("#", StringComparison.Ordinal))
					{
						continue;
					}

					// If it is in file creation it add the content to the file
					if (isInFileCreation)
					{
						if (line.ToLower() == "createfileend")
						{
							isScriptStopped = CreateFileEnd(createFileData, line, errors);
							isInFileCreation = false;
							if (isScriptStopped)
							{
								break;
							}
							continue;
						}

						string lineContent = line;

						// If the line content to write starts with \#, it de-escapes the #.
						if (lineContent.StartsWith("\\#", StringComparison.Ordinal))
						{
							lineContent = lineContent.Substring(1);
						}

						CreateFileAddText(createFileData, lineContent);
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
						// Creates a new folder
						// Example: MakeDir "Temp Folder"
						case "makedir":
							isScriptStopped = MakeDir(tokens.ToArray(), line, baseFolder, errors);
							break;
						// Delete a folder and all its elements
						// Example: RemoveDir "Temp Folder"
						case "removedir":
							isScriptStopped = RemoveDir(tokens.ToArray(), line, baseFolder, errors);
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
						// Delete a file.
						// Example: DelFile file.ini
						case "delfile":
							isScriptStopped = DelFile(tokens.ToArray(), line, baseFolder, isNewInstall, errors);
							break;
						// Create an empty text file. By default the encoding will be ANSI
						// Example: CreateFile file.ini
						case "createfile":
						// Create a text file with a content. By default the encoding will be ANSI
						// Example: CreateFileStart file.ini
						case "createfilestart":
							isScriptStopped = CreateFileStartCreateFile(tokens.ToArray(), line, baseFolder, errors, ref isInFileCreation, ref createFileData);
							break;
						// Given the low frequency with which it is used, its elimination should be evaluated.
						// Replace a line inside a text file.
						// Example: ReplaceText file.ini
						//   text to replace
						//   new text
						case "replacetext":
							isScriptStopped = ReplaceTextInitialize(tokens.ToArray(), line, baseFolder, errors, ref isInReplaceText, ref replaceTextData);
							break;
						// Defines the working dir
						// Example: WorkingDir ".\"
						case "workingdir":
							isScriptStopped = WorkingDir(tokens.ToArray(), line, baseFolder, errors, ref workingDirectory);
							break;
						// Creates or replaces an environment variable for the program
						// Example: AddVar USERPROFILE=.\USERPROFILE
						case "addvar":
							isScriptStopped = AddVar(tokens.ToArray(), line, errors, envVarOperations);
							break;
						// Removes an environment variable from the program
						// Example: DelVar USERPROFILE
						case "delvar":
							isScriptStopped = DelVar(tokens.ToArray(), line, errors, envVarOperations);
							break;
						default:
							errors.Add($"The script after install command '{command}' is not supported.");
							break;
					}

					if (isScriptStopped)
					{
						// A real error in one of the aligned commands stops the whole script, as in the original engine.
						break;
					}
				}

				return new SPSAfterInstallScriptResult { Errors = errors, EnvVarOperations = envVarOperations, WorkingDirectory = workingDirectory };
			}, cancellationToken);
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
		/// MakeDir - Creates a new folder
		/// 
		/// It follows the MakeDir logic of the original SPS scripting engine (SPSScriptingEngine).
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.
		/// An already existing folder is not an error.</returns>
		private bool MakeDir(string[] tokens, string line, string baseFolder, List<string> errors)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumber(tokens, 2, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string folderPath = NormalizeScriptPathSeparators(tokens[1]);

				// Creates the full path
				string fullFolderName = Path.Combine(baseFolder, folderPath);

				CheckCommandFolderPaths(tokens, baseFolder, fullFolderName, errors);

				// Command
				if (!Directory.Exists(fullFolderName))
				{
					Directory.CreateDirectory(fullFolderName);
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

		/// <summary>
		/// RemoveDir - Delete a folder and all its elements
		/// 
		/// It follows the RemoveDir logic of the original SPS scripting engine (SPSScriptingEngine).
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.
		/// A missing folder is not an error.</returns>
		private bool RemoveDir(string[] tokens, string line, string baseFolder, List<string> errors)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumber(tokens, 2, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string folderPath = NormalizeScriptPathSeparators(tokens[1]);

				// Resolve path according to wildcards
				List<string> pathList = FilesFoldersHelper.ResolveRelativePathWithWilcards(baseFolder, folderPath);

				foreach (string currentPath in pathList)
				{
					// Creates the full path
					string fullFolderName = Path.Combine(baseFolder, currentPath);

					CheckCommandFolderPaths(tokens, baseFolder, fullFolderName, errors);

					if (Directory.Exists(fullFolderName))
					{
						FilesFoldersHelper.SafelyDeleteFolder(new DirectoryInfo(fullFolderName));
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
		/// DelFile - Delete a file. If the optional parameter /onFirstInstall is set, the file will be deleted just during the first install, not during an update.
		/// 
		/// It follows the DelFile logic of the original SPS scripting engine (SPSScriptingEngine).
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="isNewInstall">True if it is a new install, false if it is an update.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.
		/// A missing file is not an error.</returns>
		private bool DelFile(string[] tokens, string line, string baseFolder, bool isNewInstall, List<string> errors)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumberAtLeast(tokens, 2, errors);

				// Checks if the optional parameter /onFirstInstall is set.
				if (tokens.Length > 2)
				{
					// If it is set and it is not a new install it continues to the next command.
					if (tokens[2].ToLower() == "/onfirstinstall" && !isNewInstall)
					{
						return false;
					}
				}

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string filePath = NormalizeScriptPathSeparators(tokens[1]);

				// Resolve path according to wildcards
				List<string> pathList = FilesFoldersHelper.ResolveRelativePathWithWilcards(baseFolder, filePath);

				foreach (string currentPath in pathList)
				{
					// Creates the full file name
					string fullFileName = Path.Combine(baseFolder, currentPath);

					CheckCommandFilePaths(tokens, baseFolder, fullFileName, errors);

					// Command
					if (File.Exists(fullFileName))
					{
						File.Delete(fullFileName);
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

		/// <summary>
		/// CreateFile - Create an empty text file. By default the encoding is ANSI but it can be changed. If the file already exists the creation is ignored.
		/// CreateFileStart - Start the creation of a text file with a content. The file is written when the CreateFileEnd line is found.
		/// 
		/// It follows the CreateFile and CreateFileStart logic of the original SPS scripting engine (SPSScriptingEngine).
		/// As in the original, ANSI is Encoding.ASCII and UTF8 is Encoding.UTF8 (with BOM).
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <param name="isInFileCreation">It is set to true when CreateFileStart succeeds, so the next lines are the file content.</param>
		/// <param name="createFileData">The data of the file to create.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.</returns>
		private bool CreateFileStartCreateFile(string[] tokens, string line, string baseFolder, List<string> errors, ref bool isInFileCreation, ref CreateFileData createFileData)
		{
			bool isError = false;

			try
			{
				string command = tokens[0].ToLower();

				CheckCommandArgumentNumberAtLeast(tokens, 2, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string filePath = NormalizeScriptPathSeparators(tokens[1]);

				// Creates the full file name
				string fullFileName = Path.Combine(baseFolder, filePath);

				CheckCommandFilePaths(tokens, baseFolder, fullFileName, errors);

				var encoding = Encoding.ASCII;

				if (tokens.Length > 2)
				{
					switch (tokens[2].ToLower())
					{
						case "/ansi":
							encoding = Encoding.ASCII;
							break;
						case "/utf8":
							encoding = Encoding.UTF8;
							break;
					}
				}

				createFileData = CreateFileInitialize(fullFileName, encoding);

				// Command
				if (command == "createfile")
				{
					CreateFileFlush(createFileData);
				}

				// Command
				if (command == "createfilestart")
				{
					isInFileCreation = true;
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

		/// <summary>
		/// CreateFileEnd - Ends the creation of the text file started by CreateFileStart and writes it.
		/// </summary>
		/// <param name="createFileData">The data of the file to create.</param>
		/// <param name="line">The script line.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <returns>True if the file writing failed and the script execution must stop; otherwise false.</returns>
		private bool CreateFileEnd(CreateFileData createFileData, string line, List<string> errors)
		{
			bool isError = false;

			try
			{
				CreateFileFlush(createFileData);
			}
			catch (Exception ex)
			{
				isError = true;

				// Not intentional error
				errors.Add($"Script after install : error in '{line}'{Environment.NewLine}Internal error: {ex.Message}");
			}

			return isError;
		}

		/// <summary>
		/// ReplaceText - Replace the first line inside a text file with the second line.
		/// If the first line is empty the second line will be appended to the file.
		/// 
		/// It follows the ReplaceText logic of the original SPS scripting engine (SPSScriptingEngine).
		/// The two lines that follow the command are read by ReplaceTextAction.
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <param name="isInReplaceText">It is set to true when ReplaceText succeeds, so the next lines are the text to replace and the replacing text.</param>
		/// <param name="replaceTextData">The data of the text replacement.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.</returns>
		private bool ReplaceTextInitialize(string[] tokens, string line, string baseFolder, List<string> errors, ref bool isInReplaceText, ref ReplaceTextData replaceTextData)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumberAtLeast(tokens, 2, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string filePath = NormalizeScriptPathSeparators(tokens[1]);

				// Creates the full file name
				string fullFileName = Path.Combine(baseFolder, filePath);

				CheckCommandFilePaths(tokens, baseFolder, fullFileName, errors);

				replaceTextData = new ReplaceTextData { FileName = fullFileName, FirstLine = null };
				isInReplaceText = true;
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

		/// <summary>
		/// Processes one of the two lines that follow the ReplaceText command.
		/// </summary>
		/// <param name="replaceTextData">The data of the text replacement.</param>
		/// <param name="line">The script line.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <param name="isInReplaceText">It is set to false when the text has been replaced.</param>
		/// <returns>True if the text replacement failed and the script execution must stop; otherwise false.</returns>
		private bool ReplaceTextAction(ReplaceTextData replaceTextData, string line, List<string> errors, ref bool isInReplaceText)
		{
			bool isError = false;

			try
			{
				if (replaceTextData.FirstLine == null)
				{
					// It's the first line
					replaceTextData.FirstLine = line;
					return false;
				}

				if (replaceTextData.FirstLine == string.Empty)
				{
					// It's the second line but there is not a first line.
					// The line must be appended to the file
					File.AppendAllText(replaceTextData.FileName, Environment.NewLine + line);

					isInReplaceText = false;
					return false;
				}

				// It's the second line
				// It tries to replace the first line 
				string[] lines = File.ReadAllLines(replaceTextData.FileName);
				StringBuilder targetLines = new StringBuilder(100);

				foreach (var token in lines)
				{
					if (token.StartsWith(replaceTextData.FirstLine, StringComparison.OrdinalIgnoreCase))
					{
						targetLines.AppendLine(line);
					}
					else
					{
						targetLines.AppendLine(token);
					}
				}

				File.WriteAllText(replaceTextData.FileName, targetLines.ToString());

				isInReplaceText = false;
			}
			catch (Exception ex)
			{
				isError = true;

				// Not intentional error
				errors.Add($"Script after install : error in '{line}'{Environment.NewLine}Internal error: {ex.Message}");
			}

			return isError;
		}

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

		#region CreateFile command

		/// <summary>
		/// The data of the file to create with CreateFile or CreateFileStart.
		/// </summary>
		private class CreateFileData
		{
			public string FullFileName { get; set; }
			public Encoding Encoding { get; set; }
			public StringBuilder Body { get; set; }
		}

		private CreateFileData CreateFileInitialize(string fullFileName, Encoding encoding)
		{
			return new CreateFileData { FullFileName = fullFileName, Encoding = encoding, Body = new StringBuilder() };
		}

		private void CreateFileAddText(CreateFileData createFileData, string text)
		{
			createFileData.Body.AppendLine(text);
		}

		private void CreateFileFlush(CreateFileData createFileData)
		{
			// If the file already exists the creation is ignored
			if (!File.Exists(createFileData.FullFileName))
			{
				using (StreamWriter sw = new StreamWriter(createFileData.FullFileName, false, createFileData.Encoding))
				{
					sw.WriteLine(createFileData.Body.ToString());
					sw.Close();
				}
			}
		}

		#endregion

		#region ReplaceText command

		/// <summary>
		/// The data of the text replacement of the ReplaceText command.
		/// </summary>
		private class ReplaceTextData
		{
			public string FileName { get; set; }
			public string FirstLine { get; set; }
		}

		#endregion

		#region Environment commands

		/// <summary>
		/// WorkingDir - Defines the working directory of the program. If it is not set the working directory is the program folder (.\).
		/// 
		/// It follows the WorkingDir logic of the original SPS scripting engine (SPSScriptingEngine).
		/// The program folder itself (.\ or .) is a valid working directory; a folder outside the program folder is an error.
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="baseFolder">The application root folder.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <param name="workingDirectory">The working directory relative to the application root folder with the Windows separator '\'.
		/// It is set to null when the working directory is the application root folder. The last WorkingDir command wins.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.</returns>
		private bool WorkingDir(string[] tokens, string line, string baseFolder, List<string> errors, ref string workingDirectory)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumber(tokens, 2, errors);

				// The SPS scripts use the Windows path separator '\' that is not a separator on Linux and macOS.
				string folderPath = NormalizeScriptPathSeparators(tokens[1]);

				// Creates the full path
				string fullFolderName = Path.Combine(baseFolder, folderPath);

				// The application root folder is always a valid working directory, even when it is written as '.' without the trailing separator.
				string fullPathBaseApp = TrimTrailingSeparators(Path.GetFullPath(baseFolder));
				string fullPathWorkingDir = TrimTrailingSeparators(Path.GetFullPath(fullFolderName));
				bool isRootFolder = string.Equals(fullPathBaseApp, fullPathWorkingDir, StringComparison.OrdinalIgnoreCase);
				if (!isRootFolder)
				{
					CheckCommandFolderPaths(tokens, baseFolder, fullFolderName, errors);
				}

				workingDirectory = isRootFolder ? null : Path.GetRelativePath(fullPathBaseApp, fullPathWorkingDir).Replace('/', '\\');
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

		/// <summary>
		/// AddVar - Creates or replaces an environment variable for the program.
		/// 
		/// It follows the AddVar logic of the original SPS scripting engine (SPSScriptingEngine).
		/// The command only records the operation: the variable is applied by the .bat launchers generated for the program executables.
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <param name="envVarOperations">The environment variable operations recorded so far.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.</returns>
		private bool AddVar(string[] tokens, string line, List<string> errors, List<SPSEnvVarOperation> envVarOperations)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumberAtLeast(tokens, 2, errors);

				// The variable definition is everything after the command, so the value can contain spaces without quotes.
				string setCommandVariable = line.TrimStart().Substring(tokens[0].Length + 1);
				if (!setCommandVariable.Contains("="))
				{
					_IsCheckingInError = true;
					errors.Add($"The command {tokens[0]} expects the environment variable is set with the equal sign");
					throw new Exception();
				}

				// The optional quotes around the whole definition are not part of it: AddVar "MY VAR=my value"
				setCommandVariable = setCommandVariable.Trim();
				if (setCommandVariable.Length >= 2 && setCommandVariable.StartsWith("\"", StringComparison.Ordinal) && setCommandVariable.EndsWith("\"", StringComparison.Ordinal))
				{
					setCommandVariable = setCommandVariable.Substring(1, setCommandVariable.Length - 2);
				}

				// The name ends at the first equal sign; the value can contain other equal signs.
				int equalIndex = setCommandVariable.IndexOf('=');
				string name = setCommandVariable.Substring(0, equalIndex).Trim();
				string value = setCommandVariable.Substring(equalIndex + 1);

				envVarOperations.Add(new SPSEnvVarOperation { Name = name, Value = value, IsAdd = true });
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

		/// <summary>
		/// DelVar - Removes an environment variable from the program. It is useful during an update where a previous environment variable has been set.
		/// 
		/// It follows the DelVar logic of the original SPS scripting engine (SPSScriptingEngine).
		/// The command only records the operation: the variable is removed by the .bat launchers generated for the program executables.
		/// </summary>
		/// <param name="tokens">The tokens of the script line.</param>
		/// <param name="line">The script line.</param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		/// <param name="envVarOperations">The environment variable operations recorded so far.</param>
		/// <returns>True if the command failed with a real error and the script execution must stop; otherwise false.</returns>
		private bool DelVar(string[] tokens, string line, List<string> errors, List<SPSEnvVarOperation> envVarOperations)
		{
			bool isError = false;

			try
			{
				CheckCommandArgumentNumber(tokens, 2, errors);

				envVarOperations.Add(new SPSEnvVarOperation { Name = tokens[1].Trim(), Value = string.Empty, IsAdd = false });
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

		/// <summary>
		/// Removes the trailing directory separators of a full path, keeping the root of the file system ('/' or 'C:\').
		/// </summary>
		/// <param name="fullPath">The full path.</param>
		private static string TrimTrailingSeparators(string fullPath)
		{
			string root = Path.GetPathRoot(fullPath);
			string trimmed = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			return trimmed.Length < root.Length ? root : trimmed;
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
		/// Checks the expected token number and return true if the real number is equal or greater.
		/// </summary>
		/// <param name="tokens"></param>
		/// <param name="expectedTokenNumber"></param>
		/// <param name="errors">The list of the errors occurred during the execution.</param>
		private void CheckCommandArgumentNumberAtLeast(string[] tokens, int expectedTokenNumber, List<string> errors)
		{
			if (tokens.Length < expectedTokenNumber)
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
