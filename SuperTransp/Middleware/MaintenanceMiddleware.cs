namespace SuperTransp.Middleware
{
	// While AppSettings:EnableMaintenanceMode is true, answers every page with the maintenance view, keeping the URL the
	// user asked for. The key is read on each request, so saving appsettings.json is enough: no restart is needed.
	// Must run before UseRouting (it rewrites the path) and before UseSession (the status check of open pages must not
	// extend idle sessions).
	public class MaintenanceMiddleware
	{
		public const string StatusPath = "/maintenance/status";

		// Marks the 503 answers of this middleware, to tell them apart from any other 503.
		public const string HeaderName = "X-Maintenance";

		// HttpContext.Items key: set when the URL is not safe to open again with GET once maintenance ends (it received a
		// form, or it downloads a file), so the user goes back to the page that led to it.
		public const string ReturnToReferrerKey = "MaintenanceReturnToReferrer";

		public const string RetryAfterSeconds = "60";

		private const string SwitchKey = "AppSettings:EnableMaintenanceMode";
		private const string MaintenanceViewPath = "/Home/Maintenance";

		// Static files: the maintenance view needs some of them, and pages already open may still be loading theirs.
		private static readonly PathString[] StaticPaths =
		{
			"/assets", "/css", "/datatable", "/images", "/js", "/lib", "/login_assets", "/plugins", "/favicon.ico"
		};

		private static volatile bool _lastValue;

		private readonly RequestDelegate _next;
		private readonly IConfiguration _configuration;

		public MaintenanceMiddleware(RequestDelegate next, IConfiguration configuration)
		{
			_next = next;
			_configuration = configuration;
		}

		// Saving appsettings.json with a syntax error leaves the whole configuration empty until it is fixed: meanwhile the
		// last value is kept, so the mistake does not end the maintenance. A mistyped value counts as "off".
		public static bool IsEnabled(IConfiguration configuration)
		{
			var value = configuration[SwitchKey];

			if (value != null)
			{
				_lastValue = bool.TryParse(value, out var enabled) && enabled;
			}

			return _lastValue;
		}

		public async Task InvokeAsync(HttpContext context)
		{
			var request = context.Request;
			var response = context.Response;
			var isEnabled = IsEnabled(_configuration);

			if (request.Path.Equals(StatusPath, StringComparison.OrdinalIgnoreCase))
			{
				response.Headers.CacheControl = "no-store";
				await response.WriteAsJsonAsync(new { active = isEnabled });
				return;
			}

			if (!isEnabled || StaticPaths.Any(path => request.Path.StartsWithSegments(path)))
			{
				await _next(context);
				return;
			}

			response.Headers[HeaderName] = "1";

			// AJAX calls and API clients cannot use an HTML page
			if (!IsPageRequest(request))
			{
				response.StatusCode = StatusCodes.Status503ServiceUnavailable;
				response.Headers.RetryAfter = RetryAfterSeconds;
				response.Headers.CacheControl = "no-store";
				await response.WriteAsJsonAsync(new { maintenance = true, message = "Sistema en mantenimiento" });
				return;
			}

			var isGet = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);

			if (!isGet || IsFileDownload(request.Path))
			{
				context.Items[ReturnToReferrerKey] = true;
			}

			if (!isGet)
			{
				request.Method = HttpMethods.Get;
				request.ContentType = null; // Never parse the blocked form
			}

			request.Path = MaintenanceViewPath;
			context.SetEndpoint(null); // Discard any endpoint already matched with the original path

			await _next(context);
		}

		// Browsers always ask for text/html when they open a page or submit a form; fetch and API clients do not.
		private static bool IsPageRequest(HttpRequest request)
		{
			return !request.Path.StartsWithSegments("/api")
				&& request.Headers.XRequestedWith != "XMLHttpRequest"
				&& request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
		}

		// Every action that returns a file is named Export*
		private static bool IsFileDownload(PathString path)
		{
			var action = path.Value?.TrimEnd('/').Split('/').ElementAtOrDefault(2);
			return action != null && action.StartsWith("Export", StringComparison.OrdinalIgnoreCase);
		}
	}
}
