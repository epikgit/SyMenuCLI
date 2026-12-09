//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using SyMenuCLI.Domain.Entities;
using SyMenuCLI.Domain.Interfaces;

namespace SyMenuCLI.Infrastructure.Feedback
{
	/// <summary>
	/// The console feedback service. Progress messages are written to the error stream so that the standard output can be used for structured results.
	/// </summary>
	public class ConsoleFeedbackService : IFeedbackService
	{
		public void WriteProgress(string message)
		{
			if (!string.IsNullOrWhiteSpace(message))
			{
				Console.Error.WriteLine(message);
			}
		}

		public void ReportStep(string stepName, SPSInstallStepStatus status, string message)
		{
			string statusText = status switch
			{
				SPSInstallStepStatus.Running => "Running",
				SPSInstallStepStatus.Success => "Success",
				SPSInstallStepStatus.Failed => "Failed",
				SPSInstallStepStatus.Skipped => "Skipped",
				_ => status.ToString()
			};

			string icon = status switch
			{
				SPSInstallStepStatus.Running => "⏳",
				SPSInstallStepStatus.Success => "✔",
				SPSInstallStepStatus.Failed => "✖",
				SPSInstallStepStatus.Skipped => "➖",
				_ => string.Empty
			};

			Console.Error.WriteLine($"[{stepName}] {icon} {statusText}: {message}");
		}
	}
}
