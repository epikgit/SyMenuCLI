//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using System.Xml.Serialization;

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The SPS schema. It describes a single third party program to be installed.
	/// </summary>
	[XmlType("SPSSchema", Namespace = "http://spsconsortium.net/schema/SPS.xsd")]
	[XmlRoot("SPSSchema", Namespace = "http://spsconsortium.net/schema/SPS.xsd", IsNullable = false)]
	public class SPSSchema
	{
		[XmlElement("ProgramName")]
		public string ProgramName { get; set; }

		[XmlElement("Version")]
		public string Version { get; set; }

		[XmlElement("ReleaseDate")]
		public DateTime ReleaseDate { get; set; }

		[XmlElement("Category")]
		public string Category { get; set; }

		[XmlElement("Description")]
		public string Description { get; set; }

		[XmlElement("License")]
		public string License { get; set; }

		[XmlElement("ProgramPublisherName")]
		public string ProgramPublisherName { get; set; }

		[XmlElement("ProgramPublisherWebSite")]
		public string ProgramPublisherWebSite { get; set; }

		[XmlElement("Platform")]
		public string Platform { get; set; }

		[XmlElement("PackerFormat")]
		public string PackerFormat { get; set; }

		[XmlElement("InstallationArguments")]
		public string InstallationArguments { get; set; }

		[XmlArrayItem("Exe", IsNullable = false)]
		public SPSSchemaExe[] MainExeNames { get; set; }

		[XmlElement("HasCommandLine")]
		public bool HasCommandLine { get; set; }

		[XmlElement("ScriptBeforeInstall")]
		public string ScriptBeforeInstall { get; set; }

		[XmlElement("ScriptAfterInstall")]
		public string ScriptAfterInstall { get; set; }

		[XmlElement("FirstInstallCreateFiles")]
		public string FirstInstallCreateFiles { get; set; }

		[XmlElement("UpdateNoCopyFiles")]
		public string UpdateNoCopyFiles { get; set; }

		[XmlElement("CleanUpdate")]
		public bool CleanUpdate { get; set; }

		[XmlElement("Stealth")]
		public string Stealth { get; set; }

		[XmlElement("Dependency")]
		public string Dependency { get; set; }

		[XmlElement("BuiltInUpdater")]
		public bool BuiltInUpdater { get; set; }

		[XmlElement("DownloadUrl", DataType = "anyURI")]
		public string DownloadUrl { get; set; }

		[XmlElement("DownloadSizeKb")]
		public int DownloadSizeKb { get; set; }

		[XmlElement("PackageHash")]
		public string PackageHash { get; set; }

		[XmlElement("Note")]
		public string Note { get; set; }

		[XmlElement("ProgramIconBase64")]
		public string ProgramIconBase64 { get; set; }

		[XmlElement("SPSPublisherName")]
		public string SPSPublisherName { get; set; }

		[XmlElement("SPSLicense")]
		public string SPSLicense { get; set; }

		[XmlElement("SPSProgramReport", DataType = "anyURI")]
		public string SPSProgramReport { get; set; }

		[XmlElement("VirusTotalResult")]
		public SPSSchemaVirusTotalResult VirusTotalResult { get; set; }
	}
}
