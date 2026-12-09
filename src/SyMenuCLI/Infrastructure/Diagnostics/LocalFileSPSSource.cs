//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using System.Xml;
using System.Xml.Serialization;

namespace SyMenuCLI.Infrastructure.Diagnostics
{
	/// <summary>
	/// DEBUG/TEST ONLY. An SPS source that reads the SPS definition from a local file.
	/// It is not a feature for the users: it exists to debug the install pipeline and to run the tests without the web API.
	/// The production source is <see cref="SyMenuCLI.Infrastructure.Sources.WebApiSPSSource"/>.
	/// </summary>
	public class LocalFileSPSSource : ISPSSource
	{
		/// <summary>
		/// Reads the SPS definition from a local file.
		/// </summary>
		/// <param name="id">For this debug source the id is the full path of the SPS file.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>The SPS definition.</returns>
		public Task<SPSSchema> GetAsync(string id, CancellationToken cancellationToken)
		{
			if (string.IsNullOrWhiteSpace(id))
			{
				throw new InvalidOperationException("The SPS path has not been defined.");
			}

			if (!File.Exists(id))
			{
				throw new FileNotFoundException("The SPS file has not been found.", id);
			}

			using (var stringReader = new StringReader(File.ReadAllText(id)))
			{
				using (var xmlReader = XmlReader.Create(stringReader))
				{
					var serializer = new XmlSerializer(typeof(SPSSchema));
					return Task.FromResult((SPSSchema)serializer.Deserialize(xmlReader));
				}
			}
		}
	}
}
