using ClosedXML.Excel;
using DocumentFormat.OpenXml.Presentation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Abstractions;
using SuperTransp.Controllers;
using SuperTransp.Models;
using System.Data;
using System.Globalization;
using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Core
{
	public class PublicTransportGroup : IPublicTransportGroup
	{
		private readonly IConfiguration _configuration;
		private readonly ISecurity _security;
		private readonly IDesignation _designation;
		private readonly IUniverse _universe;

		public PublicTransportGroup(IConfiguration configuration, ISecurity security, IDesignation designation, IUniverse universe)
		{
			this._configuration = configuration;
			this._security = security;
			_designation = designation;
			_universe = universe;
		}

		// Routes are hidden and ignored until AppSettings:EnablePublicTransportGroupRoutes is true
		public bool RoutesEnabled => _configuration.GetValue<bool>("AppSettings:EnablePublicTransportGroupRoutes");

		private SqlConnection GetConnection()
		{
			SqlConnection sqlConnection = new(_configuration.GetConnectionString("connectionString"));
			return sqlConnection;
		}

		public int AddOrEdit(PublicTransportGroupViewModel model)
		{
			int result = 0;
			string? beforePTGName = string.Empty;
			string? beforeRif = string.Empty;
			int? beforePartners = 0;
			int? beforeRepresentativeIdentityDocument = 0;
			string? beforeRepresentativeName = string.Empty;
			string? beforeRepresentativePhone = string.Empty;
			int? beforeDesignationId = 0;
			string? beforeModeName = string.Empty;
			string? beforeDesignationName = string.Empty;
			string? beforeUnionName = string.Empty;
			DateTime? beforeAssemblyDate = null;
			PublicTransportGroupViewModel ptgValues = new PublicTransportGroupViewModel();
			bool isEditing = false;

			try
			{
				if(model.PublicTransportGroupId > 0)
				{
					ptgValues = GetPublicTransportGroupById(model.PublicTransportGroupId);

					if (ptgValues != null)
					{
						isEditing = true;
						beforePTGName = ptgValues.PublicTransportGroupName;
						beforeRif = ptgValues.PublicTransportGroupRif;
						beforePartners = ptgValues.Partners;
						beforeRepresentativeIdentityDocument = ptgValues.RepresentativeIdentityDocument;
						beforeRepresentativeName = ptgValues.RepresentativeName;
						beforeModeName = ptgValues.ModeName;
						beforeDesignationName = ptgValues.DesignationName;
						beforeUnionName = ptgValues.UnionName;
						beforeAssemblyDate = ptgValues.AssemblyDate;
					}
				}		

				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("SuperTransp_PublicTransportGroupAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@PublicTransportGroupId", model.PublicTransportGroupId);
						cmd.Parameters.AddWithValue("@PublicTransportGroupRif", model.PublicTransportGroupRif);
						cmd.Parameters.AddWithValue("@DesignationId", model.DesignationId);
						cmd.Parameters.AddWithValue("@PublicTransportGroupName", model.PublicTransportGroupName.ToUpper().Trim());
						cmd.Parameters.AddWithValue("@ModeId", model.ModeId);
						cmd.Parameters.AddWithValue("@UnionId", model.UnionId);
						cmd.Parameters.AddWithValue("@MunicipalityId", model.MunicipalityId);
						cmd.Parameters.AddWithValue("@RepresentativeIdentityDocument", model.RepresentativeIdentityDocument);
						cmd.Parameters.AddWithValue("@RepresentativeName", model.RepresentativeName.ToUpper().Trim());
						cmd.Parameters.AddWithValue("@RepresentativePhone", model.RepresentativePhone);
						cmd.Parameters.AddWithValue("@RepresentativeEmail", SuperTransp.Core.EmailDefaults.Normalize(model.RepresentativeEmail)); // TEMP-EMAIL
						var assemblyDate = cmd.Parameters.Add("@AssemblyDate", SqlDbType.SmallDateTime);
						assemblyDate.Value = model.AssemblyDate.HasValue ? model.AssemblyDate.Value : DBNull.Value;
						cmd.Parameters.AddWithValue("@PublicTransportGroupIdModifiedDate", DateTime.Now);
						cmd.Parameters.AddWithValue("@Partners", model.Partners);
						cmd.Parameters.AddWithValue("@GasStationId", model.GasStationId);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						var ptgId = model.PublicTransportGroupId == 0 ? result : model.PublicTransportGroupId;

						if (RoutesEnabled)
						{
							SaveRoutes(sqlConnection, ptgId, model);
						}

						SqlCommand cmdDeleteGS = new("SuperTransp_GasStationPTGDelete", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};
						cmdDeleteGS.Parameters.AddWithValue("@PublicTransportGroupId", ptgId);
						cmdDeleteGS.ExecuteNonQuery();

						if (model.GasStationIds != null && model.GasStationIds.Any())
						{
							foreach (int gsId in model.GasStationIds)
							{
								SqlCommand cmdAddGS = new("SuperTransp_GasStationPTGAddOrEdit", sqlConnection)
								{
									CommandType = System.Data.CommandType.StoredProcedure
								};
								cmdAddGS.Parameters.AddWithValue("@GasStationId", gsId);
								cmdAddGS.Parameters.AddWithValue("@PublicTransportGroupId", ptgId);
								cmdAddGS.ExecuteScalar();
							}
						}						

						if (!isEditing)
						{
							ptgValues = GetPublicTransportGroupById(result);

							_security.AddLogbook(model.PublicTransportGroupId, false,
								$" Organizacion ->" +
								$" RIF: {model.PublicTransportGroupRif} -" +
								$" nombre: {ptgValues.PublicTransportGroupName} -" +
								$" modalidad: {ptgValues.ModeName} -" +
								$" entidad legal: {ptgValues.DesignationName} -" +
								$" cantidad socios: {ptgValues.Partners} -" +
								$" representante: {ptgValues.RepresentativeName} -" +
								$" cedula representante: {ptgValues.RepresentativeIdentityDocument} -" +
								$" fecha asamblea: {(ptgValues.AssemblyDate.HasValue ? ptgValues.AssemblyDate.Value.ToString("dd/MM/yyyy") : "N/D")} -" +
								$" gremio: {ptgValues.UnionName}");
						}
						else
						{
							ptgValues = GetPublicTransportGroupById(model.PublicTransportGroupId);

							_security.AddLogbook(model.PublicTransportGroupId, false,
								$" Organizacion ->" +
								$" ANTES [" +
								$" RIF: {beforeRif} -" +
								$" nombre: {beforePTGName} -" +
								$" modalidad: {beforeModeName} -" +
								$" entidad legal: {beforeDesignationName} -" +
								$" cantidad socios: {beforePartners} -" +
								$" representante: {beforeRepresentativeName} -" +
								$" cedula representante: {beforeRepresentativeIdentityDocument} -" +
								$" fecha asamblea: {(beforeAssemblyDate.HasValue ? beforeAssemblyDate.Value.ToString("dd/MM/yyyy") : "N/D")} -" +
								$" gremio: {beforeUnionName}]" +
								$" DESPUES [" +
								$" RIF: {model.PublicTransportGroupRif} -" +
								$" nombre: {ptgValues.PublicTransportGroupName} -" +
								$" modalidad: {ptgValues.ModeName} -" +
								$" entidad legal: {ptgValues.DesignationName} -" +
								$" cantidad socios: {model.Partners} -" +
								$" representante: {model.RepresentativeName} -" +
								$" cedula representante: {model.RepresentativeIdentityDocument} -" +
								$" fecha asamblea: {(model.AssemblyDate.HasValue ? model.AssemblyDate.Value.ToString("dd/MM/yyyy") : "N/D")} -" +
								$" gremio: {ptgValues.UnionName}]");
						}
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir o editar la línea de transporte {ex.Message}", ex);
			}
		}

		// Declares the sets of rows that belong to the organization. Both the summary query and the delete start with it,
		// so the counts shown to the user and the rows deleted come from the same rules.
		// A driver (person) is only removed when no other organization has them; otherwise only this organization's link goes.
		// PublicTransportGroupRoute is guarded because the routes table may not exist yet in every database.
		private const string DeleteScopeSql = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Rif varchar(50) = (SELECT PublicTransportGroupRif FROM dbo.PublicTransportGroup WHERE PublicTransportGroupId = @PublicTransportGroupId);

DECLARE @Links TABLE (DriverPublicTransportGroupId int PRIMARY KEY, DriverId int NOT NULL);
INSERT INTO @Links (DriverPublicTransportGroupId, DriverId)
SELECT DriverPublicTransportGroupId, DriverId
FROM dbo.DriverPublicTransportGroup
WHERE PublicTransportGroupId = @PublicTransportGroupId;

DECLARE @Drivers TABLE (DriverId int PRIMARY KEY);
INSERT INTO @Drivers (DriverId)
SELECT d.DriverId
FROM dbo.Driver d
WHERE (d.DriverId IN (SELECT DriverId FROM @Links) OR d.PublicTransportGroupId = @PublicTransportGroupId)
	AND NOT EXISTS (SELECT 1 FROM dbo.DriverPublicTransportGroup o
		WHERE o.DriverId = d.DriverId AND o.PublicTransportGroupId <> @PublicTransportGroupId);

DECLARE @Summaries TABLE (SupervisionSummaryId int PRIMARY KEY);
INSERT INTO @Summaries (SupervisionSummaryId)
SELECT SupervisionSummaryId FROM dbo.SupervisionSummary WHERE PublicTransportGroupId = @PublicTransportGroupId;

DECLARE @HasRouteTable bit = CASE WHEN OBJECT_ID('dbo.PublicTransportGroupRoute', 'U') IS NULL THEN 0 ELSE 1 END;
";

		// Procedures of drivers who are removed, plus the ones a remaining driver made for this organization
		private const string ProcedureByDriverScopeSql = @"
	DriverId IN (SELECT DriverId FROM @Drivers)
	OR (DriverId IN (SELECT DriverId FROM @Links) AND DriverPTGRif = @Rif)";

		public PublicTransportGroupDeleteSummary? GetDeleteSummary(int publicTransportGroupId)
		{
			try
			{
				using SqlConnection sqlConnection = GetConnection();
				sqlConnection.Open();

				return ReadDeleteSummary(sqlConnection, null, publicTransportGroupId);
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los datos de la organización a eliminar {ex.Message}", ex);
			}
		}

		public PublicTransportGroupDeleteSummary? Delete(int publicTransportGroupId)
		{
			PublicTransportGroupDeleteSummary? summary;

			try
			{
				using SqlConnection sqlConnection = GetConnection();
				sqlConnection.Open();

				using SqlTransaction transaction = sqlConnection.BeginTransaction();

				summary = ReadDeleteSummary(sqlConnection, transaction, publicTransportGroupId);

				if (summary == null)
				{
					transaction.Rollback();
					return null;
				}

				// Children first: most of these tables have no foreign keys, so the order is what keeps the data consistent
				SqlCommand cmd = new(DeleteScopeSql + @"
DELETE FROM dbo.SupervisionSummaryPicture WHERE SupervisionSummaryId IN (SELECT SupervisionSummaryId FROM @Summaries);
DELETE FROM dbo.SupervisionSummary WHERE SupervisionSummaryId IN (SELECT SupervisionSummaryId FROM @Summaries);

DELETE FROM dbo.SupervisionPicture
WHERE PublicTransportGroupId = @PublicTransportGroupId
	OR DriverId IN (SELECT DriverPublicTransportGroupId FROM @Links);

DELETE FROM dbo.Supervision WHERE DriverId IN (SELECT DriverPublicTransportGroupId FROM @Links);

DELETE FROM dbo.ProcedureByDriver WHERE " + ProcedureByDriverScopeSql + @";
DELETE FROM dbo.ProcedureByPublicTransportGroup WHERE PublicTransportGroupId = @PublicTransportGroupId;

DELETE FROM dbo.DriverPublicTransportGroup WHERE PublicTransportGroupId = @PublicTransportGroupId;

-- Drivers kept by another organization: point their own organization column to one they still belong to
UPDATE d
SET PublicTransportGroupId = (SELECT MIN(o.PublicTransportGroupId) FROM dbo.DriverPublicTransportGroup o WHERE o.DriverId = d.DriverId)
FROM dbo.Driver d
WHERE d.PublicTransportGroupId = @PublicTransportGroupId
	AND d.DriverId NOT IN (SELECT DriverId FROM @Drivers);

DELETE FROM dbo.Driver WHERE DriverId IN (SELECT DriverId FROM @Drivers);

DELETE FROM dbo.GasStationPTG WHERE PublicTransportGroupId = @PublicTransportGroupId;

IF @HasRouteTable = 1
	DELETE FROM dbo.PublicTransportGroupRoute WHERE PublicTransportGroupId = @PublicTransportGroupId;

DELETE FROM dbo.PublicTransportGroup WHERE PublicTransportGroupId = @PublicTransportGroupId;
", sqlConnection, transaction)
				{
					CommandTimeout = 300
				};
				cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
				cmd.ExecuteNonQuery();

				transaction.Commit();
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al eliminar la organización {ex.Message}", ex);
			}

			// The logbook uses its own connection, so it can only be written once the delete is committed
			try
			{
				var ptg = summary.Organization;

				_security.AddLogbook(publicTransportGroupId, true,
					$" Organizacion y toda su informacion ->" +
					$" RIF: {ptg.PublicTransportGroupRif} -" +
					$" nombre: {ptg.PTGCompleteName} -" +
					$" estado: {ptg.StateName} -" +
					$" modalidad: {ptg.ModeName} -" +
					$" entidad legal: {ptg.DesignationName} -" +
					$" gremio: {ptg.UnionName} -" +
					$" flota habilitada: {ptg.Partners} -" +
					$" representante: {ptg.RepresentativeName} -" +
					$" cedula representante: {ptg.RepresentativeIdentityDocument} -" +
					$" telefono representante: {ptg.RepresentativePhone} -" +
					$" email representante: {(string.IsNullOrEmpty(ptg.RepresentativeEmail) ? "N/D" : ptg.RepresentativeEmail)} -" +
					$" fecha asamblea: {(ptg.AssemblyDate.HasValue ? ptg.AssemblyDate.Value.ToString("dd/MM/yyyy") : "N/D")}" +
					$" | DATOS ELIMINADOS [" +
					$" asociados: {summary.Partners} -" +
					$" asociados eliminados por completo (sin otra organizacion): {summary.Drivers} -" +
					$" supervisiones: {summary.Supervisions} -" +
					$" fotos de supervision: {summary.SupervisionPictures} -" +
					$" resumenes de supervision: {summary.SupervisionSummaries} -" +
					$" fotos de resumenes: {summary.SupervisionSummaryPictures} -" +
					$" rutas: {summary.Routes} -" +
					$" estaciones de servicio asignadas: {summary.GasStations} -" +
					$" tramites de la organizacion: {summary.ProceduresByPublicTransportGroup} -" +
					$" tramites de asociados: {summary.ProceduresByDriver}]");
			}
			catch (Exception ex)
			{
				summary.LogbookError = ex.Message;
			}

			return summary;
		}

		// Returns null when the organization does not exist
		private PublicTransportGroupDeleteSummary? ReadDeleteSummary(SqlConnection sqlConnection, SqlTransaction? transaction, int publicTransportGroupId)
		{
			var ptg = GetPublicTransportGroupById(publicTransportGroupId);

			if (ptg.PublicTransportGroupId == 0)
			{
				return null;
			}

			var summary = new PublicTransportGroupDeleteSummary
			{
				PublicTransportGroupId = publicTransportGroupId,
				PublicTransportGroupRif = ptg.PublicTransportGroupRif,
				PTGCompleteName = ptg.PTGCompleteName,
				StateName = ptg.StateName,
				Organization = ptg
			};

			SqlCommand cmd = new(DeleteScopeSql + @"
DECLARE @Routes int = 0;
IF @HasRouteTable = 1
	SELECT @Routes = COUNT(*) FROM dbo.PublicTransportGroupRoute WHERE PublicTransportGroupId = @PublicTransportGroupId;

SELECT
	(SELECT COUNT(*) FROM @Links) AS Partners,
	(SELECT COUNT(*) FROM @Drivers) AS Drivers,
	(SELECT COUNT(*) FROM dbo.Supervision WHERE DriverId IN (SELECT DriverPublicTransportGroupId FROM @Links)) AS Supervisions,
	(SELECT COUNT(*) FROM dbo.SupervisionPicture
		WHERE PublicTransportGroupId = @PublicTransportGroupId
			OR DriverId IN (SELECT DriverPublicTransportGroupId FROM @Links)) AS SupervisionPictures,
	(SELECT COUNT(*) FROM @Summaries) AS SupervisionSummaries,
	(SELECT COUNT(*) FROM dbo.SupervisionSummaryPicture WHERE SupervisionSummaryId IN (SELECT SupervisionSummaryId FROM @Summaries)) AS SupervisionSummaryPictures,
	@Routes AS Routes,
	(SELECT COUNT(*) FROM dbo.GasStationPTG WHERE PublicTransportGroupId = @PublicTransportGroupId) AS GasStations,
	(SELECT COUNT(*) FROM dbo.ProcedureByPublicTransportGroup WHERE PublicTransportGroupId = @PublicTransportGroupId) AS ProceduresByPublicTransportGroup,
	(SELECT COUNT(*) FROM dbo.ProcedureByDriver WHERE " + ProcedureByDriverScopeSql + @") AS ProceduresByDriver;

SELECT l.DriverPublicTransportGroupId
FROM @Links l
WHERE EXISTS (SELECT 1 FROM dbo.SupervisionPicture sp WHERE sp.DriverId = l.DriverPublicTransportGroupId)
	OR EXISTS (SELECT 1 FROM dbo.Supervision s WHERE s.DriverId = l.DriverPublicTransportGroupId);

SELECT DISTINCT SupervisionSummaryPictureUrl
FROM dbo.SupervisionSummaryPicture
WHERE SupervisionSummaryId IN (SELECT SupervisionSummaryId FROM @Summaries)
	AND SupervisionSummaryPictureUrl IS NOT NULL;
", sqlConnection, transaction)
			{
				CommandTimeout = 300
			};
			cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);

			using (SqlDataReader dr = cmd.ExecuteReader())
			{
				if (dr.Read())
				{
					summary.Partners = Convert.ToInt32(dr["Partners"]);
					summary.Drivers = Convert.ToInt32(dr["Drivers"]);
					summary.Supervisions = Convert.ToInt32(dr["Supervisions"]);
					summary.SupervisionPictures = Convert.ToInt32(dr["SupervisionPictures"]);
					summary.SupervisionSummaries = Convert.ToInt32(dr["SupervisionSummaries"]);
					summary.SupervisionSummaryPictures = Convert.ToInt32(dr["SupervisionSummaryPictures"]);
					summary.Routes = Convert.ToInt32(dr["Routes"]);
					summary.GasStations = Convert.ToInt32(dr["GasStations"]);
					summary.ProceduresByPublicTransportGroup = Convert.ToInt32(dr["ProceduresByPublicTransportGroup"]);
					summary.ProceduresByDriver = Convert.ToInt32(dr["ProceduresByDriver"]);
				}

				if (dr.NextResult())
				{
					while (dr.Read())
					{
						summary.DriverPublicTransportGroupIdsWithPictures.Add(Convert.ToInt32(dr["DriverPublicTransportGroupId"]));
					}
				}

				if (dr.NextResult())
				{
					while (dr.Read())
					{
						summary.SupervisionSummaryPictureUrls.Add(dr["SupervisionSummaryPictureUrl"].ToString() ?? string.Empty);
					}
				}
			}

			return summary;
		}

		public PublicTransportGroupViewModel GetPublicTransportGroupById(int publicTransportGroupId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					PublicTransportGroupViewModel publicTransportGroup = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail WHERE PublicTransportGroupId = @PublicTransportGroupId", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							publicTransportGroup.PublicTransportGroupId = (int)dr["PublicTransportGroupId"];
							publicTransportGroup.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							publicTransportGroup.DesignationId = (int)dr["DesignationId"];
							publicTransportGroup.PublicTransportGroupName = (string)dr["PublicTransportGroupName"];
							publicTransportGroup.PTGCompleteName = (string)dr["PTGCompleteName"];
							publicTransportGroup.ModeId = (int)dr["ModeId"];
							publicTransportGroup.ModeName = (string)dr["ModeName"];
							publicTransportGroup.UnionId = (int)dr["UnionId"];
							publicTransportGroup.UnionName = (string)dr["UnionName"];
							publicTransportGroup.StateId = (int)dr["StateId"];
							publicTransportGroup.MunicipalityId = (int)dr["MunicipalityId"];
							publicTransportGroup.RepresentativeIdentityDocument = (int)dr["RepresentativeIdentityDocument"];
							publicTransportGroup.RepresentativeName = (string)dr["RepresentativeName"];
							publicTransportGroup.RepresentativePhone = (string)dr["RepresentativePhone"];
							publicTransportGroup.RepresentativeEmail = dr["RepresentativeEmail"] == DBNull.Value ? null : (string)dr["RepresentativeEmail"];
							publicTransportGroup.AssemblyDate = dr["AssemblyDate"] == DBNull.Value ? null : (DateTime)dr["AssemblyDate"];
							publicTransportGroup.StateName = (string)dr["StateName"];
							publicTransportGroup.Partners = (int)dr["Partners"];
							publicTransportGroup.PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"];
							publicTransportGroup.SupervisionSummaryId = (int)dr["SupervisionSummaryId"];
							publicTransportGroup.DesignationName = (string)dr["DesignationName"];
							publicTransportGroup.GasStationId = (int)dr["GasStationId"];
							publicTransportGroup.GasStationId = (int)dr["GasStationId"];

							if (dr["PublicTransportGroupIdModifiedDate"] != DBNull.Value)
							{
								publicTransportGroup.PublicTransportGroupIdModifiedDate = (DateTime)dr["PublicTransportGroupIdModifiedDate"];
							}
						}
					}

					if (RoutesEnabled)
					{
						SqlCommand cmdRoute = new("SELECT * FROM PublicTransportGroupRoute WHERE PublicTransportGroupId = @PublicTransportGroupId ORDER BY RouteNumber", sqlConnection);
						cmdRoute.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);

						using (SqlDataReader drRoute = cmdRoute.ExecuteReader())
						{
							while (drRoute.Read())
							{
								publicTransportGroup.Routes.Add(new PublicTransportGroupRouteViewModel
								{
									RouteStartName = (string)drRoute["RouteStartName"],
									RouteStartLat = ((decimal)drRoute["RouteStartLat"]).ToString(CultureInfo.InvariantCulture),
									RouteStartLng = ((decimal)drRoute["RouteStartLng"]).ToString(CultureInfo.InvariantCulture),
									RouteEndName = (string)drRoute["RouteEndName"],
									RouteEndLat = ((decimal)drRoute["RouteEndLat"]).ToString(CultureInfo.InvariantCulture),
									RouteEndLng = ((decimal)drRoute["RouteEndLng"]).ToString(CultureInfo.InvariantCulture),
									RouteGeometry = (string)drRoute["RouteGeometry"],
									RouteMidPoint1 = drRoute["RouteMidPoint1"] == DBNull.Value ? null : (string)drRoute["RouteMidPoint1"],
									RouteMidPoint2 = drRoute["RouteMidPoint2"] == DBNull.Value ? null : (string)drRoute["RouteMidPoint2"],
									RouteDistanceMeters = (int)drRoute["RouteDistanceMeters"],
									RouteDurationSeconds = (int)drRoute["RouteDurationSeconds"]
								});
							}
						}
					}

					return publicTransportGroup;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener la línea por ID {ex.Message}", ex);
			}
		}

		// All saved routes grouped by organization, without the path geometry (used by the Excel export)
		public Dictionary<int, List<PublicTransportGroupRouteViewModel>> GetAllRoutesByPublicTransportGroupId()
		{
			var routes = new Dictionary<int, List<PublicTransportGroupRouteViewModel>>();

			if (!RoutesEnabled)
			{
				return routes;
			}

			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new(
						"SELECT PublicTransportGroupId, RouteStartName, RouteEndName, RouteMidPoint1, RouteMidPoint2, " +
						"RouteDistanceMeters, RouteDurationSeconds " +
						"FROM PublicTransportGroupRoute ORDER BY PublicTransportGroupId, RouteNumber", sqlConnection);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							int ptgId = (int)dr["PublicTransportGroupId"];

							if (!routes.TryGetValue(ptgId, out var list))
							{
								list = new List<PublicTransportGroupRouteViewModel>();
								routes[ptgId] = list;
							}

							list.Add(new PublicTransportGroupRouteViewModel
							{
								RouteStartName = dr["RouteStartName"].ToString(),
								RouteEndName = dr["RouteEndName"].ToString(),
								RouteMidPoint1 = dr["RouteMidPoint1"] == DBNull.Value ? null : dr["RouteMidPoint1"].ToString(),
								RouteMidPoint2 = dr["RouteMidPoint2"] == DBNull.Value ? null : dr["RouteMidPoint2"].ToString(),
								RouteDistanceMeters = Convert.ToInt32(dr["RouteDistanceMeters"]),
								RouteDurationSeconds = Convert.ToInt32(dr["RouteDurationSeconds"])
							});
						}
					}
				}

				return routes;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener las rutas de las organizaciones {ex.Message}", ex);
			}
		}

		public HashSet<int> GetPublicTransportGroupIdsWithRoute()
		{
			if (!RoutesEnabled)
			{
				return new HashSet<int>();
			}

			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					HashSet<int> ids = new();
					SqlCommand cmd = new("SELECT DISTINCT PublicTransportGroupId FROM PublicTransportGroupRoute", sqlConnection);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ids.Add((int)dr["PublicTransportGroupId"]);
						}
					}

					return ids;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener las organizaciones con ruta {ex.Message}", ex);
			}
		}

		// Replaces all the routes of the organization with the ones of the list (taxi and moto taxi have none)
		private static void SaveRoutes(SqlConnection sqlConnection, int publicTransportGroupId, PublicTransportGroupViewModel model)
		{
			var routes = PublicTransportGroupViewModel.ModeHasRoute(model.ModeId)
				? model.Routes.Where(r => !string.IsNullOrWhiteSpace(r.RouteGeometry)).ToList()
				: new List<PublicTransportGroupRouteViewModel>();

			using SqlTransaction transaction = sqlConnection.BeginTransaction();

			SqlCommand cmdDeleteRoutes = new("SuperTransp_PublicTransportGroupRouteDelete", sqlConnection, transaction)
			{
				CommandType = System.Data.CommandType.StoredProcedure
			};
			cmdDeleteRoutes.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
			cmdDeleteRoutes.ExecuteNonQuery();

			for (int i = 0; i < routes.Count; i++)
			{
				var route = routes[i];

				SqlCommand cmdRoute = new("SuperTransp_PublicTransportGroupRouteAddOrEdit", sqlConnection, transaction)
				{
					CommandType = System.Data.CommandType.StoredProcedure
				};

				cmdRoute.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
				cmdRoute.Parameters.AddWithValue("@RouteNumber", i + 1);
				cmdRoute.Parameters.AddWithValue("@RouteStartName", route.RouteStartName!.Trim());
				cmdRoute.Parameters.AddWithValue("@RouteStartLat", decimal.Parse(route.RouteStartLat!, CultureInfo.InvariantCulture));
				cmdRoute.Parameters.AddWithValue("@RouteStartLng", decimal.Parse(route.RouteStartLng!, CultureInfo.InvariantCulture));
				cmdRoute.Parameters.AddWithValue("@RouteEndName", route.RouteEndName!.Trim());
				cmdRoute.Parameters.AddWithValue("@RouteEndLat", decimal.Parse(route.RouteEndLat!, CultureInfo.InvariantCulture));
				cmdRoute.Parameters.AddWithValue("@RouteEndLng", decimal.Parse(route.RouteEndLng!, CultureInfo.InvariantCulture));
				cmdRoute.Parameters.AddWithValue("@RouteGeometry", route.RouteGeometry);
				cmdRoute.Parameters.AddWithValue("@RouteDistanceMeters", route.RouteDistanceMeters);
				cmdRoute.Parameters.AddWithValue("@RouteDurationSeconds", route.RouteDurationSeconds);
				cmdRoute.Parameters.AddWithValue("@RouteMidPoint1", string.IsNullOrWhiteSpace(route.RouteMidPoint1) ? DBNull.Value : route.RouteMidPoint1.Trim());
				cmdRoute.Parameters.AddWithValue("@RouteMidPoint2", string.IsNullOrWhiteSpace(route.RouteMidPoint2) ? DBNull.Value : route.RouteMidPoint2.Trim());
				cmdRoute.ExecuteNonQuery();
			}

			transaction.Commit();
		}

		public List<PublicTransportGroupViewModel> GetAll()
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<PublicTransportGroupViewModel> ptg = new();
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail", sqlConnection);
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetailNoUser", sqlConnection);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.Add(new PublicTransportGroupViewModel
							{
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								DesignationId = (int)dr["DesignationId"],
								PublicTransportGroupName = (string)dr["PublicTransportGroupName"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								ModeId = (int)dr["ModeId"],
								UnionId = (int)dr["UnionId"],
								MunicipalityId = (int)dr["MunicipalityId"],
								StateId = (int)dr["StateId"],
								RepresentativeIdentityDocument = (int)dr["RepresentativeIdentityDocument"],
								RepresentativeName = (string)dr["RepresentativeName"],
								RepresentativePhone = (string)dr["RepresentativePhone"],
								DesignationName = (string)dr["DesignationName"],
								StateName = (string)dr["StateName"],
								MunicipalityName = (string)dr["MunicipalityName"],
								ModeName = (string)dr["ModeName"],
								UnionName = (string)dr["UnionName"],
								Partners = (int)dr["Partners"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"],
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todas las líneas {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<PublicTransportGroupViewModel> ptg = new();
					//Se comentó debido a que duplica si varios usuarios modifican una supervision
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail WHERE StateId = @StateId", sqlConnection);
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetailNoUser WHERE StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.Add(new PublicTransportGroupViewModel
							{
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								DesignationId = (int)dr["DesignationId"],
								PublicTransportGroupName = (string)dr["PublicTransportGroupName"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								ModeId = (int)dr["ModeId"],
								UnionId = (int)dr["UnionId"],
								MunicipalityId = (int)dr["MunicipalityId"],
								StateId = (int)dr["StateId"],
								RepresentativeIdentityDocument = (int)dr["RepresentativeIdentityDocument"],
								RepresentativeName = (string)dr["RepresentativeName"],
								RepresentativePhone = (string)dr["RepresentativePhone"],
								DesignationName = (string)dr["DesignationName"],
								StateName = (string)dr["StateName"],
								MunicipalityName = (string)dr["MunicipalityName"],
								ModeName = (string)dr["ModeName"],
								UnionName = (string)dr["UnionName"],
								Partners = (int)dr["Partners"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"],
								SupervisionSummaryId = 0,
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todas las líneas {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllStatisticsByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<PublicTransportGroupViewModel> ptg = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupStatisticsInState WHERE StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							var ptgUniverse = _universe.GetByStateId(stateId);
							var totalGlobalPartners = ptgUniverse?.TotalPublicTransportGroups;
							var totalGlobalDrivers = ptgUniverse?.TotalDrivers;

							ptg.Add(new PublicTransportGroupViewModel
							{
								StateId = (int)dr["StateId"],
								StateName = (string)dr["StateName"],
								TotalPTGInState = (int)dr["TotalPTGInState"],
								TotaPartnersByPTG = (int)dr["TotaPartnersByPTG"],
								TotalAddedPartners = (int)dr["TotalAddedPartners"],
								TotalUniversePTGInState = totalGlobalPartners ?? 0,
								TotalUniverseDriversInState = totalGlobalDrivers ?? 0,
							});
						}
					}

					if(ptg != null &&  ptg.Any())
					{
						return ptg.OrderBy(st => st.StateName).ToList();
					}
					else
					{
						return ptg.ToList();
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todas las organizaciones {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllStatistics()
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}
					//GetInternalValues();
					List<PublicTransportGroupViewModel> ptg = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupStatisticsInState", sqlConnection);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							var ptgUniverse = _universe.GetByStateId((int)dr["StateId"]);
							var totalGlobalPartners = ptgUniverse?.TotalPublicTransportGroups;
							var totalGlobalDrivers = ptgUniverse?.TotalDrivers;

							ptg.Add(new PublicTransportGroupViewModel
							{
								StateId = (int)dr["StateId"],
								StateName = (string)dr["StateName"],
								TotalPTGInState = (int)dr["TotalPTGInState"],
								TotaPartnersByPTG = (int)dr["TotaPartnersByPTG"],
								TotalAddedPartners = (int)dr["TotalAddedPartners"],
								TotalUniversePTGInState = totalGlobalPartners ?? 0,
								TotalUniverseDriversInState = totalGlobalDrivers ?? 0,
							});
						}
					}

					if (ptg != null && ptg.Any())
					{
						return ptg.OrderBy(st => st.StateName).ToList();
					}
					else
					{
						return ptg.ToList();
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todas las organizaciones {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllBySupervisedDriversAndStateIdAndNotSummaryAdded(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<PublicTransportGroupViewModel> ptg = new();

					//ESTO PERMITE QUE SOLO LAS ORGANIZACIONES CON SOCIOS IGUALES A CUPOS SEAN MOSTRADOS EN LA LISTA, SE OMITE ESTA VALIDACION PORQUE 
					//EXISTEN ORGANIZACIONES CON CUPOS VACIOS QUE DEDEN SUPERVISARSE
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail WHERE StateId = @StateId AND TotalSupervisedDrivers = Partners AND SupervisionSummaryId = 0", sqlConnection);
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail WHERE StateId = @StateId AND SupervisionSummaryId = 0", sqlConnection);
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetailForSummary WHERE StateId = @StateId AND SupervisionSummaryId = 0", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.Add(new PublicTransportGroupViewModel
							{
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								DesignationId = (int)dr["DesignationId"],
								PublicTransportGroupName = (string)dr["PublicTransportGroupName"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								ModeId = (int)dr["ModeId"],
								UnionId = (int)dr["UnionId"],
								MunicipalityId = (int)dr["MunicipalityId"],
								StateId = (int)dr["StateId"],
								RepresentativeIdentityDocument = (int)dr["RepresentativeIdentityDocument"],
								RepresentativeName = (string)dr["RepresentativeName"],
								RepresentativePhone = (string)dr["RepresentativePhone"],
								DesignationName = (string)dr["DesignationName"],
								StateName = (string)dr["StateName"],
								MunicipalityName = (string)dr["MunicipalityName"],
								ModeName = (string)dr["ModeName"],
								UnionName = (string)dr["UnionName"],
								Partners = (int)dr["Partners"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"],
								SupervisionSummaryId = (int)dr["SupervisionSummaryId"],
								UserFullName = string.Empty,
								SecurityUserId = 0,
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todas las líneas {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllBySupervisedDriversAndNotSummaryAdded()
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<PublicTransportGroupViewModel> ptg = new();
					//ESTO PERMITE QUE SOLO LAS ORGANIZACIONES CON SOCIOS IGUALES A CUPOS SEAN MOSTRADOS EN LA LISTA, SE OMITE ESTA VALIDACION PORQUE 
					//EXISTEN ORGANIZACIONES CON CUPOS VACIOS QUE DEDEN SUPERVISARSE
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail WHERE TotalSupervisedDrivers = Partners AND SupervisionSummaryId = 0", sqlConnection);
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetailForSummary WHERE SupervisionSummaryId = 0", sqlConnection);


					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.Add(new PublicTransportGroupViewModel
							{
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								DesignationId = (int)dr["DesignationId"],
								PublicTransportGroupName = (string)dr["PublicTransportGroupName"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								ModeId = (int)dr["ModeId"],
								UnionId = (int)dr["UnionId"],
								MunicipalityId = (int)dr["MunicipalityId"],
								StateId = (int)dr["StateId"],
								RepresentativeIdentityDocument = (int)dr["RepresentativeIdentityDocument"],
								RepresentativeName = (string)dr["RepresentativeName"],
								RepresentativePhone = (string)dr["RepresentativePhone"],
								DesignationName = (string)dr["DesignationName"],
								StateName = (string)dr["StateName"],
								MunicipalityName = (string)dr["MunicipalityName"],
								ModeName = (string)dr["ModeName"],
								UnionName = (string)dr["UnionName"],
								Partners = (int)dr["Partners"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"],
								SupervisionSummaryId = (int)dr["SupervisionSummaryId"],
								UserFullName = string.Empty,
								SecurityUserId = 0,
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todas las líneas {ex.Message}", ex);
			}
		}

		// TEMP-EMAIL-UNIQUE: an email can only belong to one representative identity document
		public bool EmailUsedByOtherRepresentative(string representativeEmail, int representativeIdentityDocument)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				SqlCommand cmd = new("SELECT TOP 1 1 FROM PublicTransportGroup WHERE RepresentativeEmail = @RepresentativeEmail AND RepresentativeIdentityDocument <> @RepresentativeIdentityDocument", sqlConnection);
				cmd.Parameters.AddWithValue("@RepresentativeEmail", representativeEmail.Trim().ToLower());
				cmd.Parameters.AddWithValue("@RepresentativeIdentityDocument", representativeIdentityDocument);

				return cmd.ExecuteScalar() != null;
			}
		}

		public string? RegisteredRif(string publicTransportGroupRif)
		{
			PublicTransportGroupViewModel publicTransportGroup = new();
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				SqlCommand cmd = new("SELECT PublicTransportGroupRif FROM PublicTransportGroup WHERE PublicTransportGroupRif = @PublicTransportGroupRif", sqlConnection);
				cmd.Parameters.AddWithValue("@PublicTransportGroupRif", publicTransportGroupRif);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						publicTransportGroup.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
					}
				}

				return publicTransportGroup.PublicTransportGroupRif;
			}
		}

		public PublicTransportGroupViewModel GetByGUIDId(string guidId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					PublicTransportGroupViewModel ptg = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDetail WHERE PublicTransportGroupGUID = @PublicTransportGroupGUID", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupGUID", guidId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.PTGCompleteName = (string)dr["PTGCompleteName"];
							ptg.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							ptg.DesignationName = (string)dr["DesignationName"];
							ptg.RepresentativeName = (string)dr["RepresentativeName"];
							ptg.RepresentativePhone = (string)dr["RepresentativePhone"];
							ptg.Partners = (int)dr["Partners"];
						}
					}

					return ptg;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los transportistas {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllRepresentativesByIdentityDocument(int representativeIdentityDocument)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<PublicTransportGroupViewModel> ptg = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupAndRepresentatives WHERE RepresentativeIdentityDocument = @RepresentativeIdentityDocument", sqlConnection);
					cmd.Parameters.AddWithValue("@RepresentativeIdentityDocument", representativeIdentityDocument);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.Add(new PublicTransportGroupViewModel
							{
								StateName = (string)dr["StateName"],
								MunicipalityName = (string)dr["MunicipalityName"],
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								UnionName = (string)dr["UnionName"],
								ModeName = (string)dr["ModeName"],
								RepresentativeIdentityDocument = (int)dr["RepresentativeIdentityDocument"],
								RepresentativeName = (string)dr["RepresentativeName"],
								RepresentativePhone = (string)dr["RepresentativePhone"],
								RepresentativeEmail = dr["RepresentativeEmail"] == DBNull.Value ? null : (string)dr["RepresentativeEmail"],
							});
						}
					}

					if (ptg != null && ptg.Any())
					{
						return ptg.OrderBy(st => st.StateName).ToList();
					}
					else
					{
						return ptg.ToList();
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todos los representantes {ex.Message}", ex);
			}
		}
	}
}
