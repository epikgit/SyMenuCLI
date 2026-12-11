//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The spy file that marks a folder as installed by SyMenuCLI and describes the installed program.
	/// It has a fixed name, it is written at every install or update and its presence is enough to allow the uninstall.
	/// </summary>
	public static class SPSSpyFile
	{
		/// <summary>
		/// The fixed name of the spy file stored in the destination folder of the installed program.
		/// </summary>
		public const string FileName = ".sps-install.json";

		/// <summary>
		/// The version of the spy file format written by this version of SyMenuCLI.
		/// </summary>
		public const int CurrentSchemaVersion = 1;

		private static readonly JsonSerializerOptions _SerializerOptions = new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			WriteIndented = true,
			NewLine = "\n",
			// The text is for agents and people: the characters like & and ' and the non ASCII letters are not escaped.
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		};

		/// <summary>
		/// Creates the spy file content from the SPS and from the executables to run, as they are returned by the install.
		/// </summary>
		/// <param name="sps">The SPS of the installed program.</param>
		/// <param name="executables">The mapped executables. The generated .bat launchers must already be applied to them.</param>
		public static SPSSpyFileContent CreateContent(SPSSchema sps, IEnumerable<ExecutableMapping> executables)
		{
			List<SPSSpyFileExecutable> spyExecutables = new List<SPSSpyFileExecutable>();
			if (executables != null)
			{
				foreach (ExecutableMapping executable in executables)
				{
					if (executable == null)
					{
						continue;
					}

					string relativePath = !string.IsNullOrEmpty(executable.ExeFullRelativePath) ? executable.ExeFullRelativePath : executable.ExeName;
					spyExecutables.Add(new SPSSpyFileExecutable
					{
						Name = executable.ExeName ?? string.Empty,
						RelativePath = NormalizeRelativePath(relativePath),
						Parameters = executable.ExeParameters ?? string.Empty
					});
				}
			}

			return new SPSSpyFileContent
			{
				SchemaVersion = CurrentSchemaVersion,
				ProgramName = sps?.ProgramName ?? string.Empty,
				Version = sps?.Version ?? string.Empty,
				Platform = sps?.Platform ?? string.Empty,
				Executables = spyExecutables,
				ReleaseDate = sps != null && sps.ReleaseDate != default ? sps.ReleaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty,
				Category = sps?.Category ?? string.Empty,
				Description = sps?.Description ?? string.Empty,
				ProgramPublisherWebSite = sps?.ProgramPublisherWebSite ?? string.Empty,
				HasCommandLine = sps != null && sps.HasCommandLine,
				Stealth = sps?.Stealth ?? string.Empty,
				Dependency = sps?.Dependency ?? string.Empty,
				Note = sps?.Note ?? string.Empty
			};
		}

		/// <summary>
		/// Serializes the spy file content as indented JSON with camelCase property names.
		/// </summary>
		/// <param name="content">The spy file content.</param>
		public static string Serialize(SPSSpyFileContent content)
		{
			return JsonSerializer.Serialize(content, _SerializerOptions);
		}

		/// <summary>
		/// Writes the spy file in the destination folder as UTF-8 without BOM. A previous spy file is completely overwritten.
		/// </summary>
		/// <param name="destinationFolder">The destination folder of the installed program.</param>
		/// <param name="sps">The SPS of the installed program.</param>
		/// <param name="executables">The mapped executables. The generated .bat launchers must already be applied to them.</param>
		public static void Write(string destinationFolder, SPSSchema sps, IEnumerable<ExecutableMapping> executables)
		{
			string json = Serialize(CreateContent(sps, executables));
			File.WriteAllText(Path.Combine(destinationFolder, FileName), json, new UTF8Encoding(false));
		}

		/// <summary>
		/// Normalizes an executable path to a path relative to the installation folder, with the Windows separator '\' and without the leading '.\'.
		/// </summary>
		private static string NormalizeRelativePath(string path)
		{
			string windowsPath = (path ?? string.Empty).Trim().Replace('/', '\\');
			while (windowsPath.StartsWith(".\\", StringComparison.Ordinal))
			{
				windowsPath = windowsPath.Substring(2);
			}

			return windowsPath;
		}
	}
}
