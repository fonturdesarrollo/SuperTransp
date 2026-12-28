using ClosedXML.Excel;
using DocumentFormat.OpenXml.EMMA;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Options;
using SuperTransp.Core;
using SuperTransp.Models;
using System.ComponentModel;
using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Controllers
{
	public class ReportsController : Controller
	{
		// Module "Solo Dashboard": its groups land on Dashboard after login (Database/SecurityModule_solo_dashboard.sql)
		public const int DashboardOnlyModuleId = 42;

		private readonly ISupervision _supervision;
		private readonly ISecurity _security;
		private readonly IPublicTransportGroup _publicTransportGroup;
		private readonly IReport _report;
		private readonly IGeography _geography;
		private readonly IExcelExporter _excelExporter;
		private readonly IOptionsSnapshot<MaintenanceSettings> _settings;
		private readonly ICommonData _commonData;
		private readonly IDriver _driver;

		public ReportsController(ISupervision supervision, IPublicTransportGroup publicTransportGroup, ISecurity security,
			IReport report, IGeography geography, IExcelExporter excelExporter, IOptionsSnapshot<MaintenanceSettings> settings,
			ICommonData commonData, IDriver driver)
		{
			_security = security;
			_supervision = supervision;
			_publicTransportGroup = publicTransportGroup;
			_report = report;
			_geography = geography;
			_excelExporter = excelExporter;
			_settings = settings;
			_commonData = commonData;
			_driver = driver;
		}

		public IActionResult Index()
		{
			if (!string.IsNullOrEmpty(HttpContext.Session.GetString("FullName")) && HttpContext.Session.GetInt32("SecurityGroupId") != null)
			{
				if (HttpContext.Session.GetInt32("SecurityGroupId") != 1 && !_security.GroupHasAccessToModule((int)HttpContext.Session.GetInt32("SecurityGroupId"), 4))
				{
					return RedirectToAction("Login", "Security");
				}

				int? stateId = HttpContext.Session.GetInt32("StateId");
				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				List<GeographyViewModel> statisticsStates = new List<GeographyViewModel>();
				List<GeographyViewModel> movementsStates = new List<GeographyViewModel>();

				statisticsStates.Add(new GeographyViewModel
				{
					StateId = 0,
					StateName = "Todos los Estados"
				});

				movementsStates.Add(new GeographyViewModel
				{
					StateId = 0,
					StateName = "Todos los Estados"
				});

				statisticsStates.AddRange(_geography.GetAllStates());
				movementsStates.AddRange(_geography.GetAllStates());

				if (securityGroupId.HasValue)
				{
					if (securityGroupId != 1)
					{
						if (_security.GroupHasAccessToModule((int)securityGroupId, 6))
						{
							ViewBag.States = new SelectList(movementsStates, "StateName", "StateName");
							ViewBag.StatisticsStates = new SelectList(statisticsStates, "StateId", "StateName");
						}
						else
						{
							if (stateId.HasValue)
							{
								ViewBag.States = new SelectList(_geography.GetStateById((int)stateId), "StateName", "StateName");
								ViewBag.StatisticsStates = new SelectList(statisticsStates.Where(s=> s.StateId == (int)stateId), "StateId", "StateName");

								if (_security.IsTotalAccess(1) || _security.IsUpdateAccess(1))
								{
									ViewBag.IsTotalAccess = true;
								}
							}
						}
					}
					else
					{
						ViewBag.States = new SelectList(movementsStates, "StateName", "StateName");						
						ViewBag.StatisticsStates = new SelectList(statisticsStates, "StateId", "StateName");
					}
				}

				ViewBag.SecurityGroupId = (int)HttpContext.Session.GetInt32("SecurityGroupId");
				ViewBag.ModulesInGroup = _security.GetModulesByGroupId(ViewBag.SecurityGroupId);
				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
				ViewBag.SecurityGroupId = (int)HttpContext.Session.GetInt32("SecurityGroupId");
				ViewBag.UserStateId = (int)stateId;

				if (_settings.Value.IsActive)
				{
					ViewBag.MaintenanceMessage = _settings.Value.Message;
				}

				return View();
			}

			return RedirectToAction("Login", "Security");
		}

		public IActionResult PublicTransportGroupList()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 20)))
					{
						return RedirectToAction("Login", "Security");
					}

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

					return View();
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpGet]
		public IActionResult GetPublicTransportGroup()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 20)))
					{
						return RedirectToAction("Login", "Security");
					}

					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");
					List<PublicTransportGroupViewModel> ptgData = new List<PublicTransportGroupViewModel>();

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						ptgData = _publicTransportGroup.GetAllByStateId((int)stateId);
					}
					else
					{
						ptgData = _publicTransportGroup.GetAll();
					}

					var idsWithRoute = _publicTransportGroup.GetPublicTransportGroupIdsWithRoute();

					var list = ptgData.Select(ptg => new
					{
						nombre = ptg.PTGCompleteName,
						estado = ptg.StateName,
						modalidad = ptg.ModeName,
						rif = ptg.PublicTransportGroupRif,
						cupos = ptg.Partners,
						cargados = ptg.TotalDrivers,
						supervisados = ptg.TotalSupervisedDrivers,
						estatus = ptg.Partners == ptg.TotalSupervisedDrivers ? "SUPERVISADA" : "PENDIENTE",
						color = ptg.Partners == ptg.TotalSupervisedDrivers ? "green" : "red",
						id = ptg.PublicTransportGroupId,
						tieneRuta = idsWithRoute.Contains(ptg.PublicTransportGroupId),
						aplicaRuta = PublicTransportGroupViewModel.ModeHasRoute(ptg.ModeId)
					});

					return Json(new { data = list });
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return BadRequest(new { error = ex.Message });
			}
		}

		// Excel export of the organizations table (same scope as the list); one row per saved route.
		// "ids" is the comma-separated list of organizations currently shown in the table (empty = all of them).
		[HttpPost]
		public IActionResult ExportPublicTransportGroupList(string? ids)
		{
			try
			{
				if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					return RedirectToAction("Login", "Security");
				}

				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (securityGroupId is null ||
					(securityGroupId != 1 && !_security.GroupHasAccessToModule(securityGroupId.Value, 4)) ||
					(securityGroupId == 1 ? false : !_security.GroupHasAccessToModule(securityGroupId.Value, 20)))
				{
					return RedirectToAction("Login", "Security");
				}

				List<PublicTransportGroupViewModel> ptgData =
					(securityGroupId != 1 && !_security.GroupHasAccessToModule(securityGroupId.Value, 6))
						? _publicTransportGroup.GetAllByStateId(stateId ?? 0)
						: _publicTransportGroup.GetAll();

				var selectedIds = (ids ?? string.Empty)
					.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
					.Select(id => int.TryParse(id, out var value) ? value : 0)
					.Where(id => id > 0)
					.ToHashSet();

				if (selectedIds.Count > 0)
				{
					ptgData = ptgData.Where(ptg => selectedIds.Contains(ptg.PublicTransportGroupId)).ToList();
				}

				bool routesEnabled = _publicTransportGroup.RoutesEnabled;
				var routesByPtg = _publicTransportGroup.GetAllRoutesByPublicTransportGroupId();

				using (var workbook = new XLWorkbook())
				{
					var worksheet = workbook.Worksheets.Add("Organizaciones");

					var headers = new List<string> { "Nombre", "Estado", "Modalidad", "Rif", "Flota", "Cargados", "Supervisados", "Estatus" };

					if (routesEnabled)
					{
						headers.AddRange(new[] { "Ruta", "N° de ruta", "Inicio de la ruta", "Parada intermedia 1", "Parada intermedia 2", "Última parada", "Distancia (km)", "Duración (min)" });
					}

					for (int i = 0; i < headers.Count; i++)
					{
						worksheet.Cell(1, i + 1).Value = headers[i];
					}

					var headerRange = worksheet.Range(1, 1, 1, headers.Count);
					headerRange.Style.Font.Bold = true;
					headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;

					int row = 2;

					foreach (var ptg in ptgData)
					{
						var routes = routesByPtg.TryGetValue(ptg.PublicTransportGroupId, out var list) ? list : new List<PublicTransportGroupRouteViewModel>();
						bool appliesRoute = PublicTransportGroupViewModel.ModeHasRoute(ptg.ModeId);
						int rows = routesEnabled && appliesRoute && routes.Count > 0 ? routes.Count : 1;

						for (int r = 0; r < rows; r++)
						{
							worksheet.Cell(row, 1).Value = ptg.PTGCompleteName;
							worksheet.Cell(row, 2).Value = ptg.StateName;
							worksheet.Cell(row, 3).Value = ptg.ModeName;
							worksheet.Cell(row, 4).Value = ptg.PublicTransportGroupRif;
							worksheet.Cell(row, 5).Value = ptg.Partners;
							worksheet.Cell(row, 6).Value = ptg.TotalDrivers;
							worksheet.Cell(row, 7).Value = ptg.TotalSupervisedDrivers;
							worksheet.Cell(row, 8).Value = ptg.Partners == ptg.TotalSupervisedDrivers ? "SUPERVISADA" : "PENDIENTE";

							if (routesEnabled)
							{
								if (!appliesRoute)
								{
									worksheet.Cell(row, 9).Value = "N/A";
								}
								else if (routes.Count == 0)
								{
									worksheet.Cell(row, 9).Value = "Sin ruta";
								}
								else
								{
									var route = routes[r];
									worksheet.Cell(row, 9).Value = "Con ruta";
									worksheet.Cell(row, 10).Value = r + 1;
									worksheet.Cell(row, 11).Value = route.RouteStartName;
									worksheet.Cell(row, 12).Value = route.RouteMidPoint1;
									worksheet.Cell(row, 13).Value = route.RouteMidPoint2;
									worksheet.Cell(row, 14).Value = route.RouteEndName;
									worksheet.Cell(row, 15).Value = Math.Round(route.RouteDistanceMeters / 1000.0, 1);
									worksheet.Cell(row, 16).Value = Math.Round(route.RouteDurationSeconds / 60.0);
								}
							}

							row++;
						}
					}

					worksheet.Columns().AdjustToContents();
					worksheet.SheetView.FreezeRows(1);

					// Filter dropdown on every column header
					worksheet.Range(1, 1, row - 1, headers.Count).SetAutoFilter();

					using (var stream = new MemoryStream())
					{
						workbook.SaveAs(stream);

						return File(stream.ToArray(),
							"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
							$"Organizaciones_{DateTime.Now:yyyyMMdd}.xlsx");
					}
				}
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		[HttpGet]
		public IActionResult GetPublicTransportGroupRoute(int publicTransportGroupId)
		{
			try
			{
				if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					return Unauthorized();
				}

				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (securityGroupId is null ||
					(securityGroupId != 1 && !_security.GroupHasAccessToModule(securityGroupId.Value, 4)) ||
					(securityGroupId == 1 ? false : !_security.GroupHasAccessToModule(securityGroupId.Value, 20)))
				{
					return Unauthorized();
				}

				var ptg = _publicTransportGroup.GetPublicTransportGroupById(publicTransportGroupId);

				// Same scope as the list: users without national access only see organizations of their state
				bool hasNationalAccess = securityGroupId == 1 || _security.GroupHasAccessToModule(securityGroupId.Value, 6);

				if (!hasNationalAccess && ptg.StateId != stateId)
				{
					return Unauthorized();
				}

				if (!PublicTransportGroupViewModel.ModeHasRoute(ptg.ModeId) || ptg.Routes.Count == 0)
				{
					return NotFound(new { error = "La organización no tiene una ruta cargada." });
				}

				return Json(new
				{
					title = ptg.PTGCompleteName,
					routes = ptg.Routes.Select(route => new
					{
						startName = route.RouteStartName,
						startLat = route.RouteStartLat,
						startLng = route.RouteStartLng,
						endName = route.RouteEndName,
						endLat = route.RouteEndLat,
						endLng = route.RouteEndLng,
						midPoint1 = route.RouteMidPoint1,
						midPoint2 = route.RouteMidPoint2,
						geometry = route.RouteGeometry,
						distanceMeters = route.RouteDistanceMeters,
						durationSeconds = route.RouteDurationSeconds
					})
				});
			}
			catch (Exception ex)
			{
				return BadRequest(new { error = ex.Message });
			}
		}

		[HttpGet]
		public IActionResult PublicTransportGroupDriverList(int publicTransportGroupId)
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					if (HttpContext.Session.GetInt32("SecurityGroupId") != 1 && !_security.GroupHasAccessToModule((int)HttpContext.Session.GetInt32("SecurityGroupId"), 4))
					{
						return RedirectToAction("Login", "Security");
					}

					List<PublicTransportGroupViewModel> model = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session?.GetInt32("StateId");

					model = _supervision.GetDriverPublicTransportGroupByPtgId(publicTransportGroupId);				

					return View(model);
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		public IActionResult PublicTransportGroupStatisticsInState(int selectedStatisticsStateId)
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 22)))
					{
						return RedirectToAction("Login", "Security");
					}

					List<PublicTransportGroupViewModel> model = new();
					List<PublicTransportGroupViewModel> modelSupervised = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = 0;

					if (selectedStatisticsStateId != 0)
					{
						stateId = selectedStatisticsStateId;
					}

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						model = _publicTransportGroup.GetAllStatisticsByStateId((int)stateId);
						modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
					}
					else
					{
						if(selectedStatisticsStateId == 0)
						{
							model = _publicTransportGroup.GetAllStatistics();
							modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstate();
						}
						else
						{
							model = _publicTransportGroup.GetAllStatisticsByStateId((int)stateId);
							modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
						}						
					}

					foreach (var supervisionNumbers in modelSupervised)
					{
						model.Where(s => s.StateId == supervisionNumbers.StateId).FirstOrDefault().TotalSupervisedDrivers = supervisionNumbers.TotalSupervisedDrivers;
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

		public IActionResult PublicTransportGroupSupervisedDriversStatistics()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
					{
						return RedirectToAction("Login", "Security");
					}

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

					return View();
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		public IActionResult SummaryList()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
					{
						return RedirectToAction("Login", "Security");
					}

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

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		public IActionResult EditSummary(int supervisionSummaryId, int publicTransportGroupId, bool isClosed = false)
		{
			if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
			{
				int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

				if (groupId is null ||
					(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
					(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
				{
					return RedirectToAction("Login", "Security");
				}

				int? securityUserId = HttpContext.Session?.GetInt32("SecurityUserId");
				int? securityGroupId = HttpContext.Session?.GetInt32("SecurityGroupId");
				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

				var model = _supervision.GetSupervisionSummaryById(supervisionSummaryId, isClosed);

				return View(model);
			}

			return RedirectToAction("Login", "Security");
		}

		[HttpGet]
		public IActionResult GetPublicTransportGroupSupervisedDriversStatistics()
		{
			try
			{
				List<PublicTransportGroupViewModel> model;
				int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
						{
							return RedirectToAction("Login", "Security");
						}

					if (groupId != 1 && !_security.GroupHasAccessToModule((int)groupId, 6))
						model = _report.GetAllSupervisedVehiclesStatisticsByStateId((int)stateId);
					else
						model = _report.GetAllSupervisedVehiclesStatistics();

					var resultado = model.Select(ptg => new
					{
						nombre = ptg.PTGCompleteName,
						estado = ptg.StateName,
						modalidad = ptg.ModeName,
						rif = ptg.PublicTransportGroupRif,
						supervisados = ptg.TotalSupervisedDrivers,
						operativos = ptg.TotalWorkingVehicles,
						noOperativos = ptg.TotalNotWorkingVehicles,
						conVehiculo = ptg.TotalWithVehicle,
						sinVehiculo = ptg.TotalWithoutVehicle,
						presentes = ptg.TotalDriverInPerson,
						ausentes = ptg.TotalDriverNotInPerson,
						socios = ptg.Partners,
						color = ptg.Partners == ptg.TotalSupervisedDrivers ? "green" : "red",
						estatus = ptg.Partners == ptg.TotalSupervisedDrivers ? "SUPERVISADA" : "PENDIENTE",
						id = ptg.PublicTransportGroupId
					});

					return Json(new { data = resultado });
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return BadRequest(new { error = ex.Message });
			}
		}

		// Module 38 (Estadisticas Operativo Combustible). Users without national access only see their own state.
		private bool CanViewFuelDistributionStatistics(out int? onlyStateId)
		{
			onlyStateId = null;

			int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

			if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")) || groupId is null)
			{
				return false;
			}

			if (groupId != 1 && (!_security.GroupHasAccessToModule(groupId.Value, 4) || !_security.GroupHasAccessToModule(groupId.Value, 38)))
			{
				return false;
			}

			if (groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 6))
			{
				onlyStateId = HttpContext.Session.GetInt32("StateId") ?? 0;
			}

			return true;
		}

		public IActionResult DashboardFuelDistribution()
		{
			try
			{
				if (!CanViewFuelDistributionStatistics(out int? onlyStateId))
				{
					return RedirectToAction("Login", "Security");
				}

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

				if (_settings.Value.IsActive)
				{
					ViewBag.MaintenanceMessage = _settings.Value.Message;
				}

				return View(_supervision.GetLatestFuelDistributionByState(onlyStateId));
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		// Detail of an operativo (state + opening date, yyyy-MM-dd): every record loaded per gas station
		[HttpGet]
		public IActionResult GetFuelDistributionDetail(int stateId, string startDate)
		{
			try
			{
				if (!CanViewFuelDistributionStatistics(out int? onlyStateId))
				{
					return Unauthorized();
				}

				if (onlyStateId.HasValue && onlyStateId.Value != stateId)
				{
					return Unauthorized();
				}

				if (!DateTime.TryParseExact(startDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
					System.Globalization.DateTimeStyles.None, out DateTime date))
				{
					return BadRequest(new { error = "La fecha del operativo no es válida" });
				}

				var details = _supervision.GetFuelDistributionDetail(stateId, date).Select(load => new
				{
					processDate = load.ProccessDate.ToString("dd/MM/yyyy"),
					municipalityName = load.MunicipalityName,
					districtName = load.DistrictName,
					gasStationName = load.GasStationName,
					fuelTypeName = load.FuelTypeName,
					trucksReceived = load.TrucksReceived,
					trucksRemarks = load.TrucksRemarks,
					litersReceived = load.LitersReceived,
					litersDispatched = load.LitersDispatched,
					urbanAttended = load.UrbanAttended,
					subUrbanAttended = load.SubUrbanAttended,
					taxiAttended = load.TaxiAttended,
					motoTaxiAttended = load.MotoTaxiAttended,
					dayRemarks = load.DayRemarks
				});

				return Json(details);
			}
			catch (Exception ex)
			{
				return BadRequest(new { error = ex.Message });
			}
		}

		public IActionResult Dashboard()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null)
					{
						return RedirectToAction("Login", "Security");
					}

					bool hasReportsModule = groupId == 1 || _security.GroupHasAccessToModule(groupId.Value, 4);

					if (groupId != 1 &&
						!(hasReportsModule && _security.GroupHasAccessToModule(groupId.Value, 23)) &&
						!_security.GroupHasAccessToModule(groupId.Value, DashboardOnlyModuleId))
					{
						return RedirectToAction("Login", "Security");
					}

					// Without module 4 the reports menu sends the user to the login, which closes the session
					ViewBag.HasReportsModule = hasReportsModule;

					List<PublicTransportGroupViewModel> model = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						model = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
					}
					else
					{
						model = _report.GetAllSupervisedDriversStatisticsInEstate();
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

		public IActionResult DashboardPTG(int selectedStatisticsStateId)
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 22)))
					{
						return RedirectToAction("Login", "Security");
					}

					List<PublicTransportGroupViewModel> model = new();
					List<PublicTransportGroupViewModel> modelSupervised = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = 0;

					if (selectedStatisticsStateId != 0)
					{
						stateId = selectedStatisticsStateId;
					}

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						model = _publicTransportGroup.GetAllStatisticsByStateId((int)stateId);
						modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
					}
					else
					{
						if (selectedStatisticsStateId == 0)
						{
							model = _publicTransportGroup.GetAllStatistics();
							modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstate();
						}
						else
						{
							model = _publicTransportGroup.GetAllStatisticsByStateId((int)stateId);
							modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
						}
					}

					foreach (var supervisionNumbers in modelSupervised)
					{
						model.Where(s => s.StateId == supervisionNumbers.StateId).FirstOrDefault().TotalSupervisedDrivers = supervisionNumbers.TotalSupervisedDrivers;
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

		public IActionResult SupervisionPlate(string supervisionPlate)
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 32)))
					{
						return RedirectToAction("Login", "Security");
					}

					List<PublicTransportGroupViewModel> model = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						model = _supervision.GetSupervisionPlate(supervisionPlate, (int)stateId);
					}
					else
					{
						model = _supervision.GetSupervisionPlate(supervisionPlate, 0);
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

		public IActionResult GasStationsMap()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 23)))
					{
						return RedirectToAction("Login", "Security");
					}

					List<GeographyViewModel> model = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");

					model = _geography.GetAllStates();

					var gasStats = _commonData.GetGasStationsGlobalStats();
					ViewBag.TotalStatesWithStations        = gasStats.TotalStates;
					ViewBag.TotalMunicipalitiesWithStations = gasStats.TotalMunicipalities;
					ViewBag.TotalStations                  = gasStats.TotalStations;
					ViewBag.TotalPTG                       = gasStats.TotalPTG;

					return View(model);
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}
		[HttpGet]
		public IActionResult GetGasStationsByStateId(int stateId)
		{
			if (!CanViewReport(23)) return Unauthorized();

			var data = _commonData.GetGasStationsByStateId(stateId);
			return Json(data.Select(m => new { m.MunicipalityId, m.MunicipalityName, m.GasStationId, m.GasStationName, m.GasStationAddress, m.TotalByMunicipality, m.TotalByPTG, m.TotalByGasStation })
			               .OrderBy(m => m.MunicipalityName).ThenBy(m => m.GasStationName));
		}

		[HttpGet]
		public IActionResult GetPTGsByGasStationId(int gasStationId)
		{
			if (!CanViewReport(23)) return Unauthorized();

			var data = _commonData.GetPTGsByGasStationId(gasStationId);
			return Json(data.Select(p => new
			{
				p.PublicTransportGroupId,
				p.PublicTransportGroupRif,
				p.PublicTransportGroupName,
				p.PTGCompleteName,
				p.MunicipalityName,
				p.StateName,
				p.ModeName,
				p.DesignationName
			}));
		}

		[HttpGet]
		public IActionResult GetDriversByPTGId(int publicTransportGroupId)
		{
			if (!CanViewReport(23)) return Unauthorized();

			var data = _driver.GetByPublicTransportGroupId(publicTransportGroupId);
			return Json(data.Select(d => new
			{
				d.DriverId,
				d.DriverIdentityDocument,
				d.DriverFullName,
				d.PartnerNumber,
				d.DriverPhone,
				d.SexName,
				d.Birthdate
			}).OrderBy(d => d.PartnerNumber));
		}

		//Sustiuido por el Dashboard
		public IActionResult SupervisedDriversStatisticsInEstate()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

					if (groupId is null ||
						(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
						(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 23)))
					{
						return RedirectToAction("Login", "Security");
					}

					List<PublicTransportGroupViewModel> model = new();

					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						model = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
					}
					else
					{
						model = _report.GetAllSupervisedDriversStatisticsInEstate();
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

		[HttpGet]
		public async Task<IActionResult> ExportPublicTransportGroup()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					if (HttpContext.Session.GetInt32("SecurityGroupId") != 1 && !_security.GroupHasAccessToModule((int)HttpContext.Session.GetInt32("SecurityGroupId"), 4))
					{
						return RedirectToAction("Login", "Security");
					}

					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");

					byte[] content = Array.Empty<byte>();

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						content = await _excelExporter.GenerateExcelPublicTransportGroupAsync((int)stateId);
					}
					else
					{
						content = await _excelExporter.GenerateExcelPublicTransportGroupAsync(0);
					}

					return File(content,
								"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
								$"Estadisticas_Organizaciones_{DateTime.Now:yyyyMMdd}.xlsx");

				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpGet]
		public async Task<IActionResult> ExportPublicTransportGroupAndDrivers()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					if (HttpContext.Session.GetInt32("SecurityGroupId") != 1 && !_security.GroupHasAccessToModule((int)HttpContext.Session.GetInt32("SecurityGroupId"), 4))
					{
						return RedirectToAction("Login", "Security");
					}

					int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
					int? stateId = HttpContext.Session.GetInt32("StateId");

					byte[] content = Array.Empty<byte>();

					if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
					{
						content = await _excelExporter.GenerateExcelPublicTransportGroupAndDriversAsync((int)stateId);
					}
					else
					{
						content = await _excelExporter.GenerateExcelPublicTransportGroupAndDriversAsync(0);
					}					

					return File(content,
								"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
								$"Estadisticas_OrganizacionesSocios_{DateTime.Now:yyyyMMdd}.xlsx");

				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		[HttpGet]
		public async Task<IActionResult> ExportSupervisionDetail(string? downloadToken = null)
		{
			try 
			{ 
				if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					return RedirectToAction("Login", "Security");
				}

				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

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

				// The page waits for this cookie to know that the file download started (it hides the spinner)
				if (!string.IsNullOrEmpty(downloadToken) && System.Text.RegularExpressions.Regex.IsMatch(downloadToken, "^[A-Za-z0-9-]{1,64}$"))
				{
					Response.Cookies.Append("fileDownloadToken", downloadToken, new CookieOptions { Path = "/", HttpOnly = false });
				}

				return File(content,
							"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
							$"Estadisticas_Supervisiones_{DateTime.Now:yyyyMMdd}.xlsx");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
			}
		}

		public async Task<IActionResult> ExportCurrentAdvance()
		{
			if (!CanViewReport(22)) return RedirectToAction("Login", "Security");

			var data = await GetDataForCurrentAdvanceExport();

			using (var workbook = new XLWorkbook())
			{
				var worksheet = workbook.Worksheets.Add("Avance de la Carga");

				worksheet.Cell(1, 1).Value = "Estado";
				worksheet.Cell(1, 2).Value = "Organizaciones Cargadas";
				worksheet.Cell(1, 3).Value = "Universo Organizaciones";
				worksheet.Cell(1, 4).Value = "Asociados Totales";
				worksheet.Cell(1, 5).Value = "Vehículos Cargados por Asociado";
				worksheet.Cell(1, 6).Value = "Asociados Supervisados";
				worksheet.Cell(1, 7).Value = "Universo Asociados";


				var headerRange = worksheet.Range("A1:G1");
				headerRange.Style.Font.Bold = true;
				headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;

				int row = 2;
				foreach (var item in data)
				{
					worksheet.Cell(row, 1).Value = item.StateName;

					worksheet.Cell(row, 2).Value = item.TotalPTGInState;
					worksheet.Cell(row, 2).Style.NumberFormat.Format = "#,##0";

					worksheet.Cell(row, 3).Value = item.TotalUniversePTGInState;
					worksheet.Cell(row, 3).Style.NumberFormat.Format = "#,##0";

					worksheet.Cell(row, 4).Value = item.TotaPartnersByPTG;
					worksheet.Cell(row, 4).Style.NumberFormat.Format = "#,##0";

					worksheet.Cell(row, 5).Value = item.TotalAddedPartners;
					worksheet.Cell(row, 5).Style.NumberFormat.Format = "#,##0";

					worksheet.Cell(row, 6).Value = item.TotalSupervisedDrivers;
					worksheet.Cell(row, 6).Style.NumberFormat.Format = "#,##0";

					worksheet.Cell(row, 7).Value = item.TotalUniverseDriversInState;
					worksheet.Cell(row, 7).Style.NumberFormat.Format = "#,##0";

					row++;
				}

				worksheet.Columns().AdjustToContents();

				using (var stream = new MemoryStream())
				{
					workbook.SaveAs(stream);
					var content = stream.ToArray();

					return File(content,
								"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
								$"EstadisticasOrganizaciones_{DateTime.Now:yyyyMMdd}.xlsx");
				}
			}
		}

		private async Task<List<PublicTransportGroupViewModel>> GetDataForCurrentAdvanceExport()
		{
			List<PublicTransportGroupViewModel> model = new();
			List<PublicTransportGroupViewModel> modelSupervised = new();

			ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
			int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");
			int? stateId = HttpContext.Session.GetInt32("StateId");

			if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
			{
				model = _publicTransportGroup.GetAllStatisticsByStateId((int)stateId);
				modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstateByStateId((int)stateId);
			}
			else
			{
				model = _publicTransportGroup.GetAllStatistics();
				modelSupervised = _report.GetAllSupervisedDriversStatisticsInEstate();
			}

			foreach (var supervisionNumbers in modelSupervised)
			{
				model.Where(s => s.StateId == supervisionNumbers.StateId).FirstOrDefault().TotalSupervisedDrivers = supervisionNumbers.TotalSupervisedDrivers;
			}

			return model;
		}

		public IActionResult HistoricalData()
		{
			if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
			{
				int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (groupId is null ||
					(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
					(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
				{
					return RedirectToAction("Login", "Security");
				}

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

				if (_security.GroupHasAccessToModule((int)groupId, 6) || groupId == 1)
				{
					ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
				}
				else
				{
					ViewBag.States = new SelectList(_geography.GetStateById((int)stateId), "StateId", "StateName");
				}

				return View();
			}

			return RedirectToAction("Login", "Security");
		}

		public IActionResult SupervisionRounds()
		{
			if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
			{
				int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");
				int? stateId = HttpContext.Session.GetInt32("StateId");

				if (groupId is null ||
					(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
					(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
				{
					return RedirectToAction("Login", "Security");
				}

				ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";

				if (_security.GroupHasAccessToModule((int)groupId, 6) || groupId == 1)
				{
					ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
				}
				else
				{
					ViewBag.States = new SelectList(_geography.GetStateById((int)stateId), "StateId", "StateName");
				}

				return View();
			}

			return RedirectToAction("Login", "Security");
		}

		[HttpGet]
		public JsonResult GetClosedRounds(int stateId)
		{
			var rounds = _supervision.GetClosedRoundsByStateId(stateId);

			return Json(rounds);
		}

		[HttpGet]
		public JsonResult GeSupervisonRounds(int stateId)
		{
			var rounds = _supervision.GetSupervisionRoundsByStateId(stateId);

			return Json(rounds);
		}

		[HttpGet]
		public IActionResult SummaryClosedListAjax(int stateId, int supervisionRoundId)
		{
			try
			{
				if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					return Json(new { data = new List<SupervisionSummaryViewModel>() });
				}

				if (stateId == 0 || supervisionRoundId == 0)
				{
					return Json(new { data = new List<SupervisionSummaryViewModel>() });
				}

				int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

				if (groupId is null ||
					(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
					(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
				{
					return Json(new { data = new List<SupervisionSummaryViewModel>() });
				}

				List<SupervisionSummaryViewModel> model = new();
				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");

				object roundData = null;

				if (securityGroupId != 1 && !_security.GroupHasAccessToModule((int)securityGroupId, 6))
				{
					model = _supervision.GetSupervisionSummaryByStateId((int)stateId, supervisionRoundId);

					if (model.Any())
					{
						roundData = _supervision.GetClosedRoundsBySupervisionRoundIdAndStateId(supervisionRoundId, stateId);
					}
				}
				else
				{
					model = _supervision.GetAllSupervisionSummary((int)stateId, supervisionRoundId);

					if (model.Any())
					{
						roundData = _supervision.GetClosedRoundsBySupervisionRoundIdAndStateId(supervisionRoundId, stateId);
					}
				}

				return Json(new
				{
					data = model,
					totals = roundData
				});
			}
			catch (Exception ex)
			{
				return Json(new { error = ex.Message });
			}
		}

		[HttpGet]
		public IActionResult AllRoundsAjax(int stateId)
		{
			try
			{
				if (string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					return Json(new { data = new List<SupervisionSummaryViewModel>() });
				}

				int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

				if (groupId is null ||
					(groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
					(groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 21)))
				{
					return Json(new { data = new List<SupervisionSummaryViewModel>() });
				}

				List<SupervisionRoundModel> model = new();
				int? securityGroupId = HttpContext.Session.GetInt32("SecurityGroupId");

				object roundData = null;

				model = _supervision.GetSupervisionRoundsByStateId((int)stateId);

				return Json(new
				{
					data = model,
					totals = roundData
				});
			}
			catch (Exception ex)
			{
				return Json(new { error = ex.Message });
			}
		}

		// Same rule as the report pages: the reports module (4) plus the module of the report itself
		private bool CanViewReport(int reportModuleId)
		{
			return CheckSessionAndPermission(4) == null && CheckSessionAndPermission(reportModuleId) == null;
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
	}
}
