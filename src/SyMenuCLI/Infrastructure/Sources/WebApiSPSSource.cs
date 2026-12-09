//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;

namespace SyMenuCLI.Infrastructure.Sources
{
	/// <summary>
	/// The production SPS source. It gets the SPS definitions from the web API.
	/// </summary>
	/// <remarks>
	/// STUB: the web API contract has not been defined yet, so this class does not call any service.
	/// </remarks>
	public class WebApiSPSSource : ISPSSource
	{
		/// <summary>
		/// The placeholder of the web API base url.
		/// TODO: replace it with the real base url when the web API contract is defined.
		/// </summary>
		public const string BaseUrlPlaceholder = "https://TODO-sps-web-api-base-url";

		private readonly string _baseUrl;

		public WebApiSPSSource() : this(BaseUrlPlaceholder)
		{
		}

		public WebApiSPSSource(string baseUrl)
		{
			_baseUrl = baseUrl;
		}

		/// <summary>
		/// The web API base url.
		/// </summary>
		public string BaseUrl
		{
			get { return _baseUrl; }
		}

		/// <inheritdoc/>
		public Task<SPSSchema> GetAsync(string id, CancellationToken cancellationToken)
		{
			// TODO: call the web API (base url: _baseUrl) and deserialize the SPS identified by the id when the contract is defined.
			throw new NotImplementedException($"The SPS web API is not available yet: it is not possible to get the SPS '{id}'. For debug and tests use the --sps-file option.");
		}
	}
}
