using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Diagnostics;
using System.Text.Encodings.Web;
using SuperTransp.Core;

namespace SuperTransp.Middleware
{
	// Protections that apply to every response
	public static class WebSecurity
	{
		// HTTPS is mandatory outside development. "RequireHttps": false in appsettings.json is only for a test server
		// without a certificate: passwords and sessions would travel unencrypted.
		public static bool IsHttpsRequired(IConfiguration configuration, IHostEnvironment environment) =>
			configuration.GetValue("RequireHttps", !environment.IsDevelopment());

		public static void UseWebSecurity(this WebApplication app)
		{
			app.Use((context, next) =>
			{
				// When the response starts, because the exception handler clears the headers already set
				context.Response.OnStarting(() =>
				{
					var headers = context.Response.Headers;

					headers.XContentTypeOptions = "nosniff";
					headers.XFrameOptions = "SAMEORIGIN"; // The reports use an iframe of the site itself to download files
					headers["Referrer-Policy"] = "strict-origin-when-cross-origin"; // The OpenStreetMap tiles require the origin
					headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

					// Does not limit the scripts: the views have inline ones and load libraries from several CDN
					headers.ContentSecurityPolicy = "frame-ancestors 'self'; object-src 'none'; base-uri 'self'; form-action 'self'";

					return Task.CompletedTask;
				});

				return next(context);
			});

			// In development ASP.NET Core shows its own page with the details
			if (!app.Environment.IsDevelopment())
			{
				app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = HandleErrorAsync });
			}

			if (IsHttpsRequired(app.Configuration, app.Environment))
			{
				// The browser remembers for 30 days that this site only uses HTTPS, on every port. It ignores it for IP addresses
				app.UseHsts();
				app.UseHttpsRedirection();
				app.UseCookiePolicy(new CookiePolicyOptions { Secure = CookieSecurePolicy.Always });
			}
		}

		// Exceptions that no controller handled
		private static async Task HandleErrorAsync(HttpContext context)
		{
			var error = context.Features.Get<IExceptionHandlerFeature>()?.Error ?? new InvalidOperationException("Unknown error");
			var message = ErrorResponses.ErrorText(context, error);

			if (RequireSessionFilter.IsPageRequest(context.Request))
			{
				// Without the session or the views, which may be what failed
				context.Response.ContentType = "text/html; charset=utf-8";
				await context.Response.WriteAsync($"""
					<!DOCTYPE html>
					<html lang="es">
					<head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Error</title></head>
					<body style="font-family:'Segoe UI',sans-serif;background:#f2f4f8;text-align:center;padding:15vh 20px">
					<h1>No se pudo completar la operación</h1><p>{HtmlEncoder.Default.Encode(message)}</p><p><a href="{context.Request.PathBase}/">Volver al inicio</a></p>
					</body>
					</html>
					""");
				return;
			}

			await context.Response.WriteAsJsonAsync(new { success = false, message, error = message });
		}
	}
}
