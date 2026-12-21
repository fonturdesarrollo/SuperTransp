using System.Text.Json.Serialization;

namespace SuperTransp.Models
{
	// What deleting an organization removes. Filled before the delete runs, so it also feeds the confirmation dialog.
	public class PublicTransportGroupDeleteSummary
	{
		public int PublicTransportGroupId { get; set; }
		public string? PublicTransportGroupRif { get; set; }
		public string? PTGCompleteName { get; set; }
		public string? StateName { get; set; }

		// Rows in DriverPublicTransportGroup (one per partner number)
		public int Partners { get; set; }
		// Driver records removed because they belong to no other organization
		public int Drivers { get; set; }
		public int Supervisions { get; set; }
		public int SupervisionPictures { get; set; }
		public int SupervisionSummaries { get; set; }
		public int SupervisionSummaryPictures { get; set; }
		public int Routes { get; set; }
		public int GasStations { get; set; }
		public int ProceduresByPublicTransportGroup { get; set; }
		public int ProceduresByDriver { get; set; }

		// Used to clean the picture folders on the FTP server after the delete
		public List<int> DriverPublicTransportGroupIdsWithPictures { get; set; } = new();
		public List<string> SupervisionSummaryPictureUrls { get; set; } = new();

		// The organization as it was before the delete, for the logbook
		[JsonIgnore]
		public PublicTransportGroupViewModel Organization { get; set; } = new();

		// Set when the delete succeeded but the logbook entry could not be written
		public string? LogbookError { get; set; }
	}
}
