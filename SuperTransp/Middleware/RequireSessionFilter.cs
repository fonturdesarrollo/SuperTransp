using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SuperTransp.Middleware
{
	// Global filter: every MVC action requires a logged-in user unless it is marked with [AllowAnonymous], so an action
	// that forgets its own check is closed instead of public. It only checks the session; module permissions are still
	// checked by each action. Actions with [Authorize] (the API) use their own JWT authentication.
	public class RequireSessionFilter : IAuthorizationFilter
	{
		// Tells an expired session (wwwroot/js/session-expired.js opens the login) from a 401 for lack of permission
		public const string HeaderName = "X-Session-Expired";

		// Session value: 1 while the user has a temporary password
		public const string MustChangePasswordKey = "MustChangePassword";

		public void OnAuthorization(AuthorizationFilterContext context)
		{
			var metadata = context.ActionDescriptor.EndpointMetadata;

			if (metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<IAuthorizeData>().Any())
			{
				return;
			}

			var httpContext = context.HttpContext;

			if (httpContext.Session.GetInt32("SecurityUserId") > 0 && httpContext.Session.GetInt32("SecurityGroupId") > 0)
			{
				RequirePasswordChange(context);
				return;
			}

			if (IsPageRequest(httpContext.Request))
			{
				context.Result = new RedirectToActionResult("Login", "Security", null);
				return;
			}

			httpContext.Response.Headers[HeaderName] = "1";
			context.Result = new JsonResult(new { success = false, message = "La sesión expiró. Inicie sesión nuevamente." })
			{
				StatusCode = StatusCodes.Status401Unauthorized
			};
		}

		// With a temporary password the only thing the user can do is to change it
		private static void RequirePasswordChange(AuthorizationFilterContext context)
		{
			if (context.HttpContext.Session.GetInt32(MustChangePasswordKey) != 1 ||
				context.ActionDescriptor is ControllerActionDescriptor
				{
					ControllerName: "Security", ActionName: "ChangePassword" or "CheckOldPasswordExist"
				})
			{
				return;
			}

			context.Result = IsPageRequest(context.HttpContext.Request)
				? new RedirectToActionResult("ChangePassword", "Security", null)
				: new JsonResult(new { success = false, message = "Debe cambiar su clave temporal." }) { StatusCode = StatusCodes.Status403Forbidden };
		}

		// Browsers ask for text/html when they open a page or submit a form; AJAX calls do not
		private static bool IsPageRequest(HttpRequest request)
		{
			return request.Headers.XRequestedWith != "XMLHttpRequest"
				&& request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
		}
	}
}
