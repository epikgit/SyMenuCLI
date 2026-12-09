//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Interfaces;
using System.Diagnostics;

namespace SyMenuCLI.Infrastructure.Unpacking
{
	/// <summary>
	/// The package unpacker. It uses the external tools for all the supported package formats.
	/// The package format is driven by the PackerFormat field of the SPS and not by the downloaded file extension or content.
	/// </summary>
	public class SPSPackageUnpacker : ISPSPackageUnpacker
	{
		public Task<bool> UnpackAsync(string packageFullPath, string destinationFolder, string packerFormat, CancellationToken cancellationToken)
		{
			return Task.Run(() => Unpack(packageFullPath, destinationFolder, packerFormat), cancellationToken);
		}

		public bool Unpack(string packageFullPath, string destinationFolder, string packerFormat)
		{
			if (string.IsNullOrWhiteSpace(packageFullPath) || !File.Exists(packageFullPath))
			{
				return false;
			}

			string format = (packerFormat ?? string.Empty).Trim();
			bool isInnoSetup = format.Equals("InnoSetup", StringComparison.OrdinalIgnoreCase)
				|| format.Equals("inno setup", StringComparison.OrdinalIgnoreCase)
					|| format.Equals("innounp", StringComparison.OrdinalIgnoreCase);

			if (isInnoSetup)
			{
				return UnpackWithInnoSetup(packageFullPath, destinationFolder);
			}

			if (string.Equals(format, "msi", StringComparison.OrdinalIgnoreCase))
			{
				return UnpackWithMsi(packageFullPath, destinationFolder);
			}

			// zip, rar, 7z and every other supported archive are handled by the external 7z library.
			return UnpackWithExternalTool(packageFullPath, destinationFolder, Resolve7zTool());
		}

		private string ResolveInnoSetupTool()
		{
			string toolPath = Environment.GetEnvironmentVariable("SYMENUPACKAGETOOLINNOUP");
			if (string.IsNullOrWhiteSpace(toolPath) || !File.Exists(toolPath))
			{
				string shippedToolPath = Path.Combine(AppContext.BaseDirectory, "lib", "innounp.exe");
				if (File.Exists(shippedToolPath))
				{
					toolPath = shippedToolPath;
				}
			}

			if (string.IsNullOrWhiteSpace(toolPath) || !File.Exists(toolPath))
			{
				toolPath = @"C:\Program Files (x86)\Inno Setup 6\innoup.exe";
			}

			return toolPath;
		}

		private string Resolve7zTool()
		{
			string toolPath7z = Environment.GetEnvironmentVariable("SYMENUPACKAGETOOL7Z");
			if (string.IsNullOrWhiteSpace(toolPath7z) || !File.Exists(toolPath7z))
			{
				string shippedToolPath = Path.Combine(AppContext.BaseDirectory, "lib", "7z.exe");
				if (File.Exists(shippedToolPath))
				{
					toolPath7z = shippedToolPath;
				}
			}

			if (string.IsNullOrWhiteSpace(toolPath7z) || !File.Exists(toolPath7z))
			{
				toolPath7z = @"C:\Program Files/7-Zip/7z.exe";
			}

			return toolPath7z;
		}

		private bool UnpackWithInnoSetup(string packageFullPath, string destinationFolder)
		{
			Process process = new Process();
			ProcessStartInfo startInfo = new ProcessStartInfo();
			startInfo.WindowStyle = ProcessWindowStyle.Hidden;
			startInfo.CreateNoWindow = true;
			startInfo.FileName = ResolveInnoSetupTool();
			startInfo.ArgumentList.Add("-x");
			startInfo.ArgumentList.Add("-d" + destinationFolder);
			startInfo.ArgumentList.Add("-b");
			startInfo.ArgumentList.Add("-y");
			startInfo.ArgumentList.Add(packageFullPath);
			process.StartInfo = startInfo;
			process.Start();
			process.WaitForExit();
			return process.ExitCode == 0;
		}

		private bool UnpackWithMsi(string packageFullPath, string destinationFolder)
		{
			Process process = new Process();
			ProcessStartInfo startInfo = new ProcessStartInfo();
			startInfo.WindowStyle = ProcessWindowStyle.Hidden;
			startInfo.CreateNoWindow = true;
			startInfo.FileName = "msiexec";
			startInfo.Arguments = @" /a """ + packageFullPath + @""" /qn TARGETDIR=""" + destinationFolder + @""" ";
			process.StartInfo = startInfo;
			process.Start();
			process.WaitForExit();
			return process.ExitCode == 0;
		}

		private bool UnpackWithExternalTool(string packageFullPath, string destinationFolder, string toolPath)
		{
			Process process = new Process();
			ProcessStartInfo startInfo = new ProcessStartInfo();
			startInfo.WindowStyle = ProcessWindowStyle.Hidden;
			startInfo.CreateNoWindow = true;
			startInfo.FileName = toolPath;
			// The arguments are added as single items to correctly handle paths with spaces.
			startInfo.ArgumentList.Add("x");
			startInfo.ArgumentList.Add(packageFullPath);
			startInfo.ArgumentList.Add("-y");
			startInfo.ArgumentList.Add("-o" + destinationFolder);
			process.StartInfo = startInfo;
			process.Start();
			process.WaitForExit();
			return process.ExitCode == 0 || process.ExitCode == 1;
		}
	}
}
