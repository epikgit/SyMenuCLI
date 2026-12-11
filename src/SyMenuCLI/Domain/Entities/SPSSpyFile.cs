//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Infrastructure.Helper;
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
		private const int CurrentSchemaVersion = 1;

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
		private static SPSSpyFileContent CreateContent(SPSSchema sps, IEnumerable<ExecutableMapping> executables)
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

					spyExecutables.Add(new SPSSpyFileExecutable
					{
						Name = executable.ExeName ?? string.Empty,
						RelativePath = FilesFoldersHelper.ToWindowsRelativePath(executable.GetRelativePath()),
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
		private static string Serialize(SPSSpyFileContent content)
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

	}
}
