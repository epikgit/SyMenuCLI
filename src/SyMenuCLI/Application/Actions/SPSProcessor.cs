//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SyMenuCLI.Application.Actions
{
	/// <summary>
	/// The use case that installs or uninstalls a single SPS program.
	/// </summary>
	public class SPSProcessor
	{
		private readonly ISPSSource _spsSource;
		private readonly IFeedbackService _feedback;
		private readonly ISPSPackageDownloader _downloader;
		private readonly ISPSPackageUnpacker _unpacker;
		private readonly ISPSAfterInstallScriptRunner _scriptRunner;

		public SPSProcessor(ISPSSource spsSource, IFeedbackService feedback, ISPSPackageDownloader downloader, ISPSPackageUnpacker unpacker, ISPSAfterInstallScriptRunner scriptRunner)
		{
			_spsSource = spsSource;
			_feedback = feedback;
			_downloader = downloader;
			_unpacker = unpacker;
			_scriptRunner = scriptRunner;
		}

		/// <summary>
		/// Executes the installation/uninstall of the requested SPS. The requested action decides which execution flow has to be run.
		/// </summary>
		/// <param name="request">The installation request.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>The installation result.</returns>
		public async Task<SPSInstallResult> ProcessAsync(SPSInstallRequest request, CancellationToken cancellationToken)
		{
			SPSInstallResult result = new SPSInstallResult
			{
				Status = "failed",
				Action = request.Action.ToString(),
				DestinationFolder = request.DestinationFolder,
				Executables = new List<ExecutableMapping>(),
				Errors = new List<string>()
			};

			try
			{
				// The uninstall action works only on the destination folder and does not need an SPS definition.
				if (request.Action != SPSInstallAction.Uninstall && string.IsNullOrWhiteSpace(request.SPSId) && string.IsNullOrWhiteSpace(request.SourcePackagePath))
				{
					throw new InvalidOperationException("The SPS source has not been defined.");
				}

				// The requested action decides which execution flow has to be run.
				switch (request.Action)
				{
					// The update action reuses the install flow because it installs over an already installed program.
					case SPSInstallAction.Install:
					case SPSInstallAction.Update:
						return await ExecuteInstall(request, cancellationToken);

					case SPSInstallAction.Uninstall:
						return await ExecuteUninstall(request, cancellationToken);

					default:
						throw new NotSupportedException($"The action '{request.Action}' is not supported.");
				}
			}
			catch (Exception ex)
			{
				result.Status = "failed";
				result.Errors.Add(ex.Message);
				return result;
			}
		}

		/// <summary>
		/// The use case that installs a single SPS program.
		/// </summary>
		private async Task<SPSInstallResult> ExecuteInstall(SPSInstallRequest request, CancellationToken cancellationToken)
		{
			SPSInstallResult result = new SPSInstallResult
			{
				Status = "failed",
				Action = SPSInstallAction.Install.ToString(),
				DestinationFolder = request.DestinationFolder,
				Executables = new List<ExecutableMapping>(),
				Errors = new List<string>()
			};

			List<SPSInstallStep> steps = new List<SPSInstallStep>
			{
				new SPSInstallStep { Name = "download", Status = SPSInstallStepStatus.Skipped, Message = "Pending." },
				new SPSInstallStep { Name = "scriptBeforeInstall", Status = SPSInstallStepStatus.Skipped, Message = "Pending." },
				new SPSInstallStep { Name = "unpack", Status = SPSInstallStepStatus.Skipped, Message = "Pending." },
				new SPSInstallStep { Name = "install", Status = SPSInstallStepStatus.Skipped, Message = "Pending." },
				new SPSInstallStep { Name = "scriptAfterInstall", Status = SPSInstallStepStatus.Skipped, Message = "Pending." }
			};

			try
			{
				// Step 1: load the SPS definition.
				_feedback.ReportStep("loadSPS", SPSInstallStepStatus.Running, "Loading the SPS definition.");
				SPSSchema sps = await _spsSource.GetAsync(request.SPSId, cancellationToken);
				_feedback.ReportStep("loadSPS", SPSInstallStepStatus.Success, $"SPS loaded: {sps.ProgramName} version {sps.Version}.");

				// Step 2: resolve the package.
				string packagePath = request.SourcePackagePath;
				SPSPackageInfo packageInfo = null;
				if (string.IsNullOrWhiteSpace(packagePath))
				{
					steps[0].Status = SPSInstallStepStatus.Running;
					_feedback.ReportStep("download", SPSInstallStepStatus.Running, $"Downloading the package for '{sps.ProgramName}' version '{sps.Version}' from '{sps.DownloadUrl}'.");

					long lastReportedBytes = 0;
					packageInfo = await _downloader.DownloadAsync(sps.DownloadUrl, cancellationToken, (downloaded, total) =>
					{
						// Reports the progress only once per MB to avoid too frequent console writes.
						if (downloaded - lastReportedBytes < 1024 * 1024 && downloaded < (total > 0 ? total : long.MaxValue))
						{
							return;
						}

						lastReportedBytes = downloaded;
						double percent = total > 0 ? (100.0 * downloaded / total) : 0;
						_feedback.WriteProgress($"Downloading: {percent:0.00}% ({downloaded}/{total} bytes)");
					});
					packagePath = packageInfo.FullPath;
					steps[0].Status = SPSInstallStepStatus.Success;
					steps[0].Message = "Package downloaded.";
					result.Package = packageInfo;
					_feedback.ReportStep("download", SPSInstallStepStatus.Success, "Package downloaded.");
				}
				else
				{
					steps[0].Status = SPSInstallStepStatus.Skipped;
					steps[0].Message = "Not required because a local package has been supplied.";
				}

				result.Stealth = sps.Stealth;
				result.Dependency = sps.Dependency;
				result.SPSPublisher = sps.SPSPublisherName;
				result.SPSLicense = sps.SPSLicense;
				result.SPSProgramReport = sps.SPSProgramReport;
				result.Note = sps.Note;
				result.VirusTotalPermalink = sps.VirusTotalResult?.Permalink;
				result.VirusTotalDetectionRatio = sps.VirusTotalResult?.DetectionRatio;

				if (packageInfo == null && !string.IsNullOrWhiteSpace(packagePath))
				{
					packageInfo = new SPSPackageInfo
					{
						FullPath = packagePath,
						IsRemote = false
					};
				}

				// The package source fields are exclusive: the SourceUrl is set for remote packages, the FullPath for local ones.
				if (packageInfo != null && packageInfo.IsRemote)
				{
					packageInfo.FullPath = null;
				}

				// Step 2.1: verify the package hash when the SPS definition specifies one.
				if (!string.IsNullOrWhiteSpace(sps.PackageHash))
				{
					string computedPackageHash = ComputePackageHash(packagePath);
					bool hashMatches = string.Equals(computedPackageHash, sps.PackageHash?.Trim(), StringComparison.OrdinalIgnoreCase);
					if (!hashMatches)
					{
						string hashError = $"The package hash '{sps.PackageHash}' does not match the package hash '{computedPackageHash}'.";
						steps[0].Status = SPSInstallStepStatus.Failed;
						steps[0].Message = hashError;
						_feedback.ReportStep("download", SPSInstallStepStatus.Failed, hashError);
						result.Status = "failed";
						result.Errors.Add(hashError);
						return result;
					}
				}

				// Step 2.2: process the script before install when the SPS defines one.
				string stagingFolder = Path.Combine(Path.GetTempPath(), "SyMenuCLI_" + Guid.NewGuid().ToString("N"));
				Directory.CreateDirectory(stagingFolder);

				if (!string.IsNullOrWhiteSpace(sps.ScriptBeforeInstall))
				{
					steps[1].Status = SPSInstallStepStatus.Running;
					_feedback.ReportStep("scriptBeforeInstall", SPSInstallStepStatus.Running, $"Running the script before install for '{sps.ProgramName}' version '{sps.Version}'.");

					string newPackageFullPath = await ProcessScriptBeforeInstall(packagePath, stagingFolder, sps.ScriptBeforeInstall, cancellationToken);
					if (!string.IsNullOrWhiteSpace(newPackageFullPath) && File.Exists(newPackageFullPath))
					{
						packagePath = newPackageFullPath;
					}

					steps[1].Status = SPSInstallStepStatus.Success;
					steps[1].Message = "Script before install executed.";
					_feedback.ReportStep("scriptBeforeInstall", SPSInstallStepStatus.Success, "Script before install executed.");
				}

				// Step 3: unpack the package according to the PackerFormat.
				string packerFormat = (sps.PackerFormat ?? string.Empty).Trim().ToLower();
				bool unpackOk = false;
				switch (packerFormat)
				{
					case "innosetup":
					case "inno setup":
					case "innounp":
					case "innoextract":
						unpackOk = await _unpacker.UnpackAsync(packagePath, stagingFolder, "innounp", cancellationToken);
						if (unpackOk)
						{
							ProcessInnoContent(stagingFolder);
						}
						break;
					case "exe":
					{
						string exeCommandlineParameters = sps.InstallationArguments;
						if (string.IsNullOrWhiteSpace(exeCommandlineParameters) || exeCommandlineParameters.IndexOf("{0}") == -1)
						{
							result.Status = "failed";
							result.Errors.Add("The file is classified as an installer (exe) but the SPS doesn't supply the arguments to customize the installation and/or it lacks the placeholder {0} where SyMenu supplies the full installation path.");
							return result;
						}

						unpackOk = UnpackWithExe(packagePath, stagingFolder, exeCommandlineParameters);
						break;
					}
					case "msi":
						unpackOk = await _unpacker.UnpackAsync(packagePath, stagingFolder, "msi", cancellationToken);
						if (unpackOk)
						{
							ProcessOneRootFolder(stagingFolder);
						}
						break;
					case "none":
						unpackOk = !string.IsNullOrWhiteSpace(packagePath) && File.Exists(packagePath);
						if (unpackOk)
						{
							string packageFileName = Path.GetFileName(packagePath);
							string packageFileDestination = Path.Combine(stagingFolder, packageFileName);
							if (!File.Exists(packageFileDestination))
							{
								File.Copy(packagePath, packageFileDestination, true);
							}
						}
						break;
					default:
						unpackOk = await _unpacker.UnpackAsync(packagePath, stagingFolder, "7z", cancellationToken);
						if (unpackOk && packagePath != null && packagePath.EndsWith(".paf.exe", StringComparison.OrdinalIgnoreCase))
						{
							ProcessPAFContent(packagePath, stagingFolder);
						}
						if (unpackOk)
						{
							ProcessOneRootFolder(stagingFolder);
						}
						break;
				}

				steps[2].Status = unpackOk ? SPSInstallStepStatus.Success : SPSInstallStepStatus.Failed;
				steps[2].Message = unpackOk ? "Package unpacked." : "Package unpacking failed.";
				_feedback.ReportStep("unpack", unpackOk ? SPSInstallStepStatus.Success : SPSInstallStepStatus.Failed, unpackOk ? "Package unpacked." : "Package unpacking failed.");
				if (!unpackOk)
				{
					result.Status = "failed";
					return result;
				}

				// Step 4: install the unpacked content in the destination folder.
				steps[3].Status = SPSInstallStepStatus.Running;
				_feedback.ReportStep("install", SPSInstallStepStatus.Running, "Installing the package.");
				string destinationFolder = request.DestinationFolder;
				if (Directory.Exists(destinationFolder))
				{
					string backupFolder = destinationFolder + "_old_" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
					Directory.Move(destinationFolder, backupFolder);
				}

				CopyDirectory(stagingFolder, destinationFolder);
				Directory.Delete(stagingFolder, true);

				// Mark the installed program with the spy file (empty for now).
				File.WriteAllBytes(Path.Combine(destinationFolder, SPSSpyFile.FileName), Array.Empty<byte>());
				steps[3].Status = SPSInstallStepStatus.Success;
				steps[3].Message = "Package installed.";
				_feedback.ReportStep("install", SPSInstallStepStatus.Success, "Package installed.");
				result.DestinationFolder = destinationFolder;

				// Step 5: map the executables before the script after install because the batch files can be created for them.
				result.Executables = MapExecutables(sps, destinationFolder);

				// Step 6: run the script after install.
				if (!string.IsNullOrWhiteSpace(sps.ScriptAfterInstall))
				{
					steps[4].Status = SPSInstallStepStatus.Running;
					_feedback.ReportStep("scriptAfterInstall", SPSInstallStepStatus.Running, "Running the script after install.");

					SPSAfterInstallScriptResult scriptResult = await _scriptRunner.RunAsync(destinationFolder, sps.ScriptAfterInstall, true, cancellationToken);
					if (scriptResult?.Errors != null && scriptResult.Errors.Count > 0)
					{
						steps[3].Status = SPSInstallStepStatus.Failed;
						steps[3].Message = string.Join(" | ", scriptResult.Errors.ToArray());
						result.Errors.AddRange(scriptResult.Errors.ToArray());
						result.Status = "failed";
						return result;
					}

					steps[3].Status = SPSInstallStepStatus.Success;
					steps[3].Message = "Script after install executed without errors.";
					_feedback.ReportStep("scriptAfterInstall", SPSInstallStepStatus.Success, "Script after install executed without errors.");

					if (scriptResult?.EnvVarOperations != null && scriptResult.EnvVarOperations.Count > 0)
					{
						await ExecuteWithEnvVarOperationsAsync(result.Executables, scriptResult.EnvVarOperations, destinationFolder);
					}
				}

				result.Status = "success";
				result.ProgramName = sps.ProgramName;
				result.Version = sps.Version;
				result.Package = packageInfo;

				if (result.Package != null && result.Package.IsRemote && !string.IsNullOrEmpty(packagePath))
				{
					try
					{
						if (File.Exists(packagePath))
						{
							File.Delete(packagePath);
						}
					}
					catch { }
				}

				return result;
			}
			catch (Exception ex)
			{
				result.Status = "failed";
				result.Errors.Add(ex.Message);
				return result;
			}
		}

		/// <summary>
		/// The use case that removes an already installed single SPS program from its destination folder.
		/// The uninstall does not use the SPS definition: it works only on the destination folder and deletes it only
		/// when the folder contains the spy file written by the install.
		/// </summary>
		private Task<SPSInstallResult> ExecuteUninstall(SPSInstallRequest request, CancellationToken cancellationToken)
		{
			SPSInstallResult result = new SPSInstallResult
			{
				Status = "failed",
				Action = SPSInstallAction.Uninstall.ToString(),
				DestinationFolder = request.DestinationFolder,
				Executables = new List<ExecutableMapping>(),
				Errors = new List<string>()
			};

			List<SPSInstallStep> steps = new List<SPSInstallStep>
			{
				new SPSInstallStep { Name = "uninstall", Status = SPSInstallStepStatus.Skipped, Message = "Pending." }
			};

			try
			{
				if (string.IsNullOrWhiteSpace(request.DestinationFolder))
				{
					throw new InvalidOperationException("The destination folder has not been defined.");
				}

				steps[0].Status = SPSInstallStepStatus.Running;
				_feedback.ReportStep("uninstall", SPSInstallStepStatus.Running, $"Uninstalling the package from '{request.DestinationFolder}'.");

				if (Directory.Exists(request.DestinationFolder))
				{
					// Safe mode: only a folder installed by SyMenuCLI, recognized by its spy file, can be deleted.
					string spyFilePath = Path.Combine(request.DestinationFolder, SPSSpyFile.FileName);
					if (!File.Exists(spyFilePath))
					{
						string spyFileError = $"The folder '{request.DestinationFolder}' does not contain the SyMenuCLI spy file '{SPSSpyFile.FileName}'; it has not been installed by SyMenuCLI and will not be deleted.";
						steps[0].Status = SPSInstallStepStatus.Failed;
						steps[0].Message = spyFileError;
						_feedback.ReportStep("uninstall", SPSInstallStepStatus.Failed, spyFileError);
						result.Status = "failed";
						result.Errors.Add(spyFileError);
						return Task.FromResult(result);
					}

					bool deleted = DeleteFolder(request.DestinationFolder);
					steps[0].Status = deleted ? SPSInstallStepStatus.Success : SPSInstallStepStatus.Failed;
					steps[0].Message = deleted ? "Package uninstalled." : "Package uninstall failed.";
					_feedback.ReportStep("uninstall", steps[0].Status, steps[0].Message);

					if (!deleted)
					{
						result.Status = "failed";
						result.Errors.Add("The package folder has not been deleted.");
						return Task.FromResult(result);
					}
				}
				else
				{
					steps[0].Status = SPSInstallStepStatus.Skipped;
					steps[0].Message = "Not required because the destination folder does not exist.";
					_feedback.ReportStep("uninstall", SPSInstallStepStatus.Skipped, steps[0].Message);
				}

				result.Status = "success";
				result.DestinationFolder = request.DestinationFolder;
				return Task.FromResult(result);
			}
			catch (Exception ex)
			{
				result.Status = "failed";
				result.Errors.Add(ex.Message);
				return Task.FromResult(result);
			}
		}

		/// <summary>
		/// Processes the script before install string.
		/// It occurs just after the package downloading.
		/// Every action occurred starting from the app root folder so every path is a relative one.
		/// Syntax: 7z | rar | zip | innounp | innoextract | msi<relativePathToTarget>
		/// </summary>
		/// <param name="filePackageFullPath">The full path for the file to be unpacked.</param>
		/// <param name="folderToUnpack">The destination folder for the processed package.</param>
		/// <param name="scriptToProcess">The script to process.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>The full path for the new file that needs to be processed by the normal procedure.</returns>
		private async Task<string> ProcessScriptBeforeInstall(string filePackageFullPath, string folderToUnpack, string scriptToProcess, CancellationToken cancellationToken)
		{
			string errorMessage = string.Empty;

			if (string.IsNullOrEmpty(scriptToProcess))
			{
				return null;
			}

			while (Directory.Exists(folderToUnpack))
			{
				folderToUnpack += "_";
			}

			try
			{
				scriptToProcess = scriptToProcess.ToLower().Trim();

				errorMessage = "The 'Script before install' option misses the extracted file reference";

				var splitted = scriptToProcess.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

				switch (splitted[0])
				{
					case "innosetup":
					case "inno setup":
					case "innounp":
					case "innoextract":
						scriptToProcess = scriptToProcess.Substring(10).Trim();
						errorMessage = $"Error in unpacking the {splitted[0]} package";
						if (!await _unpacker.UnpackAsync(filePackageFullPath, folderToUnpack, "innounp", cancellationToken))
						{
							throw new Exception(errorMessage);
						}
						break;
					case "msi":
						scriptToProcess = scriptToProcess.Substring(4).Trim();
						errorMessage = $"Error in unpacking the {splitted[0]} package";
						if (!await _unpacker.UnpackAsync(filePackageFullPath, folderToUnpack, "msi", cancellationToken))
						{
							throw new Exception(errorMessage);
						}
						break;
					case "7z":
					case "rar":
					case "zip":
					default:
						scriptToProcess = scriptToProcess.Substring(3).Trim();
						errorMessage = $"Error in unpacking the {splitted[0]} package";
						if (!await _unpacker.UnpackAsync(filePackageFullPath, folderToUnpack, "7z", cancellationToken))
						{
							throw new Exception(errorMessage);
						}
						break;
				}

				errorMessage = $"The reference to the extracted file is not correct";

				// Removes eventual THEN syntax.
				if (scriptToProcess.StartsWith("then ", StringComparison.OrdinalIgnoreCase))
				{
					scriptToProcess = scriptToProcess.Substring(5).Trim();
				}

				// Removes eventual double quotes.
				if (scriptToProcess.Contains("\""))
				{
					scriptToProcess = scriptToProcess.Replace("\"", string.Empty);
				}

				FileInfo result = new FileInfo(Path.Combine(folderToUnpack, scriptToProcess));
				if (!result.Exists)
				{
					errorMessage = $"The reference to the extracted file is not correct ({result.FullName})";
				}

				// Security measure.
				if (!result.FullName.StartsWith(folderToUnpack, StringComparison.OrdinalIgnoreCase))
				{
					errorMessage = $"The reference to the extracted file is not correct ({result.FullName})";
				}

				return result.FullName;
			}
			catch
			{
				throw new Exception(errorMessage);
			}
		}

		/// <summary>
		/// Recreates the final files and folders structure from the innounp unpacked content.
		/// </summary>
		/// <param name="folderUnpacked">The folder where the innounp content has been unpacked.</param>
		private void ProcessInnoContent(string folderUnpacked)
		{
			string sourceRoot = Path.Combine(folderUnpacked, "app");
			if (!Directory.Exists(sourceRoot))
			{
				sourceRoot = Path.Combine(folderUnpacked, "{app}");
			}

			if (!Directory.Exists(sourceRoot))
			{
				return;
			}

			string destinationRoot = folderUnpacked + ".inno";
			if (Directory.Exists(destinationRoot))
			{
				Directory.Delete(destinationRoot, true);
			}

			Directory.CreateDirectory(destinationRoot);
			MoveDirectoryContent(sourceRoot, destinationRoot);
			Directory.Delete(folderUnpacked, true);
			Directory.Move(destinationRoot, folderUnpacked);
		}

		/// <summary>
		/// In case the unpacked folder has only one sub folder and no files at root level it removes it to avoid a root folder with the version number in it.
		/// </summary>
		/// <param name="folderUnpacked">The folder inside which the program has been unpacked.</param>
		private void ProcessOneRootFolder(string folderUnpacked)
		{
			if (!(Directory.GetDirectories(folderUnpacked).Length == 1 && Directory.GetFiles(folderUnpacked).Length == 0))
			{
				return;
			}

			string dirDestinationRoot = folderUnpacked + ".unroot";
			if (Directory.Exists(dirDestinationRoot))
			{
				Directory.Delete(dirDestinationRoot, true);
			}

			DirectoryInfo dirRoot = new DirectoryInfo(Directory.GetDirectories(folderUnpacked)[0]);
			Directory.Move(dirRoot.FullName, dirDestinationRoot);
			Directory.Move(dirDestinationRoot, folderUnpacked);
		}

		/// <summary>
		/// Processes the paf unpacked package.
		/// It takes the raw extracted folder and recreates the paf final files and folders structure.
		/// </summary>
		/// <param name="filePackageFullPath">The full path of the paf package to process.</param>
		/// <param name="folderUnpacked">The folder where the paf content has been unpacked.</param>
		private void ProcessPAFContent(string filePackageFullPath, string folderUnpacked)
		{
			if (!filePackageFullPath.EndsWith(".paf.exe", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			string dirDestinationRoot = folderUnpacked + ".paf";
			string dirSourceRoot = folderUnpacked;

			if (Directory.Exists(dirDestinationRoot))
			{
				Directory.Delete(dirDestinationRoot, true);
			}

			Directory.CreateDirectory(dirDestinationRoot);

			string dirDestinationApp = Path.Combine(dirDestinationRoot, "App");
			string dirDestinationData = Path.Combine(dirDestinationRoot, "Data");
			string dirDestinationOther = Path.Combine(dirDestinationRoot, "Other");
			Directory.CreateDirectory(dirDestinationApp);
			Directory.CreateDirectory(dirDestinationData);
			Directory.CreateDirectory(dirDestinationOther);

			foreach (string file in Directory.GetFiles(dirSourceRoot))
			{
				File.Move(file, Path.Combine(dirDestinationRoot, Path.GetFileName(file)), true);
			}

			foreach (string file in Directory.GetFiles(dirSourceRoot, "*.nsi"))
			{
				try
				{
					File.Delete(file);
				}
				catch { }
			}

			string dirSourceRO = Path.Combine(dirSourceRoot, "$R0");
			if (Directory.Exists(dirSourceRO))
			{
				MoveDirectoryContent(dirSourceRO, dirDestinationOther);
			}

			string dirSource2 = Path.Combine(dirSourceRoot, "$2");
			if (Directory.Exists(dirSource2))
			{
				MoveDirectoryContent(dirSource2, dirDestinationRoot);
			}

			string dirSourceOther = Path.Combine(dirSourceRoot, "Other");
			if (Directory.Exists(dirSourceOther))
			{
				MoveDirectoryContent(dirSourceOther, dirDestinationOther);
			}

			string dirSourceApp = Path.Combine(dirSourceRoot, "App");
			if (Directory.Exists(dirSourceApp))
			{
				MoveDirectoryContent(dirSourceApp, dirDestinationApp);
			}

			string dirSourceOutdir = Path.Combine(dirSourceRoot, "$_OUTDIR");
			if (Directory.Exists(dirSourceOutdir))
			{
				string dirSourceOutdirApp = Path.Combine(dirSourceOutdir, "App");
				string dirSourceOutdirHelp = Path.Combine(dirSourceOutdir, "Help");
				string dirSourceOutdirSource = Path.Combine(dirSourceOutdir, "Source");
				string dirSourceOutdirData = Path.Combine(dirSourceOutdir, "Data");
				string dirSourceOutdirDefaultData = Path.Combine(dirSourceOutdir, "DefaultData");

				if (Directory.Exists(dirSourceOutdirApp))
				{
					MoveDirectoryContent(dirSourceOutdirApp, dirDestinationApp);
				}

				if (Directory.Exists(dirSourceOutdirHelp))
				{
					MoveDirectoryContent(dirSourceOutdirHelp, Path.Combine(dirDestinationOther, "Help"));
				}

				if (Directory.Exists(dirSourceOutdirSource))
				{
					MoveDirectoryContent(dirSourceOutdirSource, Path.Combine(dirDestinationOther, "Source"));
				}

				if (Directory.Exists(dirSourceOutdirData))
				{
					MoveDirectoryContent(dirSourceOutdirData, dirDestinationData);
				}

				if (Directory.Exists(dirSourceOutdirDefaultData))
				{
					MoveDirectoryContent(dirSourceOutdirDefaultData, Path.Combine(dirDestinationApp, "DefaultData"));
				}

				Directory.Delete(dirSourceOutdir, true);
			}

			if (Directory.Exists(Path.Combine(dirSourceRoot, "$PLUGINSDIR", "Downloaded")))
			{
				MoveDirectoryContent(Path.Combine(dirSourceRoot, "$PLUGINSDIR", "Downloaded"), dirDestinationRoot);
			}

			Directory.Delete(dirSourceRoot, true);
			Directory.Move(dirDestinationRoot, dirSourceRoot);
		}

		private bool UnpackWithExe(string fileExeFullPath, string folderToUnpack, string commandlineParameters)
		{
			if (string.IsNullOrWhiteSpace(fileExeFullPath) || !File.Exists(fileExeFullPath))
			{
				return false;
			}

			ProcessStartInfo processStartInfo = new ProcessStartInfo();
			processStartInfo.WindowStyle = ProcessWindowStyle.Hidden;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.FileName = fileExeFullPath;
			// NSIS supports long file path because the file path is always the last argument.
			processStartInfo.Arguments = string.Format(commandlineParameters, folderToUnpack);
			Process process = new Process();
			process.StartInfo = processStartInfo;
			process.Start();
			process.WaitForExit();
			return true;
		}

		private void MoveDirectoryContent(string sourceFolder, string destinationFolder)
		{
			Directory.CreateDirectory(destinationFolder);
			foreach (string file in Directory.GetFiles(sourceFolder))
			{
				File.Move(file, Path.Combine(destinationFolder, Path.GetFileName(file)), true);
			}

			foreach (string directory in Directory.GetDirectories(sourceFolder))
			{
				MoveDirectoryContent(directory, Path.Combine(destinationFolder, Path.GetFileName(directory)));
			}

			Directory.Delete(sourceFolder, true);
		}

		private bool DeleteFolder(string folder)
		{
			try
			{
				if (Directory.Exists(folder))
				{
					Directory.Delete(folder, true);
				}

				return true;
			}
			catch
			{
				return false;
			}
		}

		private string ComputePackageHash(string filePath)
		{
			using (var sha256 = System.Security.Cryptography.SHA256.Create())
			{
				using (var fileStream = System.IO.File.OpenRead(filePath))
				{
					byte[] hash = sha256.ComputeHash(fileStream);
					StringBuilder stringBuilder = new StringBuilder(hash.Length * 2);
					foreach (byte hashByte in hash)
					{
						stringBuilder.Append(hashByte.ToString("x2"));
					}

					return stringBuilder.ToString();
				}
			}
		}

		private static void CopyDirectory(string source, string destination)
		{
			Directory.CreateDirectory(destination);
			foreach (string file in Directory.GetFiles(source))
			{
				string destinationFile = Path.Combine(destination, Path.GetFileName(file));
				if (File.Exists(destinationFile))
				{
					File.Delete(destinationFile);
				}

				File.Copy(file, destinationFile, true);
			}

			foreach (string directory in Directory.GetDirectories(source))
			{
				string destinationDirectory = Path.Combine(destination, Path.GetFileName(directory));
				CopyDirectory(directory, destinationDirectory);
			}
		}

		private async Task ExecuteWithEnvVarOperationsAsync(List<ExecutableMapping> executables, List<SPSEnvVarOperation> envVarOperations, string destinationFolder)
		{
			foreach (ExecutableMapping executable in executables)
			{
				if (string.IsNullOrWhiteSpace(executable.InstalledFullPath))
				{
					continue;
				}

				bool environmentVariablesRequired = envVarOperations != null && envVarOperations.Any(o => o != null && !string.IsNullOrWhiteSpace(o.Name));
				if (!environmentVariablesRequired)
				{
					continue;
				}

				string batchFileFullPath = Path.Combine(Path.GetTempPath(), "SyMenuCLI_" + Guid.NewGuid().ToString("N") + ".bat");
				StringBuilder batchContent = new StringBuilder();
				batchContent.AppendLine("@echo off");
				foreach (SPSEnvVarOperation operation in envVarOperations)
				{
					if (operation == null || string.IsNullOrWhiteSpace(operation.Name))
					{
						continue;
					}

					if (operation.IsAdd)
					{
						batchContent.AppendLine(string.Format("set \"{0}={1}\"", operation.Name, operation.Value));
					}
					else
					{
						batchContent.AppendLine(string.Format("set \"{0}=\"", operation.Name));
					}
				}

				batchContent.AppendLine(string.Format("\"{0}\" {1}", executable.InstalledFullPath, executable.ExeParameters ?? string.Empty));

				await File.WriteAllTextAsync(batchFileFullPath, batchContent.ToString());

				if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
				{
					Process batchProcess = new Process();
					ProcessStartInfo batchStartInfo = new ProcessStartInfo();
					batchStartInfo.WindowStyle = ProcessWindowStyle.Hidden;
					batchStartInfo.CreateNoWindow = true;
					batchStartInfo.FileName = "cmd.exe";
					batchStartInfo.Arguments = "/c \"" + batchFileFullPath + "\"";
					batchProcess.StartInfo = batchStartInfo;
					batchProcess.Start();
					batchProcess.WaitForExit();
					executable.InstalledFullPath = batchFileFullPath;
					executable.CommandLine = batchFileFullPath;
				}
			}
		}

		private List<ExecutableMapping> MapExecutables(SPSSchema sps, string destinationFolder)
		{
			List<ExecutableMapping> mappings = new List<ExecutableMapping>();
			if (sps?.MainExeNames == null)
			{
				return mappings;
			}

			foreach (var exe in sps.MainExeNames)
			{
				string installedFullPath = exe != null && !string.IsNullOrEmpty(exe.ExeFullRelativePath) ? Path.Combine(destinationFolder, exe.ExeFullRelativePath) : Path.Combine(destinationFolder, exe?.ExeName ?? string.Empty);

				mappings.Add(new ExecutableMapping
				{
					ExeName = exe?.ExeName,
					ExeFullRelativePath = exe?.ExeFullRelativePath,
					ExeParameters = exe?.ExeParameters,
					InstalledFullPath = installedFullPath,
					CommandLine = string.IsNullOrWhiteSpace(exe?.ExeParameters) ? string.Empty : installedFullPath + " " + exe.ExeParameters
				});
			}

			return mappings;
		}
	}
}
