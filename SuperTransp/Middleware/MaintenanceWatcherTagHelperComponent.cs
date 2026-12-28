using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace SuperTransp.Middleware
{
	// Adds wwwroot/js/maintenance.js and session-expired.js at the end of the <body> of every view. Almost no view uses _Layout (each one is a
	// complete HTML document), so this is the only place that covers all of them, including the ones added later.
	public class MaintenanceWatcherTagHelperComponent : TagHelperComponent
	{
		private readonly IUrlHelperFactory _urlHelperFactory;
		private readonly IFileVersionProvider _fileVersionProvider;

		public MaintenanceWatcherTagHelperComponent(IUrlHelperFactory urlHelperFactory, IFileVersionProvider fileVersionProvider)
		{
			_urlHelperFactory = urlHelperFactory;
			_fileVersionProvider = fileVersionProvider;
		}

		[ViewContext]
		public ViewContext ViewContext { get; set; } = null!;

		public override void Process(TagHelperContext context, TagHelperOutput output)
		{
			if (!string.Equals(context.TagName, "body", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			var httpContext = ViewContext.HttpContext;
			var url = _urlHelperFactory.GetUrlHelper(ViewContext);
			var isMaintenancePage = ViewContext.ViewData["MaintenancePage"] as bool? ?? false;

			// A page rendered by a POST cannot be opened again by its URL either
			var returnToReferrer = httpContext.Items.ContainsKey(MaintenanceMiddleware.ReturnToReferrerKey)
				|| HttpMethods.IsPost(httpContext.Request.Method);

			var script = new TagBuilder("script");
			script.Attributes["src"] = _fileVersionProvider.AddFileVersionToPath(
				httpContext.Request.PathBase, url.Content("~/js/maintenance.js"));
			script.Attributes["data-status-url"] = url.Content("~" + MaintenanceMiddleware.StatusPath);
			script.Attributes["data-home-url"] = url.Content("~/Home/Index");
			script.Attributes["data-active"] = isMaintenancePage ? "true" : "false";
			script.Attributes["data-return-to-referrer"] = returnToReferrer ? "true" : "false";

			output.PostContent.AppendHtml(script);

			var sessionScript = new TagBuilder("script");
			sessionScript.Attributes["src"] = _fileVersionProvider.AddFileVersionToPath(
				httpContext.Request.PathBase, url.Content("~/js/session-expired.js"));
			sessionScript.Attributes["data-login-url"] = url.Content("~/Security/Login");

			output.PostContent.AppendHtml(sessionScript);
		}
	}
}
