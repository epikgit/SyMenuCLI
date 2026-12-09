//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;
using System.Net;

namespace SyMenuCLI.Infrastructure.Downloading
{
	/// <summary>
	/// The http/https based package downloader.
	/// It ports the download strategy of the SyMenu engine: it uses the Wget user agent and falls back to a browser user agent when the server refuses the first attempt.
	/// </summary>
	public class HttpSPSPackageDownloader : ISPSPackageDownloader
	{
		/// <summary>
		/// Specifies the user agent string used to allow the download request from the source web site. It's the Wget emulation used by the SyMenu engine.
		/// </summary>
		private const string UserAgentWGET = "Wget/1.21.2";

		/// <summary>
		/// Represents the default HTTP User-Agent string for identifying requests as originating from Firefox 121 on Windows 10 (64-bit).
		/// </summary>
		private const string UserAgentHttp = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:121.0) Gecko/20100101 Firefox/121.0";

		/// <summary>
		/// Web sites that need a referrer in the request header.
		/// </summary>
		private static readonly List<string> WebSiteNeedReferer = new List<string> { "nirsoft", "irfanview", "sordum", "softsea", "www.toms-world", "singlecellsoftware", "windows-repair-toolbox", "petges" };

		/// <summary>
		/// Default timeout for the response in milliseconds.
		/// </summary>
		private const int TimeoutMilliseconds = 10000;

		public async Task<SPSPackageInfo> DownloadAsync(string downloadUrl, CancellationToken cancellationToken, Action<long, long> progressCallback = null)
		{
			string tempFileFullPath = Path.Combine(Path.GetTempPath(), "SyMenuCLI_" + Guid.NewGuid().ToString("N") + ".package");

			bool success = await DownloadFromHttpAsync(downloadUrl, tempFileFullPath, cancellationToken, false, progressCallback).ConfigureAwait(false);

			if (!success)
			{
				try
				{
					if (File.Exists(tempFileFullPath))
					{
						File.Delete(tempFileFullPath);
					}
				}
				catch { }

				throw new HttpRequestException($"The package download from '{downloadUrl}' has been refused or failed.");
			}

			FileInfo fileInfo = new FileInfo(tempFileFullPath);
			return new SPSPackageInfo
			{
				FullPath = tempFileFullPath,
				SizeBytes = fileInfo.Length,
				IsRemote = true,
				SourceUrl = downloadUrl
			};
		}

		/// <summary>
		/// Downloads a file from http or https url and creates the destination file.
		/// It uses the Wget user agent and falls back to the browser user agent when the server refuses the first attempt.
		/// </summary>
		/// <param name="downloadUrl">The url where the file is located.</param>
		/// <param name="destinationFileFullPath">Full path of the file to create.</param>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <param name="forceUserAgent">If true it forces the user agent to act as a browser instead of Wget.</param>
		/// <param name="progressCallback">Optional callback to report the download progress (downloaded bytes, total bytes).</param>
		/// <returns>True if the download has been executed successfully otherwise false.</returns>
		private async Task<bool> DownloadFromHttpAsync(string downloadUrl, string destinationFileFullPath, CancellationToken cancellationToken, bool forceUserAgent = false, Action<long, long> progressCallback = null)
		{
			string referer = GetReferer(downloadUrl);
			CookieContainer cookieContainer = forceUserAgent ? new CookieContainer() : null;
			string userAgent = forceUserAgent ? UserAgentHttp : UserAgentWGET;

			try
			{
				using (var httpClientHandler = new HttpClientHandler
				{
					ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
				})
				using (var httpClient = new HttpClient(httpClientHandler))
				{
					if (cookieContainer != null)
					{
						httpClientHandler.CookieContainer = cookieContainer;
					}

					if (!string.IsNullOrEmpty(referer))
					{
						httpClient.DefaultRequestHeaders.Add("Referer", referer);
					}

					// With the wrong user agent some web sites activate a redirected download mode
					httpClient.DefaultRequestHeaders.Add("User-Agent", userAgent);
					httpClient.Timeout = new TimeSpan(TimeoutMilliseconds * 10000);

					using (var httpResponse = await httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
					{
						if (httpResponse.StatusCode == HttpStatusCode.OK)
						{
							// Ask for the file size evaluating the header response
							long? fileSize = httpResponse.Content?.Headers.ContentLength;

							// Check for a problem
							if (!fileSize.HasValue || fileSize < 1)
							{
								return false;
							}

							// Start the streamed download with progress reporting
							using (var contentStream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken))
							using (var fileStream = new FileStream(destinationFileFullPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
							{
								byte[] buffer = new byte[81920];
								int read;
								long downloadedBytes = 0;
								while ((read = await contentStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
								{
									await fileStream.WriteAsync(buffer, 0, read, cancellationToken);
									downloadedBytes += read;
									progressCallback?.Invoke(downloadedBytes, fileSize ?? 0);
								}
							}

							return true;
						}

						if (!forceUserAgent && (httpResponse.StatusCode == HttpStatusCode.Forbidden || httpResponse.StatusCode == HttpStatusCode.NotAcceptable))
						{
							// In case of forbidden url try to act as a browser with the forceUserAgent parameter
							return await DownloadFromHttpAsync(downloadUrl, destinationFileFullPath, cancellationToken, true, progressCallback).ConfigureAwait(false);
						}

						return false;
					}
				}
			}
			catch (Exception)
			{
				// In case of a generic error try to act as a browser once, before abandoning.
				if (!forceUserAgent)
				{
					return await DownloadFromHttpAsync(downloadUrl, destinationFileFullPath, cancellationToken, true, progressCallback).ConfigureAwait(false);
				}

				return false;
			}
		}

		/// <summary>
		/// Returns the referrer to use, if the target web site needs it.
		/// </summary>
		/// <param name="downloadUrl">The download url.</param>
		/// <returns>The referrer or null.</returns>
		private string GetReferer(string downloadUrl)
		{
			return WebSiteNeedReferer.Any(s => downloadUrl.Contains(s, StringComparison.OrdinalIgnoreCase)) ? downloadUrl : null;
		}
	}
}
