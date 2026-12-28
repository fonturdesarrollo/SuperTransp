using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;

namespace SuperTransp.Core
{
	// What the user sees when something fails. The details only go to the log, next to the code shown to the user.
	public static class ErrorResponses
	{
		public const string MessageKey = "ErrorPageMessage";

		public static IActionResult ErrorPage(this Controller controller, Exception ex) => controller.ErrorPage(controller.ErrorText(ex));

		// For messages written for the user. TempData and not the URL, so nobody can make a link that shows any text here.
		public static IActionResult ErrorPage(this Controller controller, string message)
		{
			controller.TempData[MessageKey] = message;

			return controller.RedirectToAction("Error", "Home");
		}

		public static string ErrorText(this Controller controller, Exception ex) => ErrorText(controller.HttpContext, ex);

		public static string ErrorText(HttpContext httpContext, Exception ex)
		{
			// The data access classes wrap the exceptions
			for (var current = ex; current != null; current = current.InnerException)
			{
				if (current is UserMessageException) return current.Message;
			}

			var code = RandomNumberGenerator.GetHexString(8);

			httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("SuperTransp.Errors")
				.LogError(ex, "Error {ErrorCode} in {Method} {Path}", code, httpContext.Request.Method, httpContext.Request.Path);

			return $"Ocurrió un error inesperado. Si se repite, indique este código a soporte: {code}";
		}
	}
}
