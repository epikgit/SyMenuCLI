//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Application.Actions;
using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Infrastructure.Downloading;
using SyMenuCLI.Infrastructure.Feedback;
using SyMenuCLI.Infrastructure.Scripting;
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
		public static async Task<int> ExecuteAsync(SyMenuCLI.CommandLine.ParsedCommand command, CancellationToken cancellationToken)
		{
			var feedback = new ConsoleFeedbackService();
			var downloader = new HttpSPSPackageDownloader();
			var unpacker = new SPSPackageUnpacker();
			var scriptRunner = new SPSAfterInstallScriptRunner();
			var useCase = new SPSProcessor(feedback, downloader, unpacker, scriptRunner);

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
				SpsPath = command.Options.SpsPath,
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
