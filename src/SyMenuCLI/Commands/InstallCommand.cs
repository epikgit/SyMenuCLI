//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Application.Actions;
using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using SyMenuCLI.Infrastructure.Diagnostics;
using SyMenuCLI.Infrastructure.Downloading;
using SyMenuCLI.Infrastructure.Feedback;
using SyMenuCLI.Infrastructure.Scripting;
using SyMenuCLI.Infrastructure.Sources;
using SyMenuCLI.Infrastructure.Unpacking;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SyMenuCLI.Commands
{
	/// <summary>
	/// The install command. It installs or uninstalls a single SPS program.
	/// </summary>
	public static class InstallCommand
	{
		/// <summary>
		/// Chooses the SPS source for the command and the id to ask to it.
		/// By default the SPS comes from the web API and the id is the program id.
		/// DEBUG/TEST ONLY: with the --sps-file option the SPS is read from the local file and the id is the file path.
		/// </summary>
		/// <param name="options">The command options.</param>
		/// <param name="spsId">The id to pass to the source.</param>
		/// <returns>The SPS source.</returns>
		public static ISPSSource ResolveSource(SyMenuCLI.CommandLine.InstallCommandOptions options, out string spsId)
		{
			if (options.SPSFilePath != null)
			{
				spsId = options.SPSFilePath;
				return new LocalFileSPSSource();
			}

			spsId = options.SPSId;
			return new WebApiSPSSource();
		}

		public static async Task<int> ExecuteAsync(SyMenuCLI.CommandLine.ParsedCommand command, CancellationToken cancellationToken)
		{
			ISPSSource spsSource = ResolveSource(command.Options, out string spsId);
			var feedback = new ConsoleFeedbackService();
			var downloader = new HttpSPSPackageDownloader();
			var unpacker = new SPSPackageUnpacker();
			var scriptRunner = new SPSAfterInstallScriptRunner();
			var useCase = new SPSProcessor(spsSource, feedback, downloader, unpacker, scriptRunner);

			SPSInstallAction action = SPSInstallAction.Install;
			if (string.Equals(command.Name, "uninstall", StringComparison.OrdinalIgnoreCase))
			{
				action = SPSInstallAction.Uninstall;
			}
			else if (Enum.TryParse(command.Options.Action ?? string.Empty, out SPSInstallAction parsedAction))
			{
				action = parsedAction;
			}

			var request = new SPSInstallRequest
			{
				SPSId = spsId,
				SourcePackagePath = command.Options.SourcePackagePath,
				DestinationFolder = command.Options.DestinationFolder,
				Action = action
			};

			SPSInstallResult result = await useCase.ProcessAsync(request, cancellationToken);

			JsonSerializerOptions jsonOptions = new JsonSerializerOptions
			{
				PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
				WriteIndented = false,
				Converters = { new JsonStringEnumConverter() }
			};

			string jsonResult = JsonSerializer.Serialize(result, jsonOptions);
			Console.WriteLine(jsonResult);

			return string.Equals(result.Status, "success", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
		}
	}
}
