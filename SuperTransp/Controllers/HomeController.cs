using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SuperTransp.Middleware;
using SuperTransp.Models;
using System.Diagnostics;
using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Controllers
{
	public class HomeController : Controller
	{
		private readonly ILogger<HomeController> _logger;
		private readonly ISecurity _security;
		private readonly IOptionsSnapshot<MaintenanceSettings> _settings;
		private readonly IReport _report;
		private readonly IConfiguration _configuration;

		public HomeController(ILogger<HomeController> logger, ISecurity security, IOptionsSnapshot<MaintenanceSettings> settings, IReport report, IConfiguration configuration)
		{
			_logger = logger;
			_security = security;
			_settings = settings;
			_report = report;
			_configuration = configuration;
		}

		public IActionResult Index()
		{
			try
			{
				if (!string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId")))
				{
					ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")}";
					ViewBag.SecurityGroupId = (int)HttpContext.Session.GetInt32("SecurityGroupId");

					if (ViewBag.SecurityGroupId != 1)
					{
						ViewBag.ModulesInGroup = _security.GetModulesByGroupId(ViewBag.SecurityGroupId);
					}
					else
					{
						ViewBag.ModulesInGroup = _security.GetAllModules();
					}

					if (_settings.Value.IsActive)
					{
						ViewBag.MaintenanceMessage = _settings.Value.Message;
					}

					return View();
				}

				return RedirectToAction("Login", "Security");
			}
			catch (Exception ex)
			{
				return RedirectToAction("Error", "Home", new { errorMessage = ex.Message.ToString() });
			}
		}

		public IActionResult Privacy()
		{
			return View();
		}

		// MaintenanceMiddleware sends every page here while maintenance mode is on
		[AllowAnonymous]
		[AcceptVerbs("GET", "HEAD")]
		public IActionResult Maintenance()
		{
			if (!MaintenanceMiddleware.IsEnabled(_configuration))
			{
				return RedirectToAction("Index");
			}

			Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
			Response.Headers.RetryAfter = MaintenanceMiddleware.RetryAfterSeconds;
			Response.Headers.CacheControl = "no-store";

			return View();
		}


		//[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
		//public IActionResult Error()
		//{
		//	// Puedes pasar informaci�n adicional, como el ID del error
		//	return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
		//}

		[AllowAnonymous]
		[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
		public IActionResult Error(string errorMessage)
		{
			ViewBag.ErrorMessage = errorMessage;
			return View();
		}
	}
}
