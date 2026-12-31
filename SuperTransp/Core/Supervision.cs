using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing;
using Microsoft.Data.SqlClient;
using SuperTransp.Extensions;
using SuperTransp.Models;
using System.Data;
using System.Reflection;
using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Core
{
	public class Supervision : ISupervision
	{
		private readonly IConfiguration _configuration;
		private readonly ISecurity _security;
		private readonly IDriver _driver;

		public Supervision(IConfiguration configuration, ISecurity security, IDriver driver)
		{
			this._configuration = configuration;
			this._security = security;
			this._driver = driver;
		}

		private SqlConnection GetConnection()
		{
			SqlConnection sqlConnection = new(_configuration.GetConnectionString("connectionString"));
			return sqlConnection;
		}

		public int AddOrEdit(SupervisionViewModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						var round = GetActiveSupervisionRoundByStateId(model.StateId);

						SqlCommand cmd = new("SuperTransp_SupervisionAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SupervisionId", model.SupervisionId);
						cmd.Parameters.AddWithValue("@DriverId", model.DriverPublicTransportGroupId);
						cmd.Parameters.AddWithValue("@DriverWithVehicle", model.DriverWithVehicle);
						cmd.Parameters.AddWithValue("@WorkingVehicle", model.WorkingVehicle);
						cmd.Parameters.AddWithValue("@InPerson", model.InPerson);
						cmd.Parameters.AddWithValue("@Plate", model.Plate);
						cmd.Parameters.AddWithValue("@VehicleDataId", model.VehicleDataId);
						cmd.Parameters.AddWithValue("@Passengers", model.Passengers);
						cmd.Parameters.AddWithValue("@RimId", model.RimId);
						cmd.Parameters.AddWithValue("@Wheels", model.Wheels);
						cmd.Parameters.AddWithValue("@MotorOilId", model.MotorOilId);
						cmd.Parameters.AddWithValue("@Liters", model.Liters);
						cmd.Parameters.AddWithValue("@FuelTypeId", model.FuelTypeId);
						cmd.Parameters.AddWithValue("@TankCapacity", model.TankCapacity);
						cmd.Parameters.AddWithValue("@BatteryId", model.BatteryId);
						cmd.Parameters.AddWithValue("@NumberOfBatteries", model.NumberOfBatteries);
						cmd.Parameters.AddWithValue("@BodySerialNumber", (model.BodySerialNumber ?? string.Empty).Trim().ToUpper());
						cmd.Parameters.AddWithValue("@EngineSerialNumber", (model.EngineSerialNumber ?? string.Empty).Trim().ToUpper());
						cmd.Parameters.AddWithValue("@Niv", (model.Niv ?? string.Empty).Trim().ToUpper());
						cmd.Parameters.AddWithValue("@FailureTypeId", model.FailureTypeId);
						cmd.Parameters.AddWithValue("@FingerprintTrouble", model.FingerprintTrouble);
						cmd.Parameters.AddWithValue("@VehicleImageUrl", model.VehicleImageUrl);
						cmd.Parameters.AddWithValue("@Remarks", string.IsNullOrEmpty(model.Remarks) ? string.Empty : model.Remarks.ToUpper().Trim());
						cmd.Parameters.AddWithValue("@SecurityUserId", model.SecurityUserId);
						cmd.Parameters.AddWithValue("@SupervisionStatus", model.SupervisionStatus);
						cmd.Parameters.AddWithValue("@SupervisionRoundId", round.SupervisionRoundId);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDate", round.SupervisionRoundStartDate);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDescription", round.SupervisionRoundStartDescription);

						//Nullable parameters
						var param = cmd.Parameters.Add("@SupervisionRoundEndDate", SqlDbType.SmallDateTime);
						param.Value = round.SupervisionRoundEndDate ?? (object)DBNull.Value;
						param = cmd.Parameters.Add("@SupervisionRoundEndDescription", SqlDbType.VarChar);
						param.Value = round.SupervisionRoundEndDescription ?? (object)DBNull.Value;

						cmd.Parameters.AddWithValue("@SupervisionRoundStatus", round.SupervisionRoundStatus);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						// Add pictures process
						if(model.Pictures != null && model.Pictures.Any())
						{
							DeletePicturesByPTGIdAndPartnerNumber(model.PublicTransportGroupId, model.PartnerNumber);

							cmd = new("SuperTransp_SupervisionPicturesAddOrEdit", sqlConnection)
							{
								CommandType = System.Data.CommandType.StoredProcedure
							};

							foreach (var picture in model.Pictures)
							{
								cmd.Parameters.Clear();

								cmd.Parameters.AddWithValue("@SupervisionPictureId", 0);
								cmd.Parameters.AddWithValue("@PublicTransportGroupId", model.PublicTransportGroupId);
								cmd.Parameters.AddWithValue("@PartnerNumber", model.PartnerNumber);
								cmd.Parameters.AddWithValue("@VehicleImageUrl", picture.VehicleImageUrl);
								cmd.Parameters.AddWithValue("@DriverId", model.DriverPublicTransportGroupId);

								cmd.ExecuteScalar();
							}
						}

						var supervisionData = GetById(result);

						if (supervisionData != null)
						{			
							_security.AddLogbook(model.SupervisionId, false, 
								$" Supervisión ->" +
								$" codigo socio: {supervisionData.DriverId} -" +
								$" nombre: {supervisionData.DriverFullName} -" +
								$" cedula: {supervisionData.DriverIdentityDocument} -" +
								$" organización: {supervisionData.PTGCompleteName} -" +
								$" RIF: {supervisionData.PublicTransportGroupRif} -" +
								$" socio con vehículo: {supervisionData.DriverWithVehicle.ToSpanishYesNo().ToLower()} -" +
								$" vehículo en funcionamiento: {supervisionData.WorkingVehicle.ToSpanishYesNo().ToLower()} -" +
								$" tipo de falla: {supervisionData.FailureTypeName} -" +
								$" socio presente: {supervisionData.InPerson.ToSpanishYesNo().ToLower()} -" +
								$" placa: {supervisionData.Plate} -" +
								$" año vehículo: {supervisionData.Year} -" +
								$" marca vehículo: {supervisionData.Make} -" +
								$" modelo vehículo: {supervisionData.Model} -" +
								$" pasajeros: {supervisionData.Passengers} -" +
								$" litros de combustible: {supervisionData.TankCapacity} -" +
								$" litros de aceite: {supervisionData.Liters} -" +
								$" problemas con la huella: {supervisionData.FingerprintTrouble.ToSpanishYesNo().ToLower()} -" +
								$" observaciones: {supervisionData.Remarks} -" +
								$" cantidad de imagenes vehiculo: {supervisionData.Pictures?.Count()}");
						}
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir o editar la supervisión {ex.Message}", ex);
			}
		}

		public int AddSimple(SupervisionViewModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						var round = GetActiveSupervisionRoundByStateId(model.StateId);

						SqlCommand cmd = new("SuperTransp_SupervisionAddSimple", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SupervisionId", model.SupervisionId);
						cmd.Parameters.AddWithValue("@DriverId", model.DriverPublicTransportGroupId);
						cmd.Parameters.AddWithValue("@DriverWithVehicle", model.DriverWithVehicle);
						cmd.Parameters.AddWithValue("@InPerson", model.InPerson);
						cmd.Parameters.AddWithValue("@SecurityUserId", model.SecurityUserId);
						cmd.Parameters.AddWithValue("@SupervisionRoundId", round.SupervisionRoundId);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDate", round.SupervisionRoundStartDate);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDescription", round.SupervisionRoundStartDescription);

						//Nullable parameters
						var param = cmd.Parameters.Add("@SupervisionRoundEndDate", SqlDbType.SmallDateTime);
						param.Value = round.SupervisionRoundEndDate ?? (object)DBNull.Value;
						param = cmd.Parameters.Add("@SupervisionRoundEndDescription", SqlDbType.VarChar);
						param.Value = round.SupervisionRoundEndDescription ?? (object)DBNull.Value;

						cmd.Parameters.AddWithValue("@SupervisionRoundStatus", round.SupervisionRoundStatus);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						var driver = _driver.GetByDriverPublicTransportGroupId(model.DriverPublicTransportGroupId);

						if(driver != null)
						{
							var ptg = GetDriverPublicTransportGroupByPtgId(model.PublicTransportGroupId);

							var ptgFullName = string.Empty;
							var ptgRif = string.Empty;

							if (ptg != null)
							{
								ptgFullName = ptg.FirstOrDefault().PTGCompleteName;
								ptgRif = ptg.FirstOrDefault().PublicTransportGroupRif;
							}

							_security.AddLogbook(model.SupervisionId, false, 
								$"supervisión de socio sin vehículo," +
								$" código: {model.DriverId} -" +
								$" nombre: {driver.DriverFullName} -" +
								$" cedula: {model.DriverIdentityDocument} -" +
								$" organización: {ptgFullName} -" +
								$" RIF: {ptgRif}");
						}						
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir la supervisión {ex.Message}", ex);
			}
		}

		public int AddOrEditRound(SupervisionRoundModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("SuperTransp_SupervisionRoundAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SupervisionRoundId", model.SupervisionRoundId);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDate", model.SupervisionRoundStartDate);
						cmd.Parameters.AddWithValue("@StateId", model.StateId);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDescription", model.SupervisionRoundStartDescription);
						cmd.Parameters.AddWithValue("@SupervisionRoundEndDate", model.SupervisionRoundEndDate);
						cmd.Parameters.AddWithValue("@SupervisionRoundEndDescription", model.SupervisionRoundEndDescription);
						cmd.Parameters.AddWithValue("@SupervisionRoundStatus", model.SupervisionRoundStatus);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						if(model.SupervisionRoundId == 0)
						{
							_security.AddLogbook(0, false,
								$" apertura vuelta de supervisión," +
								$" mes: {model.SupervisionRoundStartDate.ToString("MMMM").ToUpper()} -" +
								$" año: {model.SupervisionRoundStartDate.ToString("yyyy")} -" +
								$" descripcion: {model.SupervisionRoundStartDescription}");
						}
						else
						{
							_security.AddLogbook(model.SupervisionRoundId, false,
								$" cierrre vuelta de supervisión," +
								$" mes: {model.SupervisionRoundEndDate?.ToString("MMMM").ToUpper()} -" +
								$" año: {model.SupervisionRoundEndDate?.ToString("yyyy")} -" +
								$" descripcion: {model.SupervisionRoundEndDescription}");
						}				
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir la supervisión {ex.Message}", ex);
			}
		}

		public int CloseRound(SupervisionRoundModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("SuperTransp_SupervisionCloseRound", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SupervisionRoundId", model.SupervisionRoundId);
						cmd.Parameters.AddWithValue("@StateId", model.StateId);
						cmd.Parameters.AddWithValue("@SupervisionRoundEndDate", DateTime.Now);
						cmd.Parameters.AddWithValue("@SupervisionRoundEndDescription", model.SupervisionRoundEndDescription);
						cmd.Parameters.AddWithValue("@TotalPTG", model.TotalPTG);
						cmd.Parameters.AddWithValue("@TotalPartners", model.TotalPartners);
						cmd.Parameters.AddWithValue("@TotalSupervisedDrivers", model.TotalSupervisedDrivers);
						cmd.Parameters.AddWithValue("@TotalWorkingVehicles", model.TotalWorkingVehicles);
						cmd.Parameters.AddWithValue("@TotalNotInOperationVehicles", model.TotalNotInOperationVehicles);
						cmd.Parameters.AddWithValue("@TotalPartersWithoutVehicle", model.TotalPartersWithoutVehicle);
						cmd.Parameters.AddWithValue("@TotalAbsentDrivers", model.TotalAbsentDrivers);
						cmd.Parameters.AddWithValue("@TotalShowedUpDrivers", model.TotalShowedUpDrivers);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						_security.AddLogbook(0, false,
							$" cierrre vuelta de supervisión," +
							$" mes: {DateTime.Now.ToString("MMMM").ToUpper()} -" +
							$" año: {DateTime.Now.ToString("yyyy")} -" +
							$" descripcion: {model.SupervisionRoundEndDescription} " +
							$" total organizaciones: {model.TotalPTG}" +
							$" total socios: {model.TotalPTG}" +
							$" total supervisados: {model.TotalSupervisedDrivers}" +
							$" total vehiculos en funcionamiento {model.TotalWorkingVehicles}" +
							$" total vehicuslos inoperativos {model.TotalNotInOperationVehicles}" +
							$" total socios sin vehiculos {model.TotalPartersWithoutVehicle}" +
							$" total socios presentes {model.TotalShowedUpDrivers}" +
							$" total socios ausentes {model.TotalAbsentDrivers}");
						
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir la supervisión {ex.Message}", ex);
			}
		}

		public bool DeletePicturesByPTGIdAndPartnerNumber(int publicTransportGroupId, int partnerNumber)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				SqlCommand cmd = new("DELETE FROM SupervisionPicture WHERE PublicTransportGroupId = @PublicTransportGroupId AND PartnerNumber = @PartnerNumber", sqlConnection);
				cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
				cmd.Parameters.AddWithValue("@PartnerNumber", partnerNumber);

				int rowsAffected = cmd.ExecuteNonQuery();

				return true;				
			}
		}

		public List<PublicTransportGroupViewModel> GetDriverPublicTransportGroupByStateIdAndPTGRif(int stateId, string ptgRif)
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
					//EXISTEN ORGANIZACIONES CON CUPOS VACIOS QUE DEBEN SUPERVISARSE
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE StateId = @StateId AND PublicTransportGroupRif = @PublicTransportGroupRif AND Partners = TotalDrivers", sqlConnection);
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE StateId = @StateId AND PublicTransportGroupRif = @PublicTransportGroupRif", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@PublicTransportGroupRif", ptgRif);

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
								DriverId = (int)dr["DriverId"],
								DriverFullName = (string)dr["DriverFullName"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								PartnerNumber = (int)dr["PartnerNumber"],
								SupervisionStatusName = (string)dr["SupervisionStatusText"],
								SupervisionPostCloseStatusName = (string)dr["PostCloseStatusText"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								SupervisionId = (int)dr["SupervisionId"],
								DriverWithVehicle = (bool)dr["DriverWithVehicle"],
								WorkingVehicle = (bool)dr["WorkingVehicle"],
								InPerson = (bool)dr["InPerson"],
								Plate = (string)dr["Plate"],
								Year = (int)dr["Year"],
								Make = (string)dr["Make"],
								Model = (string)dr["Model"],
								Passengers = (int)dr["Passengers"],
								RimName = (string)dr["RimName"],
								Wheels = (int)dr["Wheels"],
								MotorOilName = (string)dr["MotorOilName"],
								Liters = (int)dr["Liters"],
								FuelTypeName = (string)dr["FuelTypeName"],
								TankCapacity = (int)dr["TankCapacity"],
								BatteryName = (string)dr["BatteryName"],
								NumberOfBatteries = (int)dr["NumberOfBatteries"],
								FailureTypeName = (string)dr["FailureTypeName"],
								Niv = (string)dr["Niv"],
								BodySerialNumber = (string)dr["BodySerialNumber"],
								EngineSerialNumber = (string)dr["EngineSerialNumber"],
								VehicleImageUrl = (string)dr["VehicleImageUrl"],
								FingerprintTrouble = (bool)dr["FingerprintTrouble"],
								Remarks = (string)dr["Remarks"],
								UserFullName = (string)dr["UserFullName"],
								DriverPublicTransportGroupId = (int)dr["DriverPublicTransportGroupId"],
								SupervisionLastRoundDate = dr.IsDBNull(dr.GetOrdinal("SupervisionLastRoundDate")) ? (DateTime?)null : dr.GetDateTime(dr.GetOrdinal("SupervisionLastRoundDate")),
								Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"]),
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

		public List<PublicTransportGroupViewModel> GetDriverPublicTransportGroupByPtgId(int publicTransportGroupId)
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
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE PublicTransportGroupId = @PublicTransportGroupId", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);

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
								DriverId = (int)dr["DriverId"],
								DriverFullName = (string)dr["DriverFullName"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								PartnerNumber = (int)dr["PartnerNumber"],
								SupervisionStatusName = (string)dr["SupervisionStatusText"],
								SupervisionPostCloseStatusName = (string)dr["PostCloseStatusText"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								SupervisionId = (int)dr["SupervisionId"],
								DriverWithVehicle = (bool)dr["DriverWithVehicle"],
								WorkingVehicle = (bool)dr["WorkingVehicle"],
								InPerson = (bool)dr["InPerson"],
								Plate = (string)dr["Plate"],
								Year = (int)dr["Year"],
								Make = (string)dr["Make"],
								Model = (string)dr["Model"],
								Passengers = (int)dr["Passengers"],
								RimName = (string)dr["RimName"],
								Wheels = (int)dr["Wheels"],
								MotorOilName = (string)dr["MotorOilName"],
								Liters = (int)dr["Liters"],
								FuelTypeName = (string)dr["FuelTypeName"],
								TankCapacity = (int)dr["TankCapacity"],
								BatteryName = (string)dr["BatteryName"],
								NumberOfBatteries = (int)dr["NumberOfBatteries"],
								FailureTypeName = (string)dr["FailureTypeName"],
								Niv = (string)dr["Niv"],
								BodySerialNumber = (string)dr["BodySerialNumber"],
								EngineSerialNumber = (string)dr["EngineSerialNumber"],
								VehicleImageUrl = (string)dr["VehicleImageUrl"],
								FingerprintTrouble = (bool)dr["FingerprintTrouble"],
								Remarks = (string)dr["Remarks"],
								UserFullName = (string)dr["UserFullName"],
								SecurityUserId = (int)dr["SecurityUserId"],
								SupervisionLastRoundDate = dr.IsDBNull(dr.GetOrdinal("SupervisionLastRoundDate"))? (DateTime?)null: dr.GetDateTime(dr.GetOrdinal("SupervisionLastRoundDate")),
								Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"])
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener transportistas {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetDriverByDriverIdentityDocument(int driverIdentityDocument)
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
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE DriverIdentityDocument = @DriverIdentityDocument", sqlConnection);
					cmd.Parameters.AddWithValue("@DriverIdentityDocument", driverIdentityDocument);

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
								DriverId = (int)dr["DriverId"],
								DriverFullName = (string)dr["DriverFullName"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								DriverPhone = (string)dr["DriverPhone"],
								SexName = (string)dr["SexName"],
								BirthDate = (DateTime)dr["BirthDate"],
								PartnerNumber = (int)dr["PartnerNumber"],
								SupervisionStatusName = (string)dr["SupervisionStatusText"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								SupervisionId = (int)dr["SupervisionId"],
								DriverWithVehicle = (bool)dr["DriverWithVehicle"],
								WorkingVehicle = (bool)dr["WorkingVehicle"],
								InPerson = (bool)dr["InPerson"],
								Plate = (string)dr["Plate"],
								Year = (int)dr["Year"],
								Make = (string)dr["Make"],
								Model = (string)dr["Model"],
								Passengers = (int)dr["Passengers"],
								RimName = (string)dr["RimName"],
								Wheels = (int)dr["Wheels"],
								MotorOilName = (string)dr["MotorOilName"],
								Liters = (int)dr["Liters"],
								FuelTypeName = (string)dr["FuelTypeName"],
								TankCapacity = (int)dr["TankCapacity"],
								BatteryName = (string)dr["BatteryName"],
								NumberOfBatteries = (int)dr["NumberOfBatteries"],
								FailureTypeName = (string)dr["FailureTypeName"],
								VehicleImageUrl = (string)dr["VehicleImageUrl"],
								FingerprintTrouble = (bool)dr["FingerprintTrouble"],
								Remarks = (string)dr["Remarks"],
								UserFullName = (string)dr["UserFullName"],
								SecurityUserId = (int)dr["SecurityUserId"],	
								DriverPublicTransportGroupId = (int)dr["DriverPublicTransportGroupId"],
								DriverEmail = (string)dr["DriverEmail"],
								DriverSexName = (string)dr["SexName"],
								Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"])
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener transportistas {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetDriverPTGByIdentityDocument(int driverIdentityDocument)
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
					SqlCommand cmd = new("SELECT * FROM SuperTransp_DriverPTGByIdentityDocument WHERE DriverIdentityDocument = @DriverIdentityDocument", sqlConnection);
					cmd.Parameters.AddWithValue("@DriverIdentityDocument", driverIdentityDocument);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							ptg.Add(new PublicTransportGroupViewModel
							{
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								PTGCompleteName = (string)dr["PTGFullName"],
								StateName = (string)dr["StateName"],
								MunicipalityName = (string)dr["MunicipalityName"],
								ModeName = (string)dr["ModeName"],
								UnionName = (string)dr["UnionName"],
								DriverId = (int)dr["DriverId"],
								DriverFullName = (string)dr["DriverFullName"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								DriverPhone = (string)dr["DriverPhone"],
								SexName = (string)dr["SexName"],
								BirthDate = (DateTime)dr["BirthDate"],
								DriverEmail = (string)dr["DriverEmail"],
								DriverSexName = (string)dr["SexName"],
							});
						}
					}

					return ptg.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener transportistas {ex.Message}", ex);
			}
		}

		public SupervisionViewModel GetById(int supervisionId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionViewModel supervision = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE SupervisionId = @SupervisionId", sqlConnection);
					cmd.Parameters.AddWithValue("@SupervisionId", supervisionId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							supervision.PublicTransportGroupId = (int)dr["PublicTransportGroupId"];
							supervision.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							supervision.PTGCompleteName = (string)dr["PTGCompleteName"];
							supervision.ModeId = (int)dr["ModeId"];
							supervision.StateName = (string)dr["StateName"];
							supervision.DriverId = (int)dr["DriverId"];
							supervision.DriverFullName = (string)dr["DriverFullName"];
							supervision.DriverIdentityDocument = (int)dr["DriverIdentityDocument"];
							supervision.PartnerNumber = (int)dr["PartnerNumber"];
							supervision.SupervisionStatusName = (string)dr["SupervisionStatusText"];
							supervision.TotalDrivers = (int)dr["TotalDrivers"];
							supervision.TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"];
							supervision.SupervisionId = (int)dr["SupervisionId"];
							supervision.DriverWithVehicle = (bool)dr["DriverWithVehicle"];
							supervision.WorkingVehicle = (bool)dr["WorkingVehicle"];
							supervision.InPerson = (bool)dr["InPerson"];
							supervision.Plate = (string)dr["Plate"];
							supervision.Year = (int)dr["Year"];
							supervision.Make = (string)dr["Make"];
							supervision.Model = (string)dr["Model"];
							supervision.Passengers = (int)dr["Passengers"];
							supervision.RimName = (string)dr["RimName"];
							supervision.Wheels = (int)dr["Wheels"];
							supervision.MotorOilName = (string)dr["MotorOilName"];
							supervision.Liters = (int)dr["Liters"];
							supervision.FuelTypeName = (string)dr["FuelTypeName"];
							supervision.TankCapacity = (int)dr["TankCapacity"];
							supervision.BatteryName = (string)dr["BatteryName"];
							supervision.NumberOfBatteries = (int)dr["NumberOfBatteries"];
							supervision.Niv = (string)dr["Niv"];
							supervision.EngineSerialNumber = (string)dr["EngineSerialNumber"];
							supervision.BodySerialNumber = (string)dr["BodySerialNumber"];
							supervision.FailureTypeName = (string)dr["FailureTypeName"];
							supervision.VehicleImageUrl = (string)dr["VehicleImageUrl"];
							supervision.FingerprintTrouble = (bool)dr["FingerprintTrouble"];
							supervision.Remarks = (string)dr["Remarks"];
							supervision.SecurityUserId = (int)dr["SecurityUserId"];
							supervision.Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"]);
						}
					}

					return supervision;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los datos de la supervisión {ex.Message}", ex);
			}
		}

		public SupervisionViewModel GetByPublicTransportGroupIdAndDriverPublicTransportGroupIdAndPartnerNumberStateId(int publicTransportGroupId, int driverId, int partnerNumber, int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionViewModel supervision = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE PublicTransportGroupId = @PublicTransportGroupId AND DriverPublicTransportGroupId = @DriverPublicTransportGroupId AND PartnerNumber = @PartnerNumber AND StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
					cmd.Parameters.AddWithValue("@DriverPublicTransportGroupId", driverId);
					cmd.Parameters.AddWithValue("@PartnerNumber", partnerNumber);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							supervision.PublicTransportGroupId = (int)dr["PublicTransportGroupId"];
							supervision.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							supervision.PTGCompleteName = (string)dr["PTGCompleteName"];
							supervision.PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"];
							supervision.ModeId = (int)dr["ModeId"];
							supervision.StateName = (string)dr["StateName"];
							supervision.ModeName = (string)dr["ModeName"];
							supervision.DriverId = (int)dr["DriverId"];
							supervision.DriverFullName = (string)dr["DriverFullName"];
							supervision.DriverIdentityDocument = (int)dr["DriverIdentityDocument"];
							supervision.DriverPhone = (string)dr["DriverPhone"];
							supervision.SexName = (string)dr["SexName"];
							supervision.Birthdate = (DateTime)dr["Birthdate"];
							supervision.PartnerNumber = (int)dr["PartnerNumber"];
							supervision.SupervisionStatusName = (string)dr["SupervisionStatusText"];
							supervision.TotalDrivers = (int)dr["TotalDrivers"];
							supervision.TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"];
							supervision.SupervisionId = (int)dr["SupervisionId"];
							supervision.DriverWithVehicle = (bool)dr["DriverWithVehicle"];
							supervision.WorkingVehicle = (bool)dr["WorkingVehicle"];
							supervision.InPerson = (bool)dr["InPerson"];
							supervision.Plate = (string)dr["Plate"];
							supervision.Year = (int)dr["Year"];
							supervision.Make = (string)dr["Make"];
							supervision.Model = (string)dr["Model"];
							supervision.Passengers = (int)dr["Passengers"];
							supervision.RimName = (string)dr["RimName"];
							supervision.RimId = (int)dr["RimId"];
							supervision.Wheels = (int)dr["Wheels"];
							supervision.MotorOilName = (string)dr["MotorOilName"];
							supervision.MotorOilId = (int)dr["MotorOilId"];
							supervision.Liters = (int)dr["Liters"];
							supervision.FuelTypeName = (string)dr["FuelTypeName"];
							supervision.FuelTypeId = (int)dr["FuelTypeId"];
							supervision.TankCapacity = (int)dr["TankCapacity"];
							supervision.BatteryName = (string)dr["BatteryName"];
							supervision.BatteryId = (int)dr["BatteryId"];
							supervision.NumberOfBatteries = (int)dr["NumberOfBatteries"];
							supervision.Niv = (string)dr["Niv"];
							supervision.EngineSerialNumber = (string)dr["EngineSerialNumber"];
							supervision.BodySerialNumber = (string)dr["BodySerialNumber"];
							supervision.FailureTypeName = (string)dr["FailureTypeName"];
							supervision.FailureTypeId = (int)dr["FailureTypeId"];
							supervision.VehicleImageUrl = (string)dr["VehicleImageUrl"];
							supervision.FingerprintTrouble = (bool)dr["FingerprintTrouble"];
							supervision.Remarks = (string)dr["Remarks"];							
							supervision.VehicleDataId = (int)dr["VehicleDataId"];
							supervision.SupervisionStatus = (bool)dr["SupervisionStatus"];
							supervision.SupervisionDateAdded = (DateTime)dr["SupervisionDateAdded"];
							supervision.DriverPublicTransportGroupId = (int)dr["DriverPublicTransportGroupId"];
							supervision.Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId(publicTransportGroupId, (int)dr["DriverPublicTransportGroupId"]);
						}
					}

					return supervision;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los datos del transportista y el vehiculo {ex.Message}", ex);
			}
		}


		public SupervisionViewModel GetByPublicTransportGroupIdAndDriverIdAndPartnerNumberStateId(int publicTransportGroupId, int driverId, int partnerNumber, int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionViewModel supervision = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE PublicTransportGroupId = @PublicTransportGroupId AND DriverId = @DriverId AND PartnerNumber = @PartnerNumber AND StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
					cmd.Parameters.AddWithValue("@DriverId", driverId);
					cmd.Parameters.AddWithValue("@PartnerNumber", partnerNumber);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							supervision.PublicTransportGroupId = (int)dr["PublicTransportGroupId"];
							supervision.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							supervision.PTGCompleteName = (string)dr["PTGCompleteName"];
							supervision.PublicTransportGroupGUID = (string)dr["PublicTransportGroupGUID"];
							supervision.ModeId = (int)dr["ModeId"];
							supervision.StateName = (string)dr["StateName"];
							supervision.ModeName = (string)dr["ModeName"];
							supervision.DriverId = (int)dr["DriverId"];
							supervision.DriverFullName = (string)dr["DriverFullName"];
							supervision.DriverIdentityDocument = (int)dr["DriverIdentityDocument"];
							supervision.DriverPhone = (string)dr["DriverPhone"];
							supervision.SexName = (string)dr["SexName"];
							supervision.Birthdate = (DateTime)dr["Birthdate"];
							supervision.PartnerNumber = (int)dr["PartnerNumber"];
							supervision.SupervisionStatusName = (string)dr["SupervisionStatusText"];
							supervision.TotalDrivers = (int)dr["TotalDrivers"];
							supervision.TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"];
							supervision.SupervisionId = (int)dr["SupervisionId"];
							supervision.DriverWithVehicle = (bool)dr["DriverWithVehicle"];
							supervision.WorkingVehicle = (bool)dr["WorkingVehicle"];
							supervision.InPerson = (bool)dr["InPerson"];
							supervision.Plate = (string)dr["Plate"];
							supervision.Year = (int)dr["Year"];
							supervision.Make = (string)dr["Make"];
							supervision.Model = (string)dr["Model"];
							supervision.Passengers = (int)dr["Passengers"];
							supervision.RimName = (string)dr["RimName"];
							supervision.RimId = (int)dr["RimId"];
							supervision.Wheels = (int)dr["Wheels"];
							supervision.MotorOilName = (string)dr["MotorOilName"];
							supervision.MotorOilId = (int)dr["MotorOilId"];
							supervision.Liters = (int)dr["Liters"];
							supervision.FuelTypeName = (string)dr["FuelTypeName"];
							supervision.FuelTypeId = (int)dr["FuelTypeId"];
							supervision.TankCapacity = (int)dr["TankCapacity"];
							supervision.BatteryName = (string)dr["BatteryName"];
							supervision.BatteryId = (int)dr["BatteryId"];
							supervision.NumberOfBatteries = (int)dr["NumberOfBatteries"];
							supervision.Niv = (string)dr["Niv"];
							supervision.EngineSerialNumber = (string)dr["EngineSerialNumber"];
							supervision.BodySerialNumber = (string)dr["BodySerialNumber"];
							supervision.FailureTypeName = (string)dr["FailureTypeName"];
							supervision.FailureTypeId = (int)dr["FailureTypeId"];
							supervision.VehicleImageUrl = (string)dr["VehicleImageUrl"];
							supervision.FingerprintTrouble = (bool)dr["FingerprintTrouble"];
							supervision.Remarks = (string)dr["Remarks"];
							supervision.VehicleDataId = (int)dr["VehicleDataId"];
							supervision.SupervisionStatus = (bool)dr["SupervisionStatus"];
							supervision.SupervisionDateAdded = (DateTime)dr["SupervisionDateAdded"];
							supervision.DriverPublicTransportGroupId = (int)dr["DriverPublicTransportGroupId"];
							supervision.Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId(publicTransportGroupId, (int)dr["DriverPublicTransportGroupId"]);
						}
					}

					return supervision;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los datos del transportista y el vehiculo {ex.Message}", ex);
			}
		}

		public SupervisionViewModel GetByPublicTransportGroupGUIDAndPartnerNumber(string publicTransportGroupGUID, int partnerNumber)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionViewModel supervision = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE PublicTransportGroupGUID = @PublicTransportGroupGUID AND PartnerNumber = @PartnerNumber", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupGUID", publicTransportGroupGUID);
					cmd.Parameters.AddWithValue("@PartnerNumber", partnerNumber);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							supervision.PublicTransportGroupId = (int)dr["PublicTransportGroupId"];
							supervision.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							supervision.PTGCompleteName = (string)dr["PTGCompleteName"];
							supervision.ModeId = (int)dr["ModeId"];
							supervision.StateName = (string)dr["StateName"];
							supervision.ModeName = (string)dr["ModeName"];
							supervision.DriverId = (int)dr["DriverId"];
							supervision.DriverFullName = (string)dr["DriverFullName"];
							supervision.DriverIdentityDocument = (int)dr["DriverIdentityDocument"];
							supervision.PartnerNumber = (int)dr["PartnerNumber"];
							supervision.SupervisionStatusName = (string)dr["SupervisionStatusText"];
							supervision.TotalDrivers = (int)dr["TotalDrivers"];
							supervision.TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"];
							supervision.SupervisionId = (int)dr["SupervisionId"];
							supervision.DriverWithVehicle = (bool)dr["DriverWithVehicle"];
							supervision.WorkingVehicle = (bool)dr["WorkingVehicle"];
							supervision.InPerson = (bool)dr["InPerson"];
							supervision.Plate = (string)dr["Plate"];
							supervision.Year = (int)dr["Year"];
							supervision.Make = (string)dr["Make"];
							supervision.Model = (string)dr["Model"];
							supervision.Passengers = (int)dr["Passengers"];
							supervision.RimName = (string)dr["RimName"];
							supervision.RimId = (int)dr["RimId"];
							supervision.Wheels = (int)dr["Wheels"];
							supervision.MotorOilName = (string)dr["MotorOilName"];
							supervision.MotorOilId = (int)dr["MotorOilId"];
							supervision.Liters = (int)dr["Liters"];
							supervision.FuelTypeName = (string)dr["FuelTypeName"];
							supervision.FuelTypeId = (int)dr["FuelTypeId"];
							supervision.TankCapacity = (int)dr["TankCapacity"];
							supervision.BatteryName = (string)dr["BatteryName"];
							supervision.BatteryId = (int)dr["BatteryId"];
							supervision.NumberOfBatteries = (int)dr["NumberOfBatteries"];
							supervision.Niv = (string)dr["Niv"];
							supervision.EngineSerialNumber = (string)dr["EngineSerialNumber"];
							supervision.BodySerialNumber = (string)dr["BodySerialNumber"];
							supervision.FailureTypeName = (string)dr["FailureTypeName"];
							supervision.FailureTypeId = (int)dr["FailureTypeId"];
							supervision.VehicleImageUrl = (string)dr["VehicleImageUrl"];
							supervision.FingerprintTrouble = (bool)dr["FingerprintTrouble"];
							supervision.Remarks = (string)dr["Remarks"];
							supervision.VehicleDataId = (int)dr["VehicleDataId"];
							supervision.SupervisionStatus = (bool)dr["SupervisionStatus"];
							supervision.SupervisionDateAdded = (DateTime)dr["SupervisionDateAdded"];
							supervision.Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"]);
						}
					}

					return supervision;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los datos del transportista y el vehiculo {ex.Message}", ex);
			}
		}

		public List<PublicTransportGroupViewModel> GetAllDriverPublicTransportGroup(string ptgRif)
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
					//SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE PublicTransportGroupRif = @PublicTransportGroupRif AND Partners = TotalDrivers", sqlConnection);
					SqlCommand cmd = new("SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail WHERE PublicTransportGroupRif = @PublicTransportGroupRif ORDER BY StateName, PTGCompleteName, PartnerNumber", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupRif", ptgRif);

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
								DriverId = (int)dr["DriverId"],
								DriverFullName = (string)dr["DriverFullName"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								PartnerNumber = (int)dr["PartnerNumber"],
								SupervisionStatusName = (string)dr["SupervisionStatusText"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								SupervisionId = (int)dr["SupervisionId"],
								DriverWithVehicle = (bool)dr["DriverWithVehicle"],
								WorkingVehicle = (bool)dr["WorkingVehicle"],
								InPerson = (bool)dr["InPerson"],
								Plate = (string)dr["Plate"],
								Year = (int)dr["Year"],
								Make = (string)dr["Make"],
								Model = (string)dr["Model"],
								Passengers = (int)dr["Passengers"],
								RimName = (string)dr["RimName"],
								Wheels = (int)dr["Wheels"],
								MotorOilName = (string)dr["MotorOilName"],
								Liters = (int)dr["Liters"],
								FuelTypeName = (string)dr["FuelTypeName"],
								TankCapacity = (int)dr["TankCapacity"],
								BatteryName = (string)dr["BatteryName"],
								NumberOfBatteries = (int)dr["NumberOfBatteries"],
								FailureTypeName = (string)dr["FailureTypeName"],
								Niv = (string)dr["Niv"],
								BodySerialNumber = (string)dr["BodySerialNumber"],
								EngineSerialNumber = (string)dr["EngineSerialNumber"],
								VehicleImageUrl = (string)dr["VehicleImageUrl"],
								FingerprintTrouble = (bool)dr["FingerprintTrouble"],
								Remarks = (string)dr["Remarks"],
								UserFullName = (string)dr["UserFullName"],
								SecurityUserId = (int)dr["SecurityUserId"],
								DriverPublicTransportGroupId = (int)dr["DriverPublicTransportGroupId"],
								SupervisionLastRoundDate = dr.IsDBNull(dr.GetOrdinal("SupervisionLastRoundDate")) ? (DateTime?)null : dr.GetDateTime(dr.GetOrdinal("SupervisionLastRoundDate")),
								Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"]),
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

		public SupervisionPictures? GetPictureById(int supervisionPictureId)
		{
			using SqlConnection sqlConnection = GetConnection();

			if (sqlConnection.State == ConnectionState.Closed)
			{
				sqlConnection.Open();
			}

			using SqlCommand cmd = new("SELECT * FROM SupervisionPicture WHERE SupervisionPictureId = @SupervisionPictureId", sqlConnection);
			cmd.Parameters.AddWithValue("@SupervisionPictureId", supervisionPictureId);

			using SqlDataReader dr = cmd.ExecuteReader();

			if (!dr.Read()) return null;

			return new SupervisionPictures
			{
				SupervisionPictureId = (int)dr["SupervisionPictureId"],
				PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
				PartnerNumber = (int)dr["PartnerNumber"],
				DriverId = (int)dr["DriverId"],
				VehicleImageUrl = dr["VehicleImageUrl"] as string ?? string.Empty,
				SupervisionPictureDateAdded = (DateTime)dr["SupervisionPictureDateAdded"],
			};
		}

		public bool DeletePictureById(int supervisionPictureId)
		{
			using SqlConnection sqlConnection = GetConnection();

			if (sqlConnection.State == ConnectionState.Closed)
			{
				sqlConnection.Open();
			}

			using SqlCommand cmd = new("DELETE FROM SupervisionPicture WHERE SupervisionPictureId = @SupervisionPictureId", sqlConnection);
			cmd.Parameters.AddWithValue("@SupervisionPictureId", supervisionPictureId);

			return cmd.ExecuteNonQuery() > 0;
		}

		public List<SupervisionPictures> GetPicturesByPTGIdAndDriverPublicTransportGroupId(int publicTransportGroupId, int driverPublicTransportGroupId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionPictures> pictures = new();
					SqlCommand cmd = new("SELECT * FROM SupervisionPicture WHERE PublicTransportGroupId = @PublicTransportGroupId AND DriverId = @DriverId ORDER BY SupervisionPictureId", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);
					cmd.Parameters.AddWithValue("@DriverId", driverPublicTransportGroupId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							pictures.Add(new SupervisionPictures
							{
								SupervisionPictureId = (int)dr["SupervisionPictureId"],
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PartnerNumber = (int)dr["PartnerNumber"],
								DriverId = (int)dr["DriverId"],
								VehicleImageUrl = (string)dr["VehicleImageUrl"],
								
								SupervisionPictureDateAdded = (DateTime)dr["SupervisionPictureDateAdded"],
							});
						}
					}

					return pictures.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener las imagenes de los vehiculos {ex.Message}", ex);
			}
		}


		public List<PublicTransportGroupViewModel> GetSupervisionPlate(string plate, int stateId)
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
					string whereCondition = stateId == 0 ? " WHERE Plate = @Plate" : " WHERE Plate = @Plate AND StateId = @StateId";
					SqlCommand cmd = new($"SELECT * FROM SuperTransp_PublicTransportGroupDriverDetail {whereCondition} ORDER BY StateName, PTGCompleteName, PartnerNumber", sqlConnection);
					cmd.Parameters.AddWithValue("@Plate", plate);

					if(stateId != 0)
					{
						cmd.Parameters.AddWithValue("@StateId", stateId);
					}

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
								DriverId = (int)dr["DriverId"],
								DriverFullName = (string)dr["DriverFullName"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								PartnerNumber = (int)dr["PartnerNumber"],
								SupervisionStatusName = (string)dr["SupervisionStatusText"],
								TotalDrivers = (int)dr["TotalDrivers"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								SupervisionId = (int)dr["SupervisionId"],
								DriverWithVehicle = (bool)dr["DriverWithVehicle"],
								WorkingVehicle = (bool)dr["WorkingVehicle"],
								InPerson = (bool)dr["InPerson"],
								Plate = (string)dr["Plate"],
								Year = (int)dr["Year"],
								Make = (string)dr["Make"],
								Model = (string)dr["Model"],
								Passengers = (int)dr["Passengers"],
								RimName = (string)dr["RimName"],
								Wheels = (int)dr["Wheels"],
								MotorOilName = (string)dr["MotorOilName"],
								Liters = (int)dr["Liters"],
								FuelTypeName = (string)dr["FuelTypeName"],
								TankCapacity = (int)dr["TankCapacity"],
								BatteryName = (string)dr["BatteryName"],
								NumberOfBatteries = (int)dr["NumberOfBatteries"],
								FailureTypeName = (string)dr["FailureTypeName"],
								Niv = dr["Niv"] as string,
								BodySerialNumber = dr["BodySerialNumber"] as string,
								EngineSerialNumber = dr["EngineSerialNumber"] as string,
								VehicleImageUrl = (string)dr["VehicleImageUrl"],
								FingerprintTrouble = (bool)dr["FingerprintTrouble"],
								Remarks = (string)dr["Remarks"],
								UserFullName = (string)dr["UserFullName"],
								SecurityUserId = (int)dr["SecurityUserId"],
								DriverPublicTransportGroupId = (int)dr["DriverPublicTransportGroupId"],
								SupervisionLastRoundDate = dr.IsDBNull(dr.GetOrdinal("SupervisionLastRoundDate")) ? (DateTime?)null : dr.GetDateTime(dr.GetOrdinal("SupervisionLastRoundDate")),
								Pictures = GetPicturesByPTGIdAndDriverPublicTransportGroupId((int)dr["PublicTransportGroupId"], (int)dr["DriverPublicTransportGroupId"]),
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

		public List<PublicTransportGroupViewModel> RegisteredVehicleIdentifiers(string niv, string bodySerial, string engineSerial)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<PublicTransportGroupViewModel> existing = new();

				if (string.IsNullOrEmpty(niv) && string.IsNullOrEmpty(bodySerial) && string.IsNullOrEmpty(engineSerial))
				{
					return existing;
				}

				// An empty parameter means "that identifier is not checked"
				SqlCommand cmd = new(@"SELECT DriverId, DriverIdentityDocument, DriverFullName, PartnerNumber, PublicTransportGroupRif, PTGCompleteName, StateName,
						Plate, Niv, BodySerialNumber, EngineSerialNumber
					FROM SuperTransp_PublicTransportGroupDriverDetail
					WHERE SupervisionId > 0 AND DriverWithVehicle = 1
						AND ((@Niv <> '' AND ModeId IN (1, 2, 5, 6) AND UPPER(LTRIM(RTRIM(Niv))) = @Niv)
						  OR (@BodySerialNumber <> '' AND UPPER(LTRIM(RTRIM(BodySerialNumber))) = @BodySerialNumber)
						  OR (@EngineSerialNumber <> '' AND UPPER(LTRIM(RTRIM(EngineSerialNumber))) = @EngineSerialNumber))", sqlConnection);
				cmd.Parameters.AddWithValue("@Niv", niv ?? string.Empty);
				cmd.Parameters.AddWithValue("@BodySerialNumber", bodySerial ?? string.Empty);
				cmd.Parameters.AddWithValue("@EngineSerialNumber", engineSerial ?? string.Empty);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						existing.Add(new PublicTransportGroupViewModel
						{
							DriverId = (int)dr["DriverId"],
							DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
							DriverFullName = (string)dr["DriverFullName"],
							PartnerNumber = (int)dr["PartnerNumber"],
							PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
							PTGCompleteName = (string)dr["PTGCompleteName"],
							StateName = (string)dr["StateName"],
							Plate = (string)dr["Plate"],
							Niv = (string)dr["Niv"],
							BodySerialNumber = (string)dr["BodySerialNumber"],
							EngineSerialNumber = (string)dr["EngineSerialNumber"],
						});
					}
				}

				return existing;
			}
		}

		public List<PublicTransportGroupViewModel> RegisteredPlate(string plate)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<PublicTransportGroupViewModel> existingPlate = new();

				if(!string.IsNullOrEmpty(plate))
				{
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionVehiclePlate WHERE Plate = @Plate", sqlConnection);

					cmd.Parameters.AddWithValue("@Plate", plate);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							existingPlate.Add(new PublicTransportGroupViewModel
							{
								Plate = (string)dr["Plate"],
								DriverId = (int)dr["DriverId"],
								DriverIdentityDocument = (int)dr["DriverIdentityDocument"],
								DriverFullName = (string)dr["DriverFullName"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								StateName = (string)dr["StateName"],
							});
						}
					}
				}

				return existingPlate.ToList();
			}
		}

		public int AddOrEditSummary(SupervisionSummaryViewModel model)
		{
			int summaryId = 0;
			int result = 0;

			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						var round = GetActiveSupervisionRoundByStateId(model.StateId);

						SqlCommand cmd = new("SuperTransp_SupervisionSummaryAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SupervisionSummaryId", model.SupervisionSummaryId);
						cmd.Parameters.AddWithValue("@SupervisionDate", model.SupervisionDate);
						cmd.Parameters.AddWithValue("@PublicTransportGroupId", model.PublicTransportGroupId);
						cmd.Parameters.AddWithValue("@SupervisionAddress", model.SupervisionAddress);
						cmd.Parameters.AddWithValue("@SupervisionSummaryRemarks", model.SupervisionSummaryRemarks);
						cmd.Parameters.AddWithValue("@SupervisionStatusId", model.SupervisionStatusId);
						cmd.Parameters.AddWithValue("@SecurityUserId", model.SecurityUserId);
						cmd.Parameters.AddWithValue("@SupervisionRoundId", round.SupervisionRoundId);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDate", round.SupervisionRoundStartDate);
						cmd.Parameters.AddWithValue("@SupervisionRoundStartDescription", round.SupervisionRoundStartDescription);

						//Nullable parameters
						var param = cmd.Parameters.Add("@SupervisionRoundEndDate", SqlDbType.SmallDateTime);
						param.Value = round.SupervisionRoundEndDate ?? (object)DBNull.Value;
						param = cmd.Parameters.Add("@SupervisionRoundEndDescription", SqlDbType.VarChar);
						param.Value = round.SupervisionRoundEndDescription ?? (object)DBNull.Value;

						cmd.Parameters.AddWithValue("@SupervisionRoundStatus", round.SupervisionRoundStatus);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						summaryId = model.SupervisionSummaryId == 0 ? result : model.SupervisionSummaryId;

						// Add pictures process
						if(model.SupervisionSummaryId == 0)
						{
							cmd = new("SuperTransp_SupervisionSummaryPicturesDelete", sqlConnection)
							{
								CommandType = System.Data.CommandType.StoredProcedure
							};

							cmd.Parameters.AddWithValue("@SupervisionSummaryId", summaryId);

							cmd.ExecuteNonQuery();

							cmd = new("SuperTransp_SupervisionSummaryPicturesAddOrEdit", sqlConnection)
							{
								CommandType = System.Data.CommandType.StoredProcedure
							};

							foreach (var picture in model.Pictures)
							{
								cmd.Parameters.Clear();

								cmd.Parameters.AddWithValue("@SupervisionSummaryPictureId", picture.SupervisionSummaryPictureId);
								cmd.Parameters.AddWithValue("@SupervisionSummaryId", summaryId);
								cmd.Parameters.AddWithValue("@SupervisionSummaryPictureUrl", picture.SupervisionSummaryPictureUrl);

								cmd.ExecuteScalar();
							}
						}

						// The list has one row per driver: it is empty when the organization has none
						var ptg = GetDriverPublicTransportGroupByPtgId(model.PublicTransportGroupId)?.FirstOrDefault();

						var ptgFullName = ptg?.PTGCompleteName ?? model.PTGCompleteName;
						var ptgRif = ptg?.PublicTransportGroupRif ?? model.PublicTransportGroupRif;
						var files = 0;

						if(model.Pictures != null && model.Pictures.Any())
						{
							files = model.Pictures.Count;
						}						

						_security.AddLogbook(model.SupervisionSummaryId, false, $"resumen de supervisión organización {ptgFullName} RIF {ptgRif} " +
							$" fecha {model.SupervisionDate.ToShortDateString()} dirección {model.SupervisionAddress} observaciones {model.SupervisionSummaryRemarks} cantidad de fotos o archivos {files}");
					}				
				}

				return summaryId;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir o editar el resumen de la supervisión {ex.Message}", ex);
			}
		}

		public List<SupervisionSummaryViewModel> GetSupervisionSummaryByStateId(int stateId, int supervisionRoundId = 0)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionSummaryViewModel> summary = new();
					string sql = string.Empty;

					if(supervisionRoundId == 0)
					{
						sql = "SELECT * FROM SuperTransp_SupervisionSummaryDetail WHERE StateId = @StateId ORDER BY SupervisionSummaryId";
					}
					else
					{
						sql = "SELECT * FROM SuperTransp_SupervisionSummaryDetailClosed WHERE StateId = @StateId AND SupervisionRoundId = @SupervisionRoundId ORDER BY SupervisionSummaryId";
					}

					SqlCommand cmd = new($"{sql}", sqlConnection);

					if (supervisionRoundId == 0)
					{
						cmd.Parameters.AddWithValue("@StateId", stateId);
					}
					else
					{
						cmd.Parameters.AddWithValue("@StateId", stateId);
						cmd.Parameters.AddWithValue("@SupervisionRoundId", supervisionRoundId);
					}

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							summary.Add(new SupervisionSummaryViewModel
							{
								SupervisionSummaryId = (int)dr["SupervisionSummaryId"],
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								SupervisionDate = (DateTime)dr["SupervisionDate"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								StateId = (int)dr["StateId"],
								StateName = (string)dr["StateName"],
								ModeName = (string)dr["ModeName"],				
								SupervisionAddress = (string)dr["SupervisionAddress"],
								SupervisionSummaryRemarks = (string)dr["SupervisionSummaryRemarks"],
								UserFullName = (string)dr["UserFullName"],
								SecurityUserId = (int)dr["SecurityUserId"],
							});
						}
					}

					return summary.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los resumenes de supervision por estado {ex.Message}", ex);
			}
		}

		public SupervisionSummaryViewModel GetSupervisionSummaryById(int supervisionSummaryId, bool isClosed = false)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionSummaryViewModel summary = new();
					List<SupervisionSummaryPictures> images = new List<SupervisionSummaryPictures>();

					var viewName = isClosed ? "SuperTransp_SupervisionSummaryDetailClosed" : "SuperTransp_SupervisionSummaryDetail";
					SqlCommand cmd = new($"SELECT * FROM {viewName} WHERE SupervisionSummaryId = @SupervisionSummaryId", sqlConnection);
					cmd.Parameters.AddWithValue("@SupervisionSummaryId", supervisionSummaryId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{ 
							summary.SupervisionSummaryId = (int)dr["SupervisionSummaryId"];
							summary.PublicTransportGroupId = (int)dr["PublicTransportGroupId"];
							summary.PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"];
							summary.SupervisionDate = (DateTime)dr["SupervisionDate"];
							summary.PTGCompleteName = (string)dr["PTGCompleteName"];
							summary.StateId = (int)dr["StateId"];
							summary.StateName = (string)dr["StateName"];
							summary.ModeName = (string)dr["ModeName"];
							summary.SupervisionAddress = (string)dr["SupervisionAddress"];
							summary.SupervisionSummaryRemarks = (string)dr["SupervisionSummaryRemarks"];
							summary.UserFullName = (string)dr["UserFullName"];
						}
					}

					if(summary != null)
					{
						cmd = new("SELECT * FROM SupervisionSummaryPicture WHERE SupervisionSummaryId = @SupervisionSummaryId", sqlConnection);
						cmd.Parameters.AddWithValue("@SupervisionSummaryId", supervisionSummaryId);

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							while (dr.Read())
							{
								SupervisionSummaryPictures picture = new SupervisionSummaryPictures
								{
									SupervisionSummaryPictureId = (int)dr["SupervisionSummaryPictureId"],
									SupervisionSummaryPictureUrl = dr["SupervisionSummaryPictureUrl"] as string ?? "",
									SupervisionSummaryId = (int)dr["SupervisionSummaryId"]
								};

								images.Add(picture);
							}		
						}

						if (images.Any())
						{
							summary.Pictures = images;
						}
						else
						{
							SupervisionSummaryPictures picture = new SupervisionSummaryPictures
							{
								SupervisionSummaryPictureId = 0,
								SupervisionSummaryPictureUrl = string.Empty,
								SupervisionSummaryId = 0
							};

							images.Add(picture);

							summary.Pictures = images;
						}
					}

					return summary;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los transportistas {ex.Message}", ex);
			}
		}

		public bool IsSupervisionSummaryDoneByPtgId(int publicTransportGroupId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionSummaryDetail WHERE PublicTransportGroupId = @PublicTransportGroupId", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupId", publicTransportGroupId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						return dr.HasRows;
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los transportistas {ex.Message}", ex);
			}
		}

		public int IsSupervisionSummaryDoneByRIF(string publicTransportGroupRif)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionSummaryDetail WHERE PublicTransportGroupRif = @PublicTransportGroupRif", sqlConnection);
					cmd.Parameters.AddWithValue("@PublicTransportGroupRif", publicTransportGroupRif);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							return (int)dr["SupervisionSummaryId"];
						}
					}

					return 0;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los transportistas {ex.Message}", ex);
			}
		}

		public List<SupervisionSummaryViewModel> GetAllSupervisionSummary(int stateId = 0, int supervisionRoundId = 0)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionSummaryViewModel> summary = new();

					string sql = string.Empty;

					if (supervisionRoundId == 0)
					{
						sql = "SELECT * FROM SuperTransp_SupervisionSummaryDetail ORDER BY SupervisionSummaryId";
					}
					else
					{
						sql = "SELECT * FROM SuperTransp_SupervisionSummaryDetailClosed WHERE StateId = @StateId AND SupervisionRoundId = @SupervisionRoundId ORDER BY SupervisionSummaryId";
					}

					SqlCommand cmd = new($"{sql}", sqlConnection);

					if (supervisionRoundId > 0)
					{
						cmd.Parameters.AddWithValue("@StateId", stateId);
						cmd.Parameters.AddWithValue("@SupervisionRoundId", supervisionRoundId);
					}

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							summary.Add(new SupervisionSummaryViewModel
							{
								SupervisionSummaryId = (int)dr["SupervisionSummaryId"],
								PublicTransportGroupId = (int)dr["PublicTransportGroupId"],
								PublicTransportGroupRif = (string)dr["PublicTransportGroupRif"],
								SupervisionDate = (DateTime)dr["SupervisionDate"],
								PTGCompleteName = (string)dr["PTGCompleteName"],
								StateId = (int)dr["StateId"],
								StateName = (string)dr["StateName"],
								ModeName = (string)dr["ModeName"],
								SupervisionAddress = (string)dr["SupervisionAddress"],
								SupervisionSummaryRemarks = (string)dr["SupervisionSummaryRemarks"],
								UserFullName = (string)dr["UserFullName"],
							});
						}
					}

					return summary.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener todos los resumenes de supervision {ex.Message}", ex);
			}
		}

		public bool DeleteSupervisionSummaryById(int supervisionSummaryId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					var supervision = GetSupervisionSummaryById(supervisionSummaryId);

					SqlCommand cmd = new("DELETE FROM SupervisionSummary WHERE SupervisionSummaryId = @SupervisionSummaryId", sqlConnection);
					cmd.Parameters.AddWithValue("@SupervisionSummaryId", supervisionSummaryId);

					int rowsAffected = cmd.ExecuteNonQuery();

					if (rowsAffected > 0)
					{
						if (supervision != null)
						{
							_security.AddLogbook(supervision.SupervisionSummaryId, true,
								$" Resumen de Supervision " +
								$" Fecha {supervision.SupervisionDate.ToString("dd/MM/yyyy")}" +
								$" organizacion {supervision.PTGCompleteName}" +
								$" RIF {supervision.PublicTransportGroupRif}" +
								$" direccion {supervision.SupervisionAddress.ToUpper().Trim()}" +
								$" observaciones {supervision.SupervisionSummaryRemarks}");
						}
					}

					return true;
				}
			}
			catch (Exception ex)			
			{
				throw new Exception($"Error al eliminar resumen de supervision {ex.Message}", ex);
			}
		}

		public SupervisionRoundModel GetActiveSupervisionRoundByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionRoundModel round = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionRoundDetail WHERE StateId = @StateId AND SupervisionRoundStatus = 1", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							round.SupervisionRoundId = (int)dr["SupervisionRoundId"];
							round.StateId = (int)dr["StateId"];
							round.SupervisionRoundStartDate = (DateTime)dr["SupervisionRoundStartDate"];
							round.SupervisionRoundStartDescription = (string)dr["SupervisionRoundStartDescription"];
							round.SupervisionRoundStatus = (bool)dr["SupervisionRoundStatus"];
						}
					}

					return round;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener vuelta de supervision {ex.Message}", ex);
			}
		}

		public List<SupervisionRoundModel> GetClosedRoundsByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionRoundModel> round = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionRoundDetailClosed WHERE StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							round.Add(new SupervisionRoundModel
							{
								SupervisionRoundId = (int)dr["SupervisionRoundId"],
								StateId = (int)dr["StateId"],
								SupervisionRoundStartDate = (DateTime)dr["SupervisionRoundStartDate"],
								SupervisionRoundStartDescription = (string)dr["SupervisionRoundStartDescription"],
								SupervisionRoundStatus = (bool)dr["SupervisionRoundStatus"],
								SupervisionRoundEndDate = (DateTime)dr["SupervisionRoundEndDate"],
								SupervisionRoundEndDescription = (string)dr["SupervisionRoundEndDescription"],
								TotalPTG = (int)dr["TotalPTG"],
								TotalPartners = (int)dr["TotalPartners"],
								TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"],
								TotalWorkingVehicles = (int)dr["TotalWorkingVehicles"],
								TotalNotInOperationVehicles = (int)dr["TotalNotInOperationVehicles"],
								TotalPartersWithoutVehicle = (int)dr["TotalPartersWithoutVehicle"],
								TotalAbsentDrivers = (int)dr["TotalAbsentDrivers"],
								OpenRoundDate = (string)dr["OpenRoundDate"],
								CloseRoundDate = (string)dr["CloseRoundDate"],
							});
						}
					}

					return round;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener vuelta de supervision {ex.Message}", ex);
			}
		}

		public List<SupervisionRoundModel> GetSupervisionRoundsByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}
					var whereCondition = stateId > 0 ? " WHERE StateId = @StateId" : "";
					List<SupervisionRoundModel> round = new();
					SqlCommand cmd = new($"SELECT * FROM SuperTransp_SupervisionRoundDetail {whereCondition}", sqlConnection);

					if(stateId > 0)
					{
						cmd.Parameters.AddWithValue("@StateId", stateId);
					}

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							round.Add(new SupervisionRoundModel
							{
								StateName = (string)dr["StateName"],
								SupervisionRoundId = (int)dr["SupervisionRoundId"],
								StateId = (int)dr["StateId"],
								SupervisionRoundStartDate = (DateTime)dr["SupervisionRoundStartDate"],
								SupervisionRoundStartDescription = (string)dr["SupervisionRoundStartDescription"],
								SupervisionRoundStatus = (bool)dr["SupervisionRoundStatus"],
								SupervisionRoundStatusDescription = (string)dr["RoundStatusDescription"],
								CloseRoundDate =  (string)dr["CloseDate"],
								SupervisionRoundEndDescription = (string)dr["SupervisionRoundEndDescription"],
							});
						}
					}

					return round;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener vuelta de supervision {ex.Message}", ex);
			}
		}

		public SupervisionRoundModel GetClosedRoundsBySupervisionRoundIdAndStateId(int supervisionRoundId, int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SupervisionRoundModel round = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionRoundDetailClosed WHERE SupervisionRoundId = @SupervisionRoundId AND StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@SupervisionRoundId", supervisionRoundId);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							round.SupervisionRoundId = (int)dr["SupervisionRoundId"];
							round.StateId = (int)dr["StateId"];
							round.SupervisionRoundStartDate = (DateTime)dr["SupervisionRoundStartDate"];
							round.SupervisionRoundStartDescription = (string)dr["SupervisionRoundStartDescription"];
							round.SupervisionRoundStatus = (bool)dr["SupervisionRoundStatus"];
							round.SupervisionRoundEndDate = (DateTime)dr["SupervisionRoundEndDate"];
							round.SupervisionRoundEndDescription = (string)dr["SupervisionRoundEndDescription"];
							round.TotalPTG = (int)dr["TotalPTG"];
							round.TotalPartners = (int)dr["TotalPartners"];
							round.TotalSupervisedDrivers = (int)dr["TotalSupervisedDrivers"];
							round.TotalWorkingVehicles = (int)dr["TotalWorkingVehicles"];
							round.TotalNotInOperationVehicles = (int)dr["TotalNotInOperationVehicles"];
							round.TotalPartersWithoutVehicle = (int)dr["TotalPartersWithoutVehicle"];
							round.TotalAbsentDrivers = (int)dr["TotalAbsentDrivers"];
							round.TotalShowedUpDrivers = (int)dr["TotalShowedUpDrivers"];
							round.OpenRoundDate = (string)dr["OpenRoundDate"];
							round.CloseRoundDate = (string)dr["CloseRoundDate"];
						}
					}

					return round;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener vuelta de supervision {ex.Message}", ex);
			}
		}

		public bool IsActiveSupervisionRoundByStateMonthAndYear(int stateId, int month, int year)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionRoundModel> round = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionRoundDetail WHERE StateId = @StateId AND StartMonth = @StartMonth AND StartYear = @StartYear AND SupervisionRoundStatus = 1", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@StartMonth", month);
					cmd.Parameters.AddWithValue("@StartYear", year);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						return dr.HasRows;
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener el estatus de la vuelta de supervision cerrada {ex.Message}", ex);
			}
		}

		// Resolves readable names for the logbook; never throws so a lookup failure cannot break the main action.
		private (string StateName, string GasStationName, string FuelTypeName) GetFuelDistributionLogDescription(int stateId, int gasStationId, int fuelTypeId)
		{
			string stateName = stateId.ToString();
			string gasStationName = gasStationId.ToString();
			string fuelTypeName = fuelTypeId.ToString();

			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new(
						"SELECT " +
						"(SELECT StateName FROM State WHERE StateId = @StateId), " +
						"(SELECT GasStationName FROM GasStation WHERE GasStationId = @GasStationId), " +
						"(SELECT FuelTypeName FROM FuelType WHERE FuelTypeId = @FuelTypeId)", sqlConnection);

					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@GasStationId", gasStationId);
					cmd.Parameters.AddWithValue("@FuelTypeId", fuelTypeId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						if (dr.Read())
						{
							if (!dr.IsDBNull(0)) stateName = dr.GetString(0);
							if (!dr.IsDBNull(1)) gasStationName = dr.GetString(1);
							if (!dr.IsDBNull(2)) fuelTypeName = dr.GetString(2);
						}
					}
				}
			}
			catch
			{
				// Keep the numeric ids as fallback.
			}

			return (stateName, gasStationName, fuelTypeName);
		}

		private string BuildFuelDistributionLoadLog(string action, int fuelDistributionId, FuelDistributionLoadViewModel load)
		{
			var names = GetFuelDistributionLogDescription(load.StateId, load.GasStationId, load.FuelTypeId);

			return $" {action}," +
				$" código: {fuelDistributionId} -" +
				$" estado: {names.StateName} -" +
				$" estación: {names.GasStationName} -" +
				$" combustible: {names.FuelTypeName} -" +
				$" gandolas: {load.TrucksReceived} -" +
				$" litros recibidos: {load.LitersReceived} -" +
				$" litros despachados: {load.LitersDispatched} -" +
				$" urbanos: {load.UrbanAttended} -" +
				$" suburbanos: {load.SubUrbanAttended} -" +
				$" taxis: {load.TaxiAttended} -" +
				$" moto taxis: {load.MotoTaxiAttended}" +
				(string.IsNullOrWhiteSpace(load.DayRemarks) ? "" : $" - observaciones del día: {load.DayRemarks}");
		}

		public int AddFuelDistribution(int stateId, DateTime startDate, string remarks)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SuperTransp_FuelDistributionAddOrEdit", sqlConnection)
					{
						CommandType = CommandType.StoredProcedure
					};

					cmd.Parameters.AddWithValue("@FuelDistributionId", 0);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@FuelDistributionStartDate", startDate);
					cmd.Parameters.AddWithValue("@FuelDistributionRemarks", string.IsNullOrWhiteSpace(remarks) ? DBNull.Value : remarks);

					int fuelDistributionId = Convert.ToInt32(cmd.ExecuteScalar());

					_security.AddLogbook(0, false,
						$" apertura operativo de combustible," +
						$" código: {fuelDistributionId} -" +
						$" estado: {GetFuelDistributionLogDescription(stateId, 0, 0).StateName} -" +
						$" fecha de apertura: {startDate:dd/MM/yyyy} -" +
						$" observaciones: {remarks}");

					return fuelDistributionId;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al abrir el operativo de combustible {ex.Message}", ex);
			}
		}

		public int AddFuelDistributionLoad(FuelDistributionLoadViewModel load)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SuperTransp_FuelDistributionLoadAdd", sqlConnection)
					{
						CommandType = CommandType.StoredProcedure
					};

					cmd.Parameters.AddWithValue("@StateId", load.StateId);
					cmd.Parameters.AddWithValue("@GasStationId", load.GasStationId);
					cmd.Parameters.AddWithValue("@FuelTypeId", load.FuelTypeId);
					cmd.Parameters.AddWithValue("@TrucksReceived", load.TrucksReceived);
					cmd.Parameters.AddWithValue("@TrucksRemarks", string.IsNullOrWhiteSpace(load.TrucksRemarks) ? DBNull.Value : load.TrucksRemarks);
					cmd.Parameters.AddWithValue("@LitersReceived", load.LitersReceived);
					cmd.Parameters.AddWithValue("@LitersDispatched", load.LitersDispatched);
					cmd.Parameters.AddWithValue("@UrbanAttended", load.UrbanAttended);
					cmd.Parameters.AddWithValue("@SubUrbanAttended", load.SubUrbanAttended);
					cmd.Parameters.AddWithValue("@TaxiAttended", load.TaxiAttended);
					cmd.Parameters.AddWithValue("@MotoTaxiAttended", load.MotoTaxiAttended);
					cmd.Parameters.AddWithValue("@DayRemarks", string.IsNullOrWhiteSpace(load.DayRemarks) ? DBNull.Value : load.DayRemarks);

					int fuelDistributionId = Convert.ToInt32(cmd.ExecuteScalar());

					if (fuelDistributionId > 0)
					{
						_security.AddLogbook(0, false, BuildFuelDistributionLoadLog("carga operativo de combustible", fuelDistributionId, load));
					}

					return fuelDistributionId;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al cargar el operativo de combustible {ex.Message}", ex);
			}
		}

		public bool UpdateFuelDistributionLoad(FuelDistributionLoadViewModel load, int currentStateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SuperTransp_FuelDistributionLoadEdit", sqlConnection)
					{
						CommandType = CommandType.StoredProcedure
					};

					cmd.Parameters.AddWithValue("@FuelDistributionId", load.FuelDistributionId);
					cmd.Parameters.AddWithValue("@CurrentStateId", currentStateId);
					cmd.Parameters.AddWithValue("@StateId", load.StateId);
					cmd.Parameters.AddWithValue("@GasStationId", load.GasStationId);
					cmd.Parameters.AddWithValue("@FuelTypeId", load.FuelTypeId);
					cmd.Parameters.AddWithValue("@TrucksReceived", load.TrucksReceived);
					cmd.Parameters.AddWithValue("@TrucksRemarks", string.IsNullOrWhiteSpace(load.TrucksRemarks) ? DBNull.Value : load.TrucksRemarks);
					cmd.Parameters.AddWithValue("@LitersReceived", load.LitersReceived);
					cmd.Parameters.AddWithValue("@LitersDispatched", load.LitersDispatched);
					cmd.Parameters.AddWithValue("@UrbanAttended", load.UrbanAttended);
					cmd.Parameters.AddWithValue("@SubUrbanAttended", load.SubUrbanAttended);
					cmd.Parameters.AddWithValue("@TaxiAttended", load.TaxiAttended);
					cmd.Parameters.AddWithValue("@MotoTaxiAttended", load.MotoTaxiAttended);
					cmd.Parameters.AddWithValue("@DayRemarks", string.IsNullOrWhiteSpace(load.DayRemarks) ? DBNull.Value : load.DayRemarks);

					bool updated = Convert.ToInt32(cmd.ExecuteScalar()) > 0;

					if (updated)
					{
						_security.AddLogbook(load.FuelDistributionId, false, BuildFuelDistributionLoadLog("carga operativo de combustible", load.FuelDistributionId, load));
					}

					return updated;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al modificar el registro del operativo de combustible {ex.Message}", ex);
			}
		}

		public bool DeleteFuelDistributionLoad(int fuelDistributionId, int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SuperTransp_FuelDistributionLoadDelete", sqlConnection)
					{
						CommandType = CommandType.StoredProcedure
					};

					cmd.Parameters.AddWithValue("@FuelDistributionId", fuelDistributionId);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					bool deleted = Convert.ToInt32(cmd.ExecuteScalar()) > 0;

					if (deleted)
					{
						_security.AddLogbook(fuelDistributionId, true,
							$" carga operativo de combustible, código: {fuelDistributionId} -" +
							$" estado: {GetFuelDistributionLogDescription(stateId, 0, 0).StateName}");
					}

					return deleted;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al eliminar el registro del operativo de combustible {ex.Message}", ex);
			}
		}

		public List<FuelDistributionLoadViewModel> GetFuelDistributionLoadsByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<FuelDistributionLoadViewModel> loads = new();
					SqlCommand cmd = new(@"SELECT * FROM SuperTransp_FuelDistributionLoadDetail
						WHERE StateId = @StateId AND FuelDistributionStatus = 'Abierto'
						ORDER BY ProccessDate DESC, FuelDistributionId DESC", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							loads.Add(new FuelDistributionLoadViewModel
							{
								FuelDistributionId = Convert.ToInt32(dr["FuelDistributionId"]),
								StateId = Convert.ToInt32(dr["StateId"]),
								FuelDistributionStartDate = Convert.ToDateTime(dr["FuelDistributionStartDate"]),
								ProccessDate = Convert.ToDateTime(dr["ProccessDate"]),
								MunicipalityId = Convert.ToInt32(dr["MunicipalityId"]),
								DistrictId = Convert.ToInt32(dr["DistrictId"]),
								GasStationId = Convert.ToInt32(dr["GasStationId"]),
								GasStationName = dr["GasStationName"].ToString(),
								MunicipalityName = dr["MunicipalityName"].ToString(),
								DistrictName = dr["DistrictName"].ToString(),
								FuelTypeId = Convert.ToInt32(dr["FuelTypeId"]),
								FuelTypeName = dr["FuelTypeName"].ToString(),
								TrucksReceived = Convert.ToInt32(dr["TrucksReceived"]),
								TrucksRemarks = dr["TrucksRemarks"].ToString(),
								LitersReceived = Convert.ToInt32(dr["LitersReceived"]),
								LitersDispatched = Convert.ToInt32(dr["LitersDispatched"]),
								UrbanAttended = Convert.ToInt32(dr["UrbanAttended"]),
								SubUrbanAttended = Convert.ToInt32(dr["SubUrbanAttended"]),
								TaxiAttended = Convert.ToInt32(dr["TaxiAttended"]),
								MotoTaxiAttended = Convert.ToInt32(dr["MotoTaxiAttended"]),
								DayRemarks = dr["DayRemarks"].ToString()
							});
						}
					}

					return loads;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los registros del operativo de combustible {ex.Message}", ex);
			}
		}

		// Latest operativo of every state (except 25 and 26): the open one if any, otherwise the most recent closed one.
		// States that never created an operativo are included with null status/date.
		// stateId = null returns every state; otherwise only that state.
		public List<FuelDistributionSummaryViewModel> GetLatestFuelDistributionByState(int? stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<FuelDistributionSummaryViewModel> summaries = new();
					SqlCommand cmd = new(@"SELECT s.StateId, s.StateName, last.FuelDistributionStatus,
							last.FuelDistributionStartDate, last.FuelDistributionRemarks
						FROM State s
						OUTER APPLY (
							SELECT TOP 1 fd.FuelDistributionStatus, fd.FuelDistributionStartDate, fd.FuelDistributionRemarks
							FROM FuelDistribution fd
							WHERE fd.StateId = s.StateId
							ORDER BY CASE WHEN fd.FuelDistributionStatus = 'Abierto' THEN 0 ELSE 1 END,
								fd.FuelDistributionStartDate DESC, fd.FuelDistributionId DESC
						) last
						WHERE s.StateId NOT IN (25, 26) AND (@StateId IS NULL OR s.StateId = @StateId)
						ORDER BY s.StateName", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId.HasValue ? stateId.Value : DBNull.Value);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							summaries.Add(new FuelDistributionSummaryViewModel
							{
								StateId = Convert.ToInt32(dr["StateId"]),
								StateName = dr["StateName"].ToString(),
								Status = dr["FuelDistributionStatus"] == DBNull.Value ? "Sin operativo creado" : dr["FuelDistributionStatus"].ToString(),
								StartDate = dr["FuelDistributionStartDate"] == DBNull.Value ? null : Convert.ToDateTime(dr["FuelDistributionStartDate"]),
								Remarks = dr["FuelDistributionRemarks"] == DBNull.Value ? "" : dr["FuelDistributionRemarks"].ToString()
							});
						}
					}

					return summaries;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener los operativos de combustible por estado {ex.Message}", ex);
			}
		}

		// Every loaded record of the operativo (state + opening date), open or closed, newest first
		public List<FuelDistributionLoadViewModel> GetFuelDistributionDetail(int stateId, DateTime startDate)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<FuelDistributionLoadViewModel> loads = new();
					SqlCommand cmd = new(@"SELECT * FROM SuperTransp_FuelDistributionLoadDetail
						WHERE StateId = @StateId AND CAST(FuelDistributionStartDate AS DATE) = CAST(@StartDate AS DATE)
						ORDER BY GasStationName, ProccessDate DESC, FuelDistributionId DESC", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@StartDate", startDate);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							loads.Add(new FuelDistributionLoadViewModel
							{
								FuelDistributionId = Convert.ToInt32(dr["FuelDistributionId"]),
								StateId = Convert.ToInt32(dr["StateId"]),
								FuelDistributionStartDate = Convert.ToDateTime(dr["FuelDistributionStartDate"]),
								ProccessDate = Convert.ToDateTime(dr["ProccessDate"]),
								GasStationName = dr["GasStationName"].ToString(),
								MunicipalityName = dr["MunicipalityName"].ToString(),
								DistrictName = dr["DistrictName"].ToString(),
								FuelTypeName = dr["FuelTypeName"].ToString(),
								TrucksReceived = Convert.ToInt32(dr["TrucksReceived"]),
								TrucksRemarks = dr["TrucksRemarks"].ToString(),
								LitersReceived = Convert.ToInt32(dr["LitersReceived"]),
								LitersDispatched = Convert.ToInt32(dr["LitersDispatched"]),
								UrbanAttended = Convert.ToInt32(dr["UrbanAttended"]),
								SubUrbanAttended = Convert.ToInt32(dr["SubUrbanAttended"]),
								TaxiAttended = Convert.ToInt32(dr["TaxiAttended"]),
								MotoTaxiAttended = Convert.ToInt32(dr["MotoTaxiAttended"]),
								DayRemarks = dr["DayRemarks"].ToString()
							});
						}
					}

					return loads;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener el detalle del operativo de combustible {ex.Message}", ex);
			}
		}

		// Opening data (start date and remarks) of the open operativo of the state; null when there is none
		public FuelDistributionLoadViewModel? GetOpenFuelDistributionByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new(@"SELECT TOP 1 FuelDistributionId, FuelDistributionStartDate, FuelDistributionRemarks
						FROM FuelDistribution
						WHERE StateId = @StateId AND FuelDistributionStatus = 'Abierto'
						ORDER BY FuelDistributionId", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						if (dr.Read())
						{
							return new FuelDistributionLoadViewModel
							{
								FuelDistributionId = Convert.ToInt32(dr["FuelDistributionId"]),
								StateId = stateId,
								FuelDistributionStartDate = Convert.ToDateTime(dr["FuelDistributionStartDate"]),
								FuelDistributionRemarks = dr["FuelDistributionRemarks"] == DBNull.Value ? "" : dr["FuelDistributionRemarks"].ToString()
							};
						}
					}

					return null;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener el operativo de combustible abierto {ex.Message}", ex);
			}
		}

		// True when the state already has a CLOSED operativo opened on that same day
		public bool IsFuelDistributionDateClosedByStateId(int stateId, DateTime startDate)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new(@"SELECT 1 FROM FuelDistribution
						WHERE StateId = @StateId
							AND FuelDistributionStatus = 'Cerrado'
							AND CAST(FuelDistributionStartDate AS DATE) = CAST(@StartDate AS DATE)", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@StartDate", startDate);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						return dr.HasRows;
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al validar la fecha del operativo de combustible {ex.Message}", ex);
			}
		}

		public bool CloseFuelDistribution(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SuperTransp_FuelDistributionClose", sqlConnection)
					{
						CommandType = CommandType.StoredProcedure
					};

					cmd.Parameters.AddWithValue("@StateId", stateId);

					int closedRows = Convert.ToInt32(cmd.ExecuteScalar());

					if (closedRows > 0)
					{
						_security.AddLogbook(stateId, false,
							$" cierre operativo de combustible," +
							$" estado: {GetFuelDistributionLogDescription(stateId, 0, 0).StateName} -" +
							$" registros cerrados: {closedRows}");
					}

					return closedRows > 0;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al cerrar el operativo de combustible {ex.Message}", ex);
			}
		}

		public bool IsFuelDistributionOpenByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SELECT 1 FROM FuelDistribution WHERE StateId = @StateId AND FuelDistributionStatus = 'Abierto'", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						return dr.HasRows;
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al consultar el operativo de combustible abierto {ex.Message}", ex);
			}
		}

		public bool IsActiveSupervisionRoundByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionRoundModel> round = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionRoundDetail WHERE StateId = @StateId AND SupervisionRoundStatus = 1", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						return dr.HasRows;
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener el estatus de la vuelta de supervision cerrada {ex.Message}", ex);
			}
		}

		public bool IsFinishedSupervisionRoundByStateMonthAndYear(int stateId, int month, int year)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SupervisionRoundModel> round = new();
					SqlCommand cmd = new("SELECT * FROM SuperTransp_SupervisionRoundDetail WHERE StateId = @StateId AND StartMonth = @StartMonth AND StartYear = @StartYear AND SupervisionRoundStatus = 0", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);
					cmd.Parameters.AddWithValue("@StartMonth", month);
					cmd.Parameters.AddWithValue("@StartYear", year);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						return dr.HasRows;
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener el estatus de la vuelta de supervision cerrada {ex.Message}", ex);
			}
		}

		public bool IsUserSupervisingPublicTransportGroup(int securityUserId, int publicTransportGroupId)
		{
			var pTGs = GetDriverPublicTransportGroupByPtgId(publicTransportGroupId);
			var isSupervised = pTGs.Where(x => x.SupervisionPostCloseStatusName == "SUPERVISADO");

			if(isSupervised.Any())
			{
				var supervisor = isSupervised.Where(z => z.SecurityUserId == securityUserId);
				
				if(supervisor.Any())
				{
					return true;
				}
			}
			else
			{
				return true;
			}

			return false;
		}
	}
}
