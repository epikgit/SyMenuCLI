//--------------------------------------------------------------------------------------------------------------
// Copyright (c) 2026 epikgit
// SPDX-License-Identifier: Apache-2.0
//--------------------------------------------------------------------------------------------------------------

using System.Xml.Serialization;

namespace SyMenuCLI.Domain.Entities
{
	/// <summary>
	/// The executable of a SPS program with its relative full path and parameters.
	/// </summary>
	[XmlType("SPSSchemaExe", Namespace = "http://spsconsortium.net/schema/SPS.xsd")]
	[XmlRoot("SPSSchemaExe", Namespace = "http://spsconsortium.net/schema/SPS.xsd", IsNullable = false)]
	public class SPSSchemaExe
	{
		/// <summary>
		/// The executable full relative path inside the installed program folder.
		/// </summary>
		[XmlElement("ExeFullRelativePath")]
		public string ExeFullRelativePath { get; set; }

		/// <summary>
		/// The executable name.
		/// </summary>
		[XmlElement("ExeName")]
		public string ExeName { get; set; }

		/// <summary>
		/// The executable parameters.
		/// </summary>
		[XmlElement("ExeParameters")]
		public string ExeParameters { get; set; }
	}
}
