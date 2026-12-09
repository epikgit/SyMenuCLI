//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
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
						case "rendir":
							ExecuteFolderCommand(tokens, "RenDir", baseFolder, errors);
							break;
						case "copydir":
							ExecuteFolderCommand(tokens, "CopyDir", baseFolder, errors);
							break;
						case "renfile":
							ExecuteFileCommand(tokens, "RenFile", baseFolder, errors);
							break;
						case "copyfile":
							ExecuteFileCommand(tokens, "CopyFile", baseFolder, errors);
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
			string targetPath = tokens.Count >= 3 ? Path.Combine(baseFolder, tokens[2]) : null;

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

			if (command.Equals("rendir", StringComparison.OrdinalIgnoreCase))
			{
				if (Directory.Exists(sourcePath) && Directory.Exists(targetPath))
				{
					Directory.Move(sourcePath, targetPath);
				}
				return;
			}

			if (command.Equals("copydir", StringComparison.OrdinalIgnoreCase))
			{
				if (Directory.Exists(sourcePath) && Directory.Exists(targetPath))
				{
					CopyFolder(sourcePath, targetPath);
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
			string targetPath = tokens.Count >= 3 ? Path.Combine(baseFolder, tokens[2]) : null;

			if (command.Equals("renfile", StringComparison.OrdinalIgnoreCase))
			{
				if (File.Exists(sourcePath) && File.Exists(targetPath))
				{
					File.Move(sourcePath, targetPath);
				}
				return;
			}

			if (command.Equals("copyfile", StringComparison.OrdinalIgnoreCase))
			{
				if (File.Exists(sourcePath) && File.Exists(targetPath))
				{
					File.Copy(sourcePath, targetPath, true);
				}
				return;
			}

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

		private void CopyFolder(string sourceFolder, string targetFolder)
		{
			if (!Directory.Exists(sourceFolder))
			{
				return;
			}

			Directory.CreateDirectory(targetFolder);
			foreach (string file in Directory.GetFiles(sourceFolder))
			{
				File.Copy(file, Path.Combine(targetFolder, Path.GetFileName(file)), true);
			}

			foreach (string subFolder in Directory.GetDirectories(sourceFolder))
			{
				string subTargetFolder = Path.Combine(targetFolder, Path.GetFileName(subFolder));
				if (!Directory.Exists(subTargetFolder))
				{
					Directory.CreateDirectory(subTargetFolder);
				}
				CopyFolder(subFolder, subTargetFolder);
			}
		}
	}
}
