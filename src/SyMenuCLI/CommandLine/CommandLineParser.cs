//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

namespace SyMenuCLI.CommandLine
{
	/// <summary>
	/// The minimal command line parser.
	/// </summary>
	public class CommandLineParser
	{
		/// <summary>
		/// Parses the command line arguments.
		/// </summary>
		/// <param name="args">The arguments to parse.</param>
		/// <returns>The parsed command.</returns>
		public ParsedCommand Parse(string[] args)
		{
			string commandName = "install";
			if (args != null && args.Length > 0)
			{
				string rawCommand = args[0];
				if (rawCommand.StartsWith("--", StringComparison.OrdinalIgnoreCase))
				{
					commandName = rawCommand.Substring(2);
				}
				else
				{
					// I comandi devono essere specificati con il doppio trattino (es. --install).
					// I token senza prefisso (es. "install") o con prefisso singolo (es. "-install")
					// vengono considerati comandi non supportati.
					commandName = rawCommand.StartsWith("-", StringComparison.Ordinal)
						? rawCommand
						: "-" + rawCommand;
				}
			}

			ParsedCommand command = new ParsedCommand
			{
				Name = commandName,
				Options = new InstallCommandOptions()
			};

			List<string> positionalArguments = new List<string>();
			Dictionary<string, string> options = new Dictionary<string, string>();

			for (int i = 1; i < args.Length; i++)
			{
				string arg = args[i];
				if (string.IsNullOrWhiteSpace(arg))
				{
					continue;
				}

				if (arg.StartsWith("--", StringComparison.OrdinalIgnoreCase))
				{
					string key = arg.Substring(2);
					string value = null;
					int equalsPosition = key.IndexOf('=');
					if (equalsPosition > -1)
					{
						value = key.Substring(equalsPosition + 1);
						key = key.Substring(0, equalsPosition);
					}
					else
					{
						if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.OrdinalIgnoreCase))
						{
							value = args[i + 1];
							i++;
						}
					}

					options[key.ToLowerInvariant()] = value;
					continue;
				}

				positionalArguments.Add(arg);
			}

			// The first positional argument is the program id (resolved through the web API).
			command.Options.SPSId = positionalArguments.FirstOrDefault();

			// DEBUG/TEST ONLY: reads the SPS from a local file instead of the web API. The option is not part of the public usage.
			// A present but empty option is kept as an empty string so the command fails instead of silently using the web API.
			if (options.TryGetValue("sps-file", out string spsFileOption))
			{
				command.Options.SPSFilePath = spsFileOption ?? string.Empty;
			}

			if (options.TryGetValue("source", out string sourceOption) && !string.IsNullOrWhiteSpace(sourceOption))
			{
				command.Options.SourcePackagePath = sourceOption;
			}

			if (options.TryGetValue("destination", out string destinationOption) && !string.IsNullOrWhiteSpace(destinationOption))
			{
				command.Options.DestinationFolder = destinationOption;
			}

			if (options.TryGetValue("action", out string actionOption) && !string.IsNullOrWhiteSpace(actionOption))
			{
				command.Options.Action = actionOption;
			}

			return command;
		}
	}
}
