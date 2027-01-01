using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using SuperTransp.Core;
using SuperTransp.Models;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Controllers
{
	public class SupervisionController : Controller
	{
		private readonly ISupervision _supervision;
		private readonly ISecurity _security;
		private readonly IPublicTransportGroup _publicTransportGroup;
		private readonly ICommonData _commonData;
		private readonly IConfiguration _configuration;
		private readonly IGeography _geography;
		private readonly IFileStorageService _fileStorage;
		private readonly IDriver _driver;
		private readonly IReport _report;
		private readonly IExcelExporter _excelExporter;
		private readonly IOptionsSnapshot<MaintenanceSettings> _settings;

		public SupervisionController(ISupervision supervision, ISecurity security, IPublicTransportGroup publicTransportGroup, 
			ICommonData commonData, IConfiguration configuration, IGeography geography, IFileStorageService fileStorage, IDriver driver, IReport report, IExcelExporter excelExporter, IOptionsSnapshot<MaintenanceSettings> settings)
		{
			_supervision = supervision;
			_security = security;
			_publicTransportGroup = publicTransportGroup;
			_commonData = commonData;
			_configuration = configuration;
			_geography = geography;
			_fileStorage = fileStorage;
			_driver = driver;
			_settings = settings;
			_report = report;
			_excelExporter = excelExporter;
		}

		public IActionResult Index()
		{
			var result = CheckSessionAndPermission(3);
			if (result != null) return result;

			int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
			int? stateId = HttpContext.Session.GetInt32("StateId");

			if (securityGroupId.HasValue)
			{
				if (securityGroupId != 1)
				{
					if (_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
					}
					else
					{
						if (stateId.HasValue)
						{
							ViewBag.States = new SelectList(_geography.GetStateById((int)stateId), "StateId", "StateName");
						}
					}
				}
				else
				{
					ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
				}

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
				ViewBag.SecurityGroupId = (int)HttpContext.Session.GetInt32("SecurityGroupId");
				ViewBag.Months = new SelectList(_commonData.GetMonthNames(), "MonthId", "MonthName");
				ViewBag.Years = new SelectList(_commonData.GetCurrentYears(), "YearId", "YearName");
				ViewBag.ModulesInGroup = _security.GetModulesByGroupId(ViewBag.SecurityGroupId);
				ViewBag.RoundActive = _supervision.IsActiveSupervisionRoundByStateId((int)stateId);
				var openFuelDistribution = _supervision.GetOpenFuelDistributionByStateId((int)stateId);
				ViewBag.FuelDistribution = openFuelDistribution != null;
				ViewBag.FuelDistributionStartDate = openFuelDistribution?.FuelDistributionStartDate.ToString("dd/MM/yyyy") ?? "";
				ViewBag.FuelDistributionRemarks = openFuelDistribution?.FuelDistributionRemarks ?? "";

				var currentRound = _supervision.GetActiveSupervisionRoundByStateId((int)stateId);

				if(currentRound != null)
				{
					ViewBag.CurrentRoundStartDate = $"{currentRound.SupervisionRoundStartDate.ToString("MMMM").ToUpper()} {currentRound.SupervisionRoundStartDate.ToString("yyyy")}";
				}
				else
				{
					ViewBag.CurrentRoundStartDate = "No existe vuelta de supervisión abierta";
				}

				ViewBag.RoundMessage = ViewBag.RoundActive  ? $"Vuelta {ViewBag.CurrentRoundStartDate}" : "No existe vuelta de supervisión abierta";
			}

			if (_settings.Value.IsActive)
			{
				ViewBag.MaintenanceMessage = _settings.Value.Message;
			}

			return View();
		}

		[HttpGet]
		public IActionResult PublicTransportGroupDriverList(string ptgRifName)
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

				var vm = new PublicTransportGroupDriverListPageVM
				{
					PTGRifName = ptgRifName ?? "",
					Items = new List<PublicTransportGroupViewModel>()
				};

				return View(vm);
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		[HttpGet]
		public IActionResult PublicTransportGroupDriverListData(string ptgRifName)
		{
			try
			{
				var perm = CheckSessionAndPermission(3);
				if (perm != null)
				{
					return Json(new { data = new List<object>(), message = "No autorizado" });
				}

				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				List<PublicTransportGroupViewModel> model;

				if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
				{
					model = _supervision.GetDriverPublicTransportGroupByStateIdAndPTGRif((int)stateId, ptgRifName);
				}
				else
				{
					model = _supervision.GetAllDriverPublicTransportGroup(ptgRifName);
				}

				return Json(new { data = model });
			}
			catch (Exception ex)
			{
				Response.StatusCode = 500;
				return Json(new { data = new List<object>(), error = ex.Message });
			}
		}

		[HttpPost]
		public IActionResult AddFuelDistribution(DateTime fuelDistributionOpenDate, string fuelDistributionNotes)
		{
			try
			{
				var result = CheckSessionAndPermission(35);
				if (result != null) return result;

				int? stateId = HttpContext.Session.GetInt32("StateId");
				if (!stateId.HasValue)
				{
					TempData["SuccessMessage"] = "No se pudo determinar el estado del usuario";
					return RedirectToAction("Index");
				}

				if (fuelDistributionOpenDate == default)
				{
					TempData["SuccessMessage"] = "Debe indicar la fecha de apertura del operativo";
					return RedirectToAction("Index");
				}

				string remarks = (fuelDistributionNotes ?? "").Trim();
				if (remarks.Length > 250)
				{
					remarks = remarks.Substring(0, 250);
				}

				if (_supervision.IsFuelDistributionOpenByStateId(stateId.Value))
				{
					TempData["SuccessMessage"] = "Ya existe un operativo de combustible abierto para este estado";
					return RedirectToAction("Index");
				}

				if (_supervision.IsFuelDistributionDateClosedByStateId(stateId.Value, fuelDistributionOpenDate))
				{
					TempData["SuccessMessage"] = $"Ya existe un operativo de combustible cerrado con fecha de apertura {fuelDistributionOpenDate:dd/MM/yyyy} para este estado; seleccione otra fecha";
					return RedirectToAction("Index");
				}

				_supervision.AddFuelDistribution(stateId.Value, fuelDistributionOpenDate, remarks);

				TempData["SuccessMessage"] = "Operativo de combustible abierto correctamente";

				return RedirectToAction("Index");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		[HttpPost]
		public IActionResult CloseFuelDistribution()
		{
			try
			{
				var result = CheckSessionAndPermission(36);
				if (result != null) return result;

				int? stateId = HttpContext.Session.GetInt32("StateId");

				// Read the opening data before closing, to mention it in the message
				var opening = stateId.HasValue ? _supervision.GetOpenFuelDistributionByStateId(stateId.Value) : null;

				if (opening == null || !_supervision.CloseFuelDistribution(stateId!.Value))
				{
					TempData["SuccessMessage"] = "No existe un operativo de combustible abierto para este estado";
					return RedirectToAction("Index");
				}

				string description = string.IsNullOrWhiteSpace(opening.FuelDistributionRemarks)
					? ""
					: $" - Descripción: {opening.FuelDistributionRemarks}";

				TempData["SuccessMessage"] = $"Operativo de combustible cerrado correctamente (apertura: {opening.FuelDistributionStartDate:dd/MM/yyyy}{description})";

				return RedirectToAction("Index");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		[HttpGet]
		public IActionResult FuelDistributionLoad()
		{
			try
			{
				var result = CheckSessionAndPermission(37);
				if (result != null) return result;

				int securityGroupId = (int)HttpContext.Session.GetInt32("SecurityGroupId")!;
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (!stateId.HasValue)
				{
					return RedirectToAction("Index");
				}

				if (!_supervision.IsFuelDistributionOpenByStateId(stateId.Value))
				{
					TempData["SuccessMessage"] = "No existe un operativo de combustible abierto para este estado";
					return RedirectToAction("Index");
				}

				// Same rule as Index: users with module 6 (or group 1) pick any state, the rest only their own
				bool canPickAnyState = securityGroupId == 1 || _security.GroupHasAccessToModule(securityGroupId, 6);
				var states = canPickAnyState ? _geography.GetAllStates() : _geography.GetStateById(stateId.Value);

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
				ViewBag.States = new SelectList(states, "StateId", "StateName", stateId.Value);
				ViewBag.UserStateId = stateId.Value;
				ViewBag.FuelTypes = new SelectList(_commonData.GetFuelTypes(), "FuelTypeId", "FuelTypeName");
				ViewBag.Loads = _supervision.GetFuelDistributionLoadsByStateId(stateId.Value);

				return View();
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		[HttpPost]
		public IActionResult FuelDistributionLoad(FuelDistributionLoadViewModel load)
		{
			try
			{
				var result = CheckSessionAndPermission(37);
				if (result != null) return result;

				if (load.StateId <= 0 || load.GasStationId <= 0 || load.FuelTypeId <= 0)
				{
					TempData["SuccessMessage"] = "Debe seleccionar el estado, la estación de servicio y el tipo de combustible";
					return RedirectToAction("FuelDistributionLoad");
				}

				if (load.TrucksReceived < 1 || load.TrucksReceived > 10)
				{
					TempData["SuccessMessage"] = "La cantidad de gandolas recibidas debe estar entre 1 y 10";
					return RedirectToAction("FuelDistributionLoad");
				}

				if (load.LitersReceived < 0 || load.LitersDispatched < 0 || load.UrbanAttended < 0
					|| load.SubUrbanAttended < 0 || load.TaxiAttended < 0 || load.MotoTaxiAttended < 0)
				{
					TempData["SuccessMessage"] = "Las cantidades no pueden ser negativas";
					return RedirectToAction("FuelDistributionLoad");
				}

				if (load.LitersReceived < 1)
				{
					TempData["SuccessMessage"] = "Los litros recibidos deben ser mayores a cero";
					return RedirectToAction("FuelDistributionLoad");
				}

				if (load.LitersDispatched > load.LitersReceived)
				{
					TempData["SuccessMessage"] = "Los litros despachados no pueden ser mayores a los litros recibidos";
					return RedirectToAction("FuelDistributionLoad");
				}

				if (load.UrbanAttended > 10000 || load.SubUrbanAttended > 10000 || load.TaxiAttended > 10000 || load.MotoTaxiAttended > 10000)
				{
					TempData["SuccessMessage"] = "Los vehículos urbanos, suburbanos, taxis y moto taxis atendidos no pueden ser mayores a 10.000";
					return RedirectToAction("FuelDistributionLoad");
				}

				load.TrucksRemarks = (load.TrucksRemarks ?? "").Trim();
				if (load.TrucksRemarks.Length > 250) load.TrucksRemarks = load.TrucksRemarks.Substring(0, 250);

				load.DayRemarks = (load.DayRemarks ?? "").Trim();
				if (load.DayRemarks.Length > 500) load.DayRemarks = load.DayRemarks.Substring(0, 500);

				if (load.FuelDistributionId > 0)
				{
					int? currentStateId = HttpContext.Session.GetInt32("StateId");

					if (!currentStateId.HasValue || !_supervision.UpdateFuelDistributionLoad(load, currentStateId.Value))
					{
						TempData["SuccessMessage"] = "No se pudo modificar el registro; verifique que el operativo siga abierto";
						return RedirectToAction("FuelDistributionLoad");
					}

					TempData["SuccessMessage"] = "Registro del operativo modificado correctamente";
					return RedirectToAction("FuelDistributionLoad");
				}

				if (_supervision.AddFuelDistributionLoad(load) == 0)
				{
					TempData["SuccessMessage"] = "No existe un operativo de combustible abierto para el estado seleccionado";
					return RedirectToAction("FuelDistributionLoad");
				}

				TempData["SuccessMessage"] = "Registro del operativo cargado correctamente";

				return RedirectToAction("FuelDistributionLoad");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		[HttpPost]
		public IActionResult FuelDistributionLoadDelete(int fuelDistributionId)
		{
			try
			{
				var result = CheckSessionAndPermission(37);
				if (result != null) return Json(new { success = false, message = "Sesión expirada o sin permiso" });

				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (!stateId.HasValue || !_supervision.DeleteFuelDistributionLoad(fuelDistributionId, stateId.Value))
				{
					return Json(new { success = false, message = "No se pudo eliminar el registro; verifique que el operativo siga abierto" });
				}

				TempData["SuccessMessage"] = "Registro del operativo eliminado correctamente";
				return Json(new { success = true });
			}
			catch (Exception ex)
			{
				return Json(new { success = false, message = ex.Message });
			}
		}

		public IActionResult AddSupervisionRound(int monthValue, int yearValue, string supervisionRoundDescription, int stateId)
		{
			try
			{
				var result = CheckSessionAndPermission(24);
				if (result != null) return result;

				DateTime startDate;
				int year = yearValue;
				int month = monthValue;

				startDate = new DateTime(year, month, 1);

				if (_supervision.IsActiveSupervisionRoundByStateMonthAndYear(stateId, month, year))
				{
					TempData["SuccessMessage"] = $"Ya existe una vuelta de supervisión abierta para {month:00}-{year}";
					return RedirectToAction("Index");
				}

				if (_supervision.IsFinishedSupervisionRoundByStateMonthAndYear(stateId, month, year))
				{
					TempData["SuccessMessage"] = $"La vuelta de supervisión {month:00}-{year} ya fue cerrada y no puede volver a abrirse";
					return RedirectToAction("Index");
				}

				SupervisionRoundModel model = new SupervisionRoundModel
				{
					SupervisionRoundStartDate = startDate,
					StateId = stateId,
					SupervisionRoundStartDescription = supervisionRoundDescription.ToUpper(),
					SupervisionRoundEndDate = startDate,
					SupervisionRoundEndDescription = supervisionRoundDescription,
					SupervisionRoundStatus = true
				};

				_supervision.AddOrEditRound(model);

				TempData["SuccessMessage"] = "Datos actualizados correctamente";

				return RedirectToAction("Index");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		public async Task<IActionResult> AddAsync(int publicTransportGroupId, string pTGCompleteName, string driverFullName, int partnerNumber, string? publicTransportGroupRif, int driverIdentityDocument, string stateName, int? supervisionStatus, int driverId, int supervisionId, int modeId, string modeName, int driverPublicTransportGroupId)
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
				int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
				var driver = _driver.GetByDriverPublicTransportGroupId(driverPublicTransportGroupId);

				ViewBag.IsTotalAccess = false;

				if (securityGroupId != null && _security.GroupHasAccessToModule((int)securityGroupId, 3) || securityGroupId == 1)
				{
					if (!_supervision.IsUserSupervisingPublicTransportGroup((int)securityUserId, publicTransportGroupId))
					{
						if (!_security.GroupHasAccessToModule((int)securityGroupId, 28))
						{
							TempData["SuccessMessage"] = "Esta organización está siendo supervisada por otro supervisor";
							return RedirectToAction("PublicTransportGroupDriverList", new { ptgRifName = publicTransportGroupRif });
						}
					}

					if (_supervision.IsSupervisionSummaryDoneByPtgId(publicTransportGroupId))
					{
						if (!_security.GroupHasAccessToModule((int)securityGroupId, 19))
						{
							TempData["SuccessMessage"] = "No tiene acceso a este proceso";
							return RedirectToAction("PublicTransportGroupDriverList", new { ptgRifName = publicTransportGroupRif });
						}
					}

					var model = new SupervisionViewModel
					{
						PublicTransportGroupId = publicTransportGroupId,
						PTGCompleteName = pTGCompleteName,
						DriverId = driverId,
						DriverFullName = driverFullName,
						PartnerNumber = partnerNumber,
						PublicTransportGroupRif = publicTransportGroupRif,
						DriverIdentityDocument = driverIdentityDocument,
						StateName = stateName,
						SecurityUserId = (int)securityUserId,
						SupervisionId = supervisionId,
						ModeId = modeId,
						ModeName = modeName,
						DriverPublicTransportGroupId = driverPublicTransportGroupId
					};

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

					PopulateViewBagForSupervision();

					var baseFolder = _configuration["FtpSettings:BaseUrl"];
					var tempFolderName = $"{publicTransportGroupRif}-{driverPublicTransportGroupId}-supervision_temp";
					string tempFolderPath = Path.Combine(baseFolder, stateName.ToUpper().Trim(), tempFolderName).Replace("\\", "/");

					await _fileStorage.DeleteFilesInFolderAsync(tempFolderPath);

					if (securityGroupId != 1)
					{
						if (_security.IsTotalAccess(3) || _security.IsUpdateAccess(3))
						{
							ViewBag.IsTotalAccess = true;
						}
					}
					else
					{

						ViewBag.IsTotalAccess = true;
					}

					if(driver != null)
					{
						var currentRound = _supervision.GetActiveSupervisionRoundByStateId((int)driver.StateId);

						if (currentRound != null)
						{
							ViewBag.CurrentRoundStartDate = $"{currentRound.SupervisionRoundStartDate.ToString("MMMM").ToUpper()} {currentRound.SupervisionRoundStartDate.ToString("yyyy")}";
						}
						else
						{
							ViewBag.CurrentRoundStartDate = "No existe vuelta de supervisión abierta";
						}
					}

					return View(model);
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpPost]
		public async Task<IActionResult> Add(SupervisionViewModel model)
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
				int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");

				if (securityGroupId != null && _security.GroupHasAccessToModule((int)securityGroupId, 3) || securityGroupId == 1)
				{
					if (_security.IsTotalAccess(3) || securityGroupId == 1)
					{
						int supervisionId = 0;
						var driver = _driver.GetByDriverPublicTransportGroupId(model.DriverPublicTransportGroupId);
						model.StateId = driver.StateId;

						if (!model.DriverWithVehicle || (!model.InPerson && !IsPartnerWithSupervisedVehicle(model.SupervisionId, model.VehicleDataId)))
						{
							model.InPerson = !model.DriverWithVehicle ? false : model.InPerson;

							supervisionId = _supervision.AddSimple(model);

							var baseFolder = _configuration["FtpSettings:BaseUrl"];
							var folderName = $"{model.PublicTransportGroupRif}-{model.DriverPublicTransportGroupId}-supervision";
							string picturesFolderPath = Path.Combine(baseFolder, model.StateName.ToUpper().Trim(), folderName).Replace("\\", "/");

							await _fileStorage.DeleteFilesInFolderAsync(picturesFolderPath);
						}
						else
						{
							// The NIV only applies to organizations with ModeId 1, 2, 5 or 6: required there, ignored elsewhere
							var nivApplies = new[] { 1, 2, 5, 6 }.Contains(model.ModeId);
							// N/D and N/A (any case) are placeholders, not real values: they count as empty
							bool IsMissing(string? value) => string.IsNullOrWhiteSpace(value) || System.Text.RegularExpressions.Regex.IsMatch(value, @"^\s*N\s*/\s*[DA]\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
							if (!nivApplies)
							{
								model.Niv = string.Empty;
							}

							// The NIV is mandatory when it applies; body serial and engine serial are optional and saved as N/D when empty
							if (nivApplies && IsMissing(model.Niv))
							{
								return RedirectToAction("Error", "Home", new { errorMessage = "Debe colocar el NIV del vehículo." });
							}

							// Soft format check (the usual 17 character length is only warned about in the browser)
							var nivFormatError = nivApplies && !IsMissing(model.Niv) ? GetNivFormatError(model.Niv) : null;
							if (nivFormatError != null)
							{
								return RedirectToAction("Error", "Home", new { errorMessage = nivFormatError });
							}

							// Serials are optional (N/D when empty) but, when given, they must be letters and numbers only (max 20)
							var serialFormatError = (!IsMissing(model.BodySerialNumber) ? GetSerialFormatError(model.BodySerialNumber, "carrocería") : null)
								?? (!IsMissing(model.EngineSerialNumber) ? GetSerialFormatError(model.EngineSerialNumber, "motor") : null);
							if (serialFormatError != null)
							{
								return RedirectToAction("Error", "Home", new { errorMessage = serialFormatError });
							}

							model.BodySerialNumber = IsMissing(model.BodySerialNumber) ? "N/D" : model.BodySerialNumber!.Trim();
							model.EngineSerialNumber = IsMissing(model.EngineSerialNumber) ? "N/D" : model.EngineSerialNumber!.Trim();

							// The same NIV / serials cannot belong to another vehicle (checked again here, not only in the browser)
							var duplicatedIdentifier = FindDuplicatedVehicleIdentifier(model.DriverId, model.ModeId, model.Niv, model.BodySerialNumber, model.EngineSerialNumber);
							if (duplicatedIdentifier != null)
							{
								return RedirectToAction("Error", "Home", new { errorMessage = duplicatedIdentifier });
							}

							model.Remarks = string.IsNullOrEmpty(model.Remarks) ? string.Empty : model.Remarks;
							model.VehicleImageUrl = string.IsNullOrEmpty(model.VehicleImageUrl) ? string.Empty : model.VehicleImageUrl;
							model.SupervisionStatus = true;
							model.FailureTypeId = model.WorkingVehicle ? 1 : model.FailureTypeId;

							var imageUrl = await SupervisionPictureUrl(model.StateName, model.PublicTransportGroupRif, model.DriverIdentityDocument, model.PartnerNumber, model.DriverPublicTransportGroupId, model.ModeId, model.PublicTransportGroupId);

							if (imageUrl != null && imageUrl.Any())
							{
								List<SupervisionPictures> pictures = new();
								foreach (var item in imageUrl)
								{
									pictures.Add(new SupervisionPictures
									{
										SupervisionPictureId = 0,
										PublicTransportGroupId = model.PublicTransportGroupId,
										PartnerNumber = model.PartnerNumber,
										VehicleImageUrl = item.VehicleImageUrl,
										SupervisionPictureDateAdded = DateTime.Now,
									});
								}

								model.Pictures?.Clear();
								model.Pictures = pictures;
							}

							supervisionId = _supervision.AddOrEdit(model);
						}

						if (supervisionId > 0)
						{
							return RedirectToAction("PublicTransportGroupDriverList", new { ptgRifName = model.PublicTransportGroupRif });
						}
					}
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		public async Task<IActionResult> EditAsync(int publicTransportGroupId, string pTGCompleteName, string driverFullName, int partnerNumber, string? publicTransportGroupRif, int driverIdentityDocument, string stateName, int? supervisionStatus, int driverId, int supervisionId, int modeId, string modeName, int stateId, int driverPublicTransportGroupId)
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
				int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
				var driver = _driver.GetByDriverPublicTransportGroupId(driverPublicTransportGroupId);
				ViewBag.IsTotalAccess = false;

				if (securityGroupId != null && _security.GroupHasAccessToModule((int)securityGroupId,3) || securityGroupId == 1)
				{
					if (!_supervision.IsUserSupervisingPublicTransportGroup((int)securityUserId, publicTransportGroupId))
					{
						if (!_security.GroupHasAccessToModule((int)securityGroupId, 28))
						{
							TempData["SuccessMessage"] = "Esta organización está siendo supervisada por otro supervisor";
							return RedirectToAction("PublicTransportGroupDriverList", new { ptgRifName = publicTransportGroupRif });
						}
					}

					if (_supervision.IsSupervisionSummaryDoneByPtgId(publicTransportGroupId))
					{
						if (!_security.GroupHasAccessToModule((int)securityGroupId, 19))
						{
							TempData["SuccessMessage"] = "No tiene acceso a este proceso";
							return RedirectToAction("PublicTransportGroupDriverList", new { ptgRifName = publicTransportGroupRif });
						}
					}

					var model = _supervision.GetByPublicTransportGroupIdAndDriverPublicTransportGroupIdAndPartnerNumberStateId(publicTransportGroupId, driverPublicTransportGroupId, partnerNumber, (int)stateId);

					if(model != null)
					{
						model.PublicTransportGroupId = publicTransportGroupId;
						model.PTGCompleteName = pTGCompleteName;
						model.DriverId = driverId;
						model.DriverFullName = driverFullName;
						model.PartnerNumber = partnerNumber;
						model.PublicTransportGroupRif = publicTransportGroupRif;
						model.DriverIdentityDocument = driverIdentityDocument;
						model.StateName = stateName;
						model.SecurityUserId = (int)HttpContext.Session.GetInt32("SecurityUserId");
						model.SupervisionId = supervisionId;
						model.ModeId = modeId;
						model.ModeName = modeName;
						ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
						
						PopulateViewBagForSupervision();

						ViewBag.Makes = new SelectList(_commonData.GetMakesByYear((int)model.Year).ToList(), "Make", "Make");
						ViewBag.VehicleModel = new SelectList(_commonData.GetModelsByYearAndMake((int)model.Year, model.Make).ToList(), "VehicleDataId", "ModelName");									

						var baseFolder = _configuration["FtpSettings:BaseUrl"];
						var tempFolderName = $"{publicTransportGroupRif}-{driverPublicTransportGroupId}-supervision_temp";
						string tempFolderPath = Path.Combine(baseFolder, stateName.ToUpper().Trim(), tempFolderName).Replace("\\", "/");

						await _fileStorage.DeleteFilesInFolderAsync(tempFolderPath);

						if (securityGroupId != 1)
						{
							if (_security.IsTotalAccess(3) || _security.IsUpdateAccess(3))
							{
								ViewBag.IsTotalAccess = true;
							}
						}
						else
						{

							ViewBag.IsTotalAccess = true;
						}

						ViewBag.CanDeletePictures = securityGroupId == 1 || _security.IsTotalAccess(3);

						if (driver != null)
						{
							var currentRound = _supervision.GetActiveSupervisionRoundByStateId((int)driver.StateId);

							if (currentRound != null)
							{
								ViewBag.CurrentRoundStartDate = $"{currentRound.SupervisionRoundStartDate.ToString("MMMM").ToUpper()} {currentRound.SupervisionRoundStartDate.ToString("yyyy")}";
							}
							else
							{
								ViewBag.CurrentRoundStartDate = "No existe vuelta de supervisión abierta";
							}
						}

						return View(model);
					}
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpPost]
		public IActionResult Edit(SupervisionSummaryViewModel model)
		{
			var result = CheckSessionAndPermission(3);
			if (result != null) return result;

			return View(model);
		}

		[HttpGet]
		public JsonResult GetMakes(int yearId)
		{
			var makes = _commonData.GetMakesByYear(yearId).ToList();

			return Json(makes);
		}

		[HttpGet]
		public JsonResult GetModels(int yearId, string make)
		{
			var models = _commonData.GetModelsByYearAndMake(yearId, make).ToList();

			return Json(models);
		}

		[HttpPost]
		[RequestSizeLimit(20_000_000)]
		[RequestFormLimits(MultipartBodyLengthLimit = 20_000_000)]
		public async Task<IActionResult> SaveFiles(IFormFile file, string stateName, string driverIdentityDocument, string partnerNumber, string publicTransportGroupRif, string driverId, int driverPublicTransportGroupId)
		{
			var denied = CheckUploadPermission();
			if (denied != null) return denied;

			if (file?.Length > 0 &&
				!string.IsNullOrEmpty(stateName) &&
				!string.IsNullOrEmpty(driverIdentityDocument) &&
				!string.IsNullOrEmpty(partnerNumber) &&
				!string.IsNullOrEmpty(publicTransportGroupRif))
			{
				return await SaveTemporaryFileAsync(file, stateName, publicTransportGroupRif, $"{publicTransportGroupRif}-{driverPublicTransportGroupId}-supervision_temp", allowPdf: false);
			}

			return BadRequest("No se pudo subir el archivo.");
		}

		[HttpPost]
		public async Task<IActionResult> SaveSummaryFiles(IFormFile file, string stateName, string driverIdentityDocument, string partnerNumber, string publicTransportGroupRif)
		{
			var denied = CheckUploadPermission();
			if (denied != null) return denied;

			if (file?.Length > 0 &&
				!string.IsNullOrEmpty(stateName) &&
				!string.IsNullOrEmpty(driverIdentityDocument) &&
				!string.IsNullOrEmpty(partnerNumber) &&
				!string.IsNullOrEmpty(publicTransportGroupRif))
			{
				return await SaveTemporaryFileAsync(file, stateName, publicTransportGroupRif, $"{publicTransportGroupRif}-resumen_supervision_temp", allowPdf: true);
			}

			return BadRequest("No se pudo subir el archivo.");
		}

		// Same access needed to save the form. The text is shown by the upload control, so it does not redirect to the login.
		private IActionResult? CheckUploadPermission()
		{
			int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");

			if (securityGroupId == null)
				return StatusCode(StatusCodes.Status401Unauthorized, "Su sesión ha expirado. Inicie sesión nuevamente.");

			if (securityGroupId != 1 && !_security.IsTotalAccess(3))
				return StatusCode(StatusCodes.Status403Forbidden, "No tiene permisos para subir archivos.");

			return null;
		}

		// Common to SaveFiles and SaveSummaryFiles: the file waits in a temporary folder until the form is saved
		private async Task<IActionResult> SaveTemporaryFileAsync(IFormFile file, string stateName, string publicTransportGroupRif, string temporaryFolderName, bool allowPdf)
		{
			if (!UploadedFile.IsSafeFolderName(stateName) || !UploadedFile.IsSafeFolderName(publicTransportGroupRif))
				return BadRequest("Los datos de la organización no son válidos.");

			using var memoryStream = new MemoryStream();
			await file.CopyToAsync(memoryStream);
			memoryStream.Position = 0;

			var extension = await UploadedFile.GetSafeExtensionAsync(memoryStream, allowPdf);

			if (extension == null)
			{
				return BadRequest(allowPdf
					? "El archivo no es una imagen (JPG, PNG, GIF o WEBP) ni un PDF válido."
					: "El archivo no es una imagen válida (JPG, PNG, GIF o WEBP).");
			}

			var stateFolderPath = Path.Combine(_configuration["FtpSettings:BaseUrl"]!, stateName.ToUpper().Trim()).Replace("\\", "/");
			var subFolderPath = $"{stateFolderPath}/{temporaryFolderName}";

			try
			{
				if (!await _fileStorage.FolderExistsAsync(stateFolderPath))
					await _fileStorage.CreateFolderAsync(stateFolderPath);

				if (!await _fileStorage.FolderExistsAsync(subFolderPath))
					await _fileStorage.CreateFolderAsync(subFolderPath);

				await _fileStorage.UploadFileAsync(memoryStream, subFolderPath, $"{Guid.NewGuid()}{extension}");

				return Ok(new { message = "Archivo cargado exitosamente" });
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Error al guardar el archivo: {ex.Message}");
				return BadRequest("No se pudo guardar el archivo. Intente nuevamente.");
			}
		}

		public async Task<JsonResult> DeleteAllSupervisionPictures(string stateName, string publicTransportGroupRif, int partnerNumber, int publicTransportGroupId, int driverId, int driverPublicTransportGroupId)
		{
			if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
			{
				if (!UploadedFile.IsSafeFolderName(stateName) || !UploadedFile.IsSafeFolderName(publicTransportGroupRif))
					return Json("ERROR");

				var baseFolder = _configuration["FtpSettings:BaseUrl"];
				var newFolderName = $"{stateName.ToUpper().Trim()}";
				var stateFolderPath = Path.Combine(baseFolder, newFolderName).Replace("\\", "/");
				var subFolderName = $"{publicTransportGroupRif}-{driverPublicTransportGroupId}-supervision_temp";
				var subFolderPath = Path.Combine(stateFolderPath, subFolderName).Replace("\\", "/");

				await _fileStorage.DeleteFilesInFolderAsync(subFolderPath);

				return Json("OK");
			}

			return Json("ERROR");
		}

		// Deletes one saved picture of a unit: the file and its row. The folder comes from the database, never from the browser.
		[HttpPost]
		public async Task<JsonResult> DeleteSupervisionPicture(int supervisionPictureId)
		{
			const string noPermission = "No tiene permisos para eliminar esta imagen.";

			try
			{
				if (CheckSessionAndPermission(3) != null)
					return Json(new { success = false, message = noPermission });

				int securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId") ?? 0;
				int securityUserId = HttpContext.Session.GetInt32("SecurityUserId") ?? 0;

				// Same access needed to save the supervision: who deletes a picture must be able to add the new one
				if (securityGroupId != 1 && !_security.IsTotalAccess(3))
					return Json(new { success = false, message = noPermission });

				var picture = _supervision.GetPictureById(supervisionPictureId);

				if (picture == null)
					return Json(new { success = false, message = "La imagen ya no existe. Actualice la página." });

				var ptg = _publicTransportGroup.GetPublicTransportGroupById(picture.PublicTransportGroupId);

				if (ptg.PublicTransportGroupId == 0)
					return Json(new { success = false, message = "No se encontró la organización de la imagen." });

				// Module 6: access to every state
				if (securityGroupId != 1 && !_security.GroupHasAccessToModule(securityGroupId, 6) && ptg.StateId != HttpContext.Session.GetInt32("StateId"))
					return Json(new { success = false, message = noPermission });

				if (!_supervision.IsUserSupervisingPublicTransportGroup(securityUserId, picture.PublicTransportGroupId) && !_security.GroupHasAccessToModule(securityGroupId, 28))
					return Json(new { success = false, message = "Esta organización está siendo supervisada por otro supervisor." });

				if (_supervision.IsSupervisionSummaryDoneByPtgId(picture.PublicTransportGroupId) && !_security.GroupHasAccessToModule(securityGroupId, 19))
					return Json(new { success = false, message = noPermission });

				var fileName = Path.GetFileName(picture.VehicleImageUrl ?? string.Empty);

				// The file goes first: if anything fails, the picture is still in the list and can be deleted again
				if (!string.IsNullOrEmpty(fileName))
				{
					var picturesFolderPath = $"{_configuration["FtpSettings:BaseUrl"]}/{ptg.StateName!.ToUpper().Trim()}/{ptg.PublicTransportGroupRif!.Trim()}-{picture.DriverId}-supervision";

					await _fileStorage.DeleteFileAsync($"{picturesFolderPath}/{fileName}");
				}

				_supervision.DeletePictureById(supervisionPictureId);
				_security.AddLogbook(supervisionPictureId, true, $"imagen de supervisión {fileName} - organización: {ptg.PTGCompleteName} - RIF: {ptg.PublicTransportGroupRif} - código socio: {picture.PartnerNumber}");

				return Json(new { success = true });
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Error al eliminar la imagen {supervisionPictureId}: {ex.Message}");
				return Json(new { success = false, message = "No se pudo eliminar la imagen. Intente nuevamente." });
			}
		}

		// Address of a stored picture. Works with or without a final slash in FtpSettings:BaseUrl and BaseImagesUrl
		private string PictureUrl(string folderPath, string fileName)
		{
			var relativePath = folderPath[_configuration["FtpSettings:BaseUrl"]!.Length..].TrimStart('/');

			return $"{_configuration["FtpSettings:BaseImagesUrl"]!.TrimEnd('/')}/{relativePath}/{fileName}";
		}

		// A disk error is not hidden: it reaches the caller, so the supervision is not saved without its pictures
		private async Task<List<SupervisionPictures>> SupervisionPictureUrl(string stateName, string publicTransportGroupRif, int driverIdentityDocument, int partnerNumber, int driverId, int ptgMode, int publicTransportGroupId)
		{
			var baseFolder = _configuration["FtpSettings:BaseUrl"];

			var newFolderName = $"{stateName.ToUpper().Trim()}";
			var stateFolderPath = $"{baseFolder}/{newFolderName}";
			var subFolderName = $"{publicTransportGroupRif}-{driverId}-supervision_temp";
			var subFinalFolderName = $"{publicTransportGroupRif}-{driverId}-supervision";
			var subFolderPath = $"{stateFolderPath}/{subFolderName}";
			var finalFolderPath = $"{stateFolderPath}/{subFinalFolderName}";

			var images = new List<SupervisionPictures>();

			// Paso 1.0: Verificar si la carpeta del estado existe antes de crearla
			if (!await _fileStorage.FolderExistsAsync(stateFolderPath))
			{
				await _fileStorage.CreateFolderAsync(stateFolderPath);
			}

			// Paso 1: Verificar si la carpeta destino existe antes de crearla
			if (!await _fileStorage.FolderExistsAsync(finalFolderPath))
			{
				await _fileStorage.CreateFolderAsync(finalFolderPath);
			}

			// Paso 2: Obtener lista de archivos
			var fileList = await _fileStorage.ListFilesAsync(subFolderPath);
			if (fileList.Count == 0) return images;

			// Pictures required: 3 for moto taxi (mode 4), 5 for the other modes (taxi included)
			int requiredPictures = ptgMode == 4 ? 3 : 5;
			var currentFileList = await _fileStorage.ListFilesAsync(finalFolderPath);

			var replacedFileList = new List<string>();

			if (fileList.Count >= requiredPictures)
			{
				// A full set was uploaded: it replaces the current pictures
				replacedFileList = currentFileList;
				fileList = fileList.Take(requiredPictures).ToList();
			}
			else
			{
				// Fewer pictures than the full set: they are added to the current ones (which are kept),
				// without going over the required number
				int room = Math.Max(0, requiredPictures - currentFileList.Count);
				fileList = fileList.Take(room).ToList();
			}

			// Paso 3: Transferir archivos a la carpeta final
			var transferTasks = fileList.Select(fileName =>
				_fileStorage.TransferFileAsync($"{subFolderPath}/{fileName}", $"{finalFolderPath}/{fileName}"));
			await Task.WhenAll(transferTasks); // Transferencias en paralelo

			// The replaced pictures are deleted only once the new ones are in place
			foreach (var fileName in replacedFileList)
			{
				await _fileStorage.DeleteFileAsync($"{finalFolderPath}/{fileName}");
			}

			// Paso 4: Eliminar archivos de la carpeta temporal
			await _fileStorage.DeleteFilesInFolderAsync(subFolderPath);

			// Paso 5: Registrar imágenes. Order: the pictures the vehicle already had (in their saved order) first,
			// then the ones just added, so a new picture is always the last of the list
			var finalFileNames = await _fileStorage.ListFilesAsync(finalFolderPath);
			var previousOrder = (_supervision.GetPicturesByPTGIdAndDriverPublicTransportGroupId(publicTransportGroupId, driverId) ?? new List<SupervisionPictures>())
				.Select(p => Path.GetFileName(p.VehicleImageUrl ?? string.Empty))
				.ToList();

			var orderedFileNames = previousOrder.Where(finalFileNames.Contains)
				.Concat(fileList.Where(finalFileNames.Contains))
				.Concat(finalFileNames)
				.Distinct()
				.ToList();

			foreach (var fileName in orderedFileNames)
			{
				var filePath = PictureUrl(finalFolderPath, fileName);
				images.Add(new SupervisionPictures { VehicleImageUrl = filePath });
			}

			return images;
		}

		private async Task<List<SupervisionSummaryPictures>> SupervisionSummaryPictureUrlAsync(string stateName, string publicTransportGroupRif)
		{
			int? stateId = HttpContext.Session.GetInt32("StateId");
			var baseFolder = _configuration["FtpSettings:BaseUrl"];

			var newFolderName = $"{stateName.ToUpper().Trim()}";
			var stateFolderPath = $"{baseFolder}/{newFolderName}";
			var subFolderName = $"{publicTransportGroupRif}-resumen_supervision_temp";
			var subFinalFolderName = $"{publicTransportGroupRif}-resumen_supervision";
			var supervisionFolderName = "RESUMEN_DE_SUPERVISION";
			var roundFolderName = string.Empty;
			var subFolderPath = $"{stateFolderPath}/{subFolderName}";
			var finalFolderPath = $"{stateFolderPath}/{subFinalFolderName}";
			var images = new List<SupervisionSummaryPictures>();

			roundFolderName = $"VUELTA_{_supervision.GetActiveSupervisionRoundByStateId((int)stateId).SupervisionRoundStartDate.ToString("MM-yyyy")}";

			// Verificar si la carpeta RESUMEN_DE_SUPERVISION existe antes de crearla
			if (!await _fileStorage.FolderExistsAsync($"{stateFolderPath}/{supervisionFolderName}"))
			{
				await _fileStorage.CreateFolderAsync($"{stateFolderPath}/{supervisionFolderName}");
			}

			// Verificar si la carpeta VUELTA existe antes de crearla
			if (!await _fileStorage.FolderExistsAsync($"{stateFolderPath}/{supervisionFolderName}/{roundFolderName}"))
			{
				await _fileStorage.CreateFolderAsync($"{stateFolderPath}/{supervisionFolderName}/{roundFolderName}");
			}

			finalFolderPath = $"{stateFolderPath}/{supervisionFolderName}/{roundFolderName}/{subFinalFolderName}";
			// Paso 1: Verificar si la carpeta destino existe antes de crearla
			if (!await _fileStorage.FolderExistsAsync(finalFolderPath))
			{
				await _fileStorage.CreateFolderAsync(finalFolderPath);
			}

			// Paso 2: Obtener lista de archivos
			var fileList = await _fileStorage.ListFilesAsync(subFolderPath);
			if (fileList.Count == 0) return images;

			// Paso 3: Transferir archivos a la carpeta final
			var transferTasks = fileList.Select(fileName =>
				_fileStorage.TransferFileAsync($"{subFolderPath}/{fileName}", $"{finalFolderPath}/{fileName}"));
			await Task.WhenAll(transferTasks);

			// Paso 4: Registrar imágenes
			foreach (var fileName in await _fileStorage.ListFilesAsync(subFolderPath))
			{
				var filePath = PictureUrl(finalFolderPath, fileName);
				images.Add(new SupervisionSummaryPictures { SupervisionSummaryPictureUrl = filePath });
			}

			// Paso 5: Eliminar archivos de la carpeta temporal
			var deleteTasks = fileList.Select(fileName => _fileStorage.DeleteFileAsync($"{subFolderPath}/{fileName}"));
			await Task.WhenAll(deleteTasks);

			// Paso 6: Eliminar la carpeta temporal
			if (await _fileStorage.FolderExistsAsync(subFolderPath))
			{
				await _fileStorage.DeleteFolderAsync(subFolderPath);
			}

			return images;
		}

		public IActionResult CloseRound()
		{
			int? stateId = HttpContext.Session.GetInt32("StateId");
			ViewBag.RoundActive = _supervision.IsActiveSupervisionRoundByStateId((int)stateId);

			var currentRound = _supervision.GetActiveSupervisionRoundByStateId((int)stateId);

			if (currentRound != null)
			{
				ViewBag.CurrentRoundStartDate = $"{currentRound.SupervisionRoundStartDate.ToString("MMMM").ToUpper()} {currentRound.SupervisionRoundStartDate.ToString("yyyy")}";
			}
			else
			{
				ViewBag.CurrentRoundStartDate = "No existe vuelta de supervisión abierta";
			}

			ViewBag.RoundMessage = ViewBag.RoundActive ? $"Vuelta {ViewBag.CurrentRoundStartDate}" : "No existe vuelta de supervisión abierta";
			ViewBag.SecurityGroupId = (int)HttpContext.Session.GetInt32("SecurityGroupId");
			ViewBag.ModulesInGroup = _security.GetModulesByGroupId(ViewBag.SecurityGroupId);

			return View();
		}

		public IActionResult CloseSupervisionRound(string supervisionRoundEndDescription)
		{
			int? stateId = HttpContext.Session.GetInt32("StateId");
			var result = CheckSessionAndPermission(24);
			if (result != null) return result;

			try
			{
				List<PublicTransportGroupViewModel> ptgStatistics = new();
				List<PublicTransportGroupViewModel> partnerstatistics = new();
				var currentRound = _supervision.GetActiveSupervisionRoundByStateId((int)stateId);

				if (currentRound != null)
				{
					ptgStatistics = _publicTransportGroup.GetAllStatisticsByStateId((int)stateId);
					partnerstatistics = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);

					SupervisionRoundModel model = new SupervisionRoundModel
					{
						StateId = (int)stateId,
						SupervisionRoundId = currentRound.SupervisionRoundId,
						SupervisionRoundEndDate = DateTime.Now,
						SupervisionRoundEndDescription = supervisionRoundEndDescription.ToUpper(),
						SupervisionRoundStatus = false,
						TotalPTG = ptgStatistics.FirstOrDefault().TotalPTGInState,
						TotalPartners = ptgStatistics.FirstOrDefault().TotalAddedPartners,
						TotalSupervisedDrivers = partnerstatistics.FirstOrDefault().TotalSupervisedDrivers,
						TotalWorkingVehicles = partnerstatistics.FirstOrDefault().TotalWorkingVehicles,
						TotalNotInOperationVehicles = partnerstatistics.FirstOrDefault().TotalNotWorkingVehicles,
						TotalAbsentDrivers = partnerstatistics.FirstOrDefault().TotalDriverNotInPerson,
						TotalPartersWithoutVehicle = partnerstatistics.FirstOrDefault().TotalWithoutVehicle,
						TotalShowedUpDrivers = partnerstatistics.FirstOrDefault().TotalShowedUpDrivers,
					};

					_supervision.CloseRound(model);

					TempData["SuccessMessage"] = "Datos actualizados correctamente";

					return RedirectToAction("Index");
				}
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}

			TempData["SuccessMessage"] = "No existe vuelta de supervisión abierta";

			return RedirectToAction("Index");
		}

		// N/D and N/A (any case) are placeholders, not real values: they are never compared
		private static string NormalizeVehicleIdentifier(string? value)
		{
			var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();

			return System.Text.RegularExpressions.Regex.IsMatch(normalized, @"^N\s*/\s*[DA]$") ? string.Empty : normalized;
		}

		// Temporarily disabled: when false, a body serial or engine serial already used by another vehicle is not reported and does not block saving.
		// The code below stays in place; set it to true to check the serials again.
		private const bool CheckDuplicatedSerials = false;

		// Returns null when no other vehicle uses the same identifiers, otherwise the message with where that vehicle is.
		// The NIV is only checked for organizations with ModeId 1, 2, 5 or 6; the serials are checked for every mode.
		// Soft NIV (VIN) format check: letters and numbers only, no I, O or Q, at least 4 characters. Returns a message or null
		private static string? GetNivFormatError(string? niv)
		{
			var value = niv?.Trim() ?? string.Empty;

			if (!System.Text.RegularExpressions.Regex.IsMatch(value, "^[A-Za-z0-9]+$"))
			{
				return "El NIV solo puede contener letras y números, sin espacios ni guiones.";
			}

			if (value.IndexOfAny(new[] { 'I', 'O', 'Q', 'i', 'o', 'q' }) >= 0)
			{
				return "El NIV no puede contener las letras I, O ni Q (se confunden con 1 y 0).";
			}

			if (value.Length > 17)
			{
				return "El NIV no puede tener más de 17 caracteres.";
			}

			if (value.Length < 4)
			{
				return "El NIV es demasiado corto, normalmente tiene 17 caracteres (mínimo 4).";
			}

			return null;
		}

		// Body and engine serials: letters and numbers only, at most 20 characters. Returns a message or null
		private static string? GetSerialFormatError(string? serial, string label)
		{
			var value = serial?.Trim() ?? string.Empty;

			if (!System.Text.RegularExpressions.Regex.IsMatch(value, "^[A-Za-z0-9]+$"))
			{
				return $"El serial de {label} solo puede contener letras y números, sin espacios ni caracteres especiales.";
			}

			if (value.Length > 20)
			{
				return $"El serial de {label} no puede tener más de 20 caracteres.";
			}

			return null;
		}

		private string? FindDuplicatedVehicleIdentifier(int driverId, int modeId, string? niv, string? bodySerialNumber, string? engineSerialNumber)
		{
			var nivValue = new[] { 1, 2, 5, 6 }.Contains(modeId) ? NormalizeVehicleIdentifier(niv) : string.Empty;
			var bodyValue = CheckDuplicatedSerials ? NormalizeVehicleIdentifier(bodySerialNumber) : string.Empty;
			var engineValue = CheckDuplicatedSerials ? NormalizeVehicleIdentifier(engineSerialNumber) : string.Empty;

			var others = _supervision.RegisteredVehicleIdentifiers(nivValue, bodyValue, engineValue)
				.Where(x => x.DriverId != driverId)
				.ToList();

			if (!others.Any()) return null;

			string Where(PublicTransportGroupViewModel v) =>
				$"asignado al vehículo placa {v.Plate} del asociado {v.DriverFullName} organización {v.PTGCompleteName} estado {v.StateName?.ToUpper()}";

			var messages = new List<string>();

			var byNiv = nivValue != string.Empty ? others.FirstOrDefault(x => NormalizeVehicleIdentifier(x.Niv) == nivValue) : null;
			if (byNiv != null) messages.Add($"El NIV {nivValue} ya está {Where(byNiv)}.");

			var byBody = bodyValue != string.Empty ? others.FirstOrDefault(x => NormalizeVehicleIdentifier(x.BodySerialNumber) == bodyValue) : null;
			if (byBody != null) messages.Add($"El serial de carrocería {bodyValue} ya está {Where(byBody)}.");

			var byEngine = engineValue != string.Empty ? others.FirstOrDefault(x => NormalizeVehicleIdentifier(x.EngineSerialNumber) == engineValue) : null;
			if (byEngine != null) messages.Add($"El serial de motor {engineValue} ya está {Where(byEngine)}.");

			return messages.Any() ? string.Join("\n", messages) : null;
		}

		// paramValue1 = DriverId, paramValue2 = ModeId of the organization
		public JsonResult CheckExistingVehicleIdentifiers(int paramValue1, int paramValue2, string? niv, string? bodySerial, string? engineSerial, bool withVehicle)
		{
			var result = CheckSessionAndPermission(3);
			if (result != null) return Json("ERROR");

			if (!withVehicle) return Json("OK");

			return Json(FindDuplicatedVehicleIdentifier(paramValue1, paramValue2, niv, bodySerial, engineSerial) ?? "OK");
		}

		public JsonResult CheckExistingPlate(int paramValue1, string paramValue2)
		{
			var returnResult =  string.IsNullOrEmpty(paramValue2) ? "OK" : "ERROR";
			var result = CheckSessionAndPermission(3);
			if (result != null) return Json("ERROR");

			if (!string.IsNullOrEmpty(paramValue2))
			{
				var existingPlate = _supervision.RegisteredPlate(paramValue2);
				if (existingPlate.Any())
				{
					if (!existingPlate.Where(x => x.DriverId == paramValue1).Any())
					{
						return Json($"El número de placa {paramValue2} ya está asignado al asociado {existingPlate.FirstOrDefault().DriverFullName} organización {existingPlate.FirstOrDefault().PTGCompleteName} estado {existingPlate.FirstOrDefault().StateName.ToUpper()}.");
					}
				}

				//Esto esta en espera de que se avance mas con la supervision 22-10-2025
				//var plateRule = _commonData.GetCommonDataValueByName("ValidPlateRule");

				//if (plateRule != null)
				//{
				//	string regexPlatePattern = plateRule.CommonDataValue;

				//	Regex regexPlate = new Regex(regexPlatePattern);

				//	if (!regexPlate.IsMatch(paramValue2))
				//	{
				//		return Json($"El número de placa {paramValue2} debe tener un formato válido.");
				//	}
				//}

				return Json("OK");
			}

			return Json(returnResult);
		}

		public IActionResult PublicTransportGroupList()
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				List<PublicTransportGroupViewModel> model = new();

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
				{
					model = _publicTransportGroup.GetAllBySupervisedDriversAndStateIdAndNotSummaryAdded((int)stateId);
				}
				else
				{
					model = _publicTransportGroup.GetAllBySupervisedDriversAndNotSummaryAdded();
				}

				return View(model);
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		public async Task<IActionResult> AddSummaryAsync(int publicTransportGroupId)
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
				int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
				ViewBag.IsTotalAccess = false;

				if (!_supervision.IsUserSupervisingPublicTransportGroup((int)securityUserId, publicTransportGroupId))
				{
					return RedirectToAction("PublicTransportGroupList");
				}

				var ptg = _publicTransportGroup.GetPublicTransportGroupById(publicTransportGroupId);
					
				if (ptg != null) 
				{
					var baseFolder = _configuration["FtpSettings:BaseUrl"];
					string stateName = ptg.StateName;
					var tempFolderName = $"{ptg.PublicTransportGroupRif}-resumen_supervision_temp";
					string tempFolderPath = Path.Combine(baseFolder, stateName.ToUpper().Trim(), tempFolderName).Replace("\\", "/");

					await _fileStorage.DeleteFilesInFolderAsync(tempFolderPath);

					var model = new SupervisionSummaryViewModel
					{
						PublicTransportGroupId = publicTransportGroupId,
						PTGCompleteName = ptg.PTGCompleteName,
						PublicTransportGroupRif = ptg.PublicTransportGroupRif,
						StateName = ptg.StateName,
						SupervisionDate = DateTime.Now,
						SecurityUserId = (int)HttpContext.Session.GetInt32("SecurityUserId"),
						StateId = ptg.StateId
					};

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

					if (securityGroupId != 1)
					{
						if(_security.IsTotalAccess(3) || _security.IsUpdateAccess(3))
						{
							ViewBag.IsTotalAccess = true;
						}
					}
					else
					{

						ViewBag.IsTotalAccess = true;
					}

					return View(model);
				}

				return RedirectToAction("PublicTransportGroupList");
			}

			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpPost]
		public async Task<IActionResult> AddSummary(SupervisionSummaryViewModel model)
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				int supervisionSummaryId = 0;
				int supervisionSummaryIdExisting = 0;
				int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
				int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");

				if (_security.IsTotalAccess(3) || securityGroupId == 1)
				{
					supervisionSummaryIdExisting = _supervision.IsSupervisionSummaryDoneByRIF(model.PublicTransportGroupRif);

					model.Pictures = await SupervisionSummaryPictureUrlAsync(model.StateName, model.PublicTransportGroupRif);

					model.SupervisionSummaryId = supervisionSummaryIdExisting;					

					supervisionSummaryId = _supervision.AddOrEditSummary(model);

					if (supervisionSummaryId > 0 || supervisionSummaryIdExisting > 0)
					{
						return RedirectToAction("PublicTransportGroupList");
					}
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		public IActionResult EditSummary(int supervisionSummaryId, int publicTransportGroupId)
		{
			var result = CheckSessionAndPermission(3);
			if (result != null) return result;

			int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
			int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
			ViewBag.IsTotalAccess = false;
			ViewBag.DeleteSummary = false;

			if (securityGroupId > 2)
			{
				if (!_supervision.IsUserSupervisingPublicTransportGroup((int)securityUserId, publicTransportGroupId))
				{
					return RedirectToAction("SummaryList");
				}
			}

			var model = _supervision.GetSupervisionSummaryById(supervisionSummaryId);

			if (securityGroupId != 1)
			{
				if (_security.IsTotalAccess(3) || _security.IsUpdateAccess(3))
				{
					ViewBag.IsTotalAccess = true;

					if (_security.GroupHasAccessToModule((int)securityGroupId, 29))
					{
						ViewBag.DeleteSummary = true;
					}
				}
			}
			else
			{
				ViewBag.IsTotalAccess = true;
				ViewBag.DeleteSummary = true;
			}

			return View(model);
		}

		[HttpPost]
		public async Task<IActionResult> EditSummary(IFormCollection form, SupervisionSummaryViewModel model, string actionType)
		{
			var result = CheckSessionAndPermission(3);
			if (result != null) return result;

			int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
			int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");

			if (_security.IsTotalAccess(3) || securityGroupId == 1)
			{
				if (actionType == "delete")
				{
					return await DeleteSummary(model.SupervisionSummaryId);
				}

				List<SupervisionSummaryPictures> pictures = new List<SupervisionSummaryPictures>();
				// TODO FIX THIS
				foreach (var key in form.Keys)
				{
					if (key.StartsWith("Pictures["))
					{
						foreach (var value in form[key])
						{
							pictures.Add(new SupervisionSummaryPictures { SupervisionSummaryPictureUrl = value });
						}
					}
				}

				if (pictures.Any())
				{
					model.Pictures.AddRange(pictures);
				}

				_supervision.AddOrEditSummary(model);

				TempData["SuccessMessage"] = "Datos actualizados correctamente";

				return RedirectToAction("PublicTransportGroupList");
			}

			return RedirectToAction("Login", "Security");
		}

		// Private on purpose: it has no address of its own, it is only reached from the EditSummary form
		private async Task<IActionResult> DeleteSummary(int supervisionSummaryId)
		{
			// Module 29: delete summaries
			if (CheckSessionAndPermission(29) != null) return RedirectToAction("SummaryList");

			var summaryData = _supervision.GetSupervisionSummaryById(supervisionSummaryId);

			// The id comes from the browser: the summary must exist and be one that this user can manage
			if (summaryData == null || summaryData.SupervisionSummaryId == 0 || !CanManageSummary(summaryData))
				return RedirectToAction("SummaryList");

			var summaryFolderName = string.Empty;
			string filesFolderPath = string.Empty;

			if (summaryData != null)
			{
				var baseFolder = _configuration["FtpSettings:BaseUrl"];
				var stateName = summaryData.StateName.ToUpper();
				var summaryParentFolderName = "RESUMEN_DE_SUPERVISION";
				summaryFolderName = $"{summaryData.PublicTransportGroupRif}-resumen_supervision";

				if (summaryData.Pictures.Any())
				{
					if (summaryData.Pictures.Any(p =>
						!string.IsNullOrEmpty(p.SupervisionSummaryPictureUrl) &&
						p.SupervisionSummaryPictureUrl.Contains(summaryParentFolderName)))
					{
						string url = summaryData.Pictures
							.FirstOrDefault(p => !string.IsNullOrEmpty(p.SupervisionSummaryPictureUrl))?
							.SupervisionSummaryPictureUrl;

						if (!string.IsNullOrEmpty(url))
						{
							var match = Regex.Match(url, @"RESUMEN_DE_SUPERVISION/VUELTA_\d{2}-\d{4}");
							if (match.Success)
							{
								filesFolderPath = Path.Combine(
									baseFolder,
									stateName.ToUpper().Trim(),
									match.Value,
									summaryFolderName
								).Replace("\\", "/");
							}
						}
					}
				}

				if (!string.IsNullOrEmpty(filesFolderPath))
				{
					await _fileStorage.DeleteFilesInFolderAsync(filesFolderPath);
				}

				_supervision.DeleteSupervisionSummaryById(supervisionSummaryId);
			}

			return RedirectToAction("SummaryList");
		}

		// Same rules as the summary list (state) and as opening the summary (supervisor)
		private bool CanManageSummary(SupervisionSummaryViewModel summary)
		{
			int securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId") ?? 0;
			int securityUserId = HttpContext.Session.GetInt32("SecurityUserId") ?? 0;

			if (securityGroupId == 1) return true;

			// Module 6: access to every state
			if (!_security.GroupHasAccessToModule(securityGroupId, 6) && summary.StateId != HttpContext.Session.GetInt32("StateId"))
				return false;

			return securityGroupId <= 2 || _supervision.IsUserSupervisingPublicTransportGroup(securityUserId, summary.PublicTransportGroupId);
		}

		public IActionResult SummaryList()
		{
			try
			{
				var result = CheckSessionAndPermission(3);
				if (result != null) return result;

				List<SupervisionSummaryViewModel> model = new();
				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
				{
					model = _supervision.GetSupervisionSummaryByStateId((int)stateId);
				}
				else
				{
					model = _supervision.GetAllSupervisionSummary();
				}

				return View(model);
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpGet]
		public JsonResult CheckPermission(int publicTransportGroupId)
		{
			int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
			int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
			bool hasPermission = true;
			bool summaryDone = false;

			hasPermission = _supervision.IsUserSupervisingPublicTransportGroup((int)securityUserId, publicTransportGroupId);

			if (!hasPermission)
			{
				if (!_security.GroupHasAccessToModule((int)securityGroupId, 28))
				{
					return Json(new { hasPermission, message = "Esta organización está siendo supervisada por otro supervisor." });
				}
			}

			summaryDone = _supervision.IsSupervisionSummaryDoneByPtgId(publicTransportGroupId);

			if (summaryDone)
			{
				if(!_security.GroupHasAccessToModule((int)securityGroupId, 19))
				{
					hasPermission = false;
					return Json(new { hasPermission, message = "Esta organización tiene realizado el resumen de supervisión, no pueden modificarse sus unidades." });
				}
			}

			return Json(new { hasPermission, message = "" });
		}

		[HttpGet]
		public JsonResult CheckPermissionSummary(int publicTransportGroupId)
		{
			int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
			int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
			bool hasPermission = true;

			if(securityGroupId > 2)
			{
				hasPermission = _supervision.IsUserSupervisingPublicTransportGroup((int)securityUserId, publicTransportGroupId);

				if (!hasPermission)
				{
					return Json(new { hasPermission, message = "Esta organización está siendo supervisada por otro supervisor." });
				}
			}

			return Json(new { hasPermission, message = "" });
		}

		[HttpGet]
		public JsonResult CheckValidRound(int stateId, int month, int year)
		{
			bool invalidMonth = true;

			invalidMonth = _supervision.IsActiveSupervisionRoundByStateMonthAndYear((int)stateId, month, year);

			if (invalidMonth)
			{
				return Json(new { invalidMonth, message = $"Esta vuelta de supervisión {month} - {year} está activa" });
			}

			invalidMonth = _supervision.IsFinishedSupervisionRoundByStateMonthAndYear((int)stateId, month, year);

			if (invalidMonth)
			{
				return Json(new { invalidMonth, message = $"Esta vuelta de supervisión {month} - {year} está finalizada" });
			}

			return Json(new { invalidMonth, message = "" });
		}

		private void PopulateViewBagForSupervision()
		{
			ViewBag.DriverWithVehicle = new SelectList(_commonData.GetYesNo(), "YesNoId", "YesNoName");
			ViewBag.WorkingVehicle = new SelectList(_commonData.GetYesNo(), "YesNoId", "YesNoName");
			ViewBag.InPerson = new SelectList(_commonData.GetYesNo(), "YesNoId", "YesNoName");
			ViewBag.Years = new SelectList(_commonData.GetYears(), "YearId", "YearName");
			ViewBag.Passengers = new SelectList(_commonData.GetPassengers(), "PassengerId", "Passengers");
			ViewBag.Rims = new SelectList(_commonData.GetRims(), "RimId", "RimName");
			ViewBag.Wheels = new SelectList(_commonData.GetWheels(), "WheelId", "Wheels");
			ViewBag.FuelTypes = new SelectList(_commonData.GetFuelTypes(), "FuelTypeId", "FuelTypeName");
			ViewBag.TankCapacity = new SelectList(_commonData.GetTankCapacity(), "TankCapacityId", "TankCapacity");
			ViewBag.Batteries = new SelectList(_commonData.GetBatteries(), "BatteryId", "BatteryName");
			ViewBag.NumberOfBatteries = new SelectList(_commonData.GetNumberOfBatteries(), "BatteriesId", "Batteries");
			ViewBag.MotorOil = new SelectList(_commonData.GetMotorOil(), "MotorOilId", "MotorOilName");
			ViewBag.OilLitters = new SelectList(_commonData.GetOilLitters(), "OilLittersId", "OilLitters");
			ViewBag.FailureType = new SelectList(_commonData.GetFailureType(), "FailureTypeId", "FailureTypeName");
			ViewBag.FingerprintProblem = new SelectList(_commonData.GetYesNo(), "YesNoId", "YesNoName");
		}

		private IActionResult? CheckSessionAndPermission(int requiredModuleId)
		{
			var securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");

			if (securityGroupId == null)
				return RedirectToAction("Login", "Security");

			if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, requiredModuleId))
				return RedirectToAction("Login", "Security");

			return null;
		}

		public async Task<IActionResult> ExportSupervisionDetail()
		{
			try
			{
				if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					return RedirectToAction("Login", "Security");
				}

				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				var currentRound = _supervision.GetActiveSupervisionRoundByStateId((int)stateId);

				if(currentRound == null)
				{
					return RedirectToAction("Error", "Home", new { errorMessage = "No existe vuelta de supervisión abierta" });
				}

				if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 4))
				{
					return RedirectToAction("Login", "Security");
				}

				int idParam = 0;
				if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
				{
					idParam = (int)stateId;
				}

				var content = await _excelExporter.GenerateExcelSupervisionDetailAsync(idParam);

				return File(content,
							"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
							$"Supervisiones_Vuelta_{currentRound.SupervisionRoundStartDate.ToString("MM-yyyy")}_{DateTime.Now:yyyyMMdd}.xlsx");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		private bool IsPartnerWithSupervisedVehicle(int supervisionId, int? vehicleDataId)
		{
			return supervisionId > 0 && vehicleDataId > 0 || vehicleDataId != null;
		}
	}
}
