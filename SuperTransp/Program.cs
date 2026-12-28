using DocumentFormat.OpenXml.Office2016.Drawing.ChartDrawing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.IdentityModel.Tokens;
using SuperTransp.Core;
using SuperTransp.Middleware;
using SuperTransp.Models;
using System.Text;
using static SuperTransp.Core.Interfaces;

var builder = WebApplication.CreateBuilder(args);

var jwtKey = builder.Configuration["Jwt:SecretKey"];
if (string.IsNullOrEmpty(jwtKey))
{
	throw new InvalidOperationException("JWT SecretKey no está configurada en appsettings.json. Por favor verifica la sección 'Jwt:SecretKey'.");
}
var key = Encoding.ASCII.GetBytes(jwtKey);

builder.Services.AddAuthentication(options =>
{
	options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
	options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
	options.RequireHttpsMetadata = false;
	options.SaveToken = true;
	options.TokenValidationParameters = new TokenValidationParameters
	{
		ValidateIssuerSigningKey = true,
		IssuerSigningKey = new SymmetricSecurityKey(key),
		ValidateIssuer = false,
		ValidateAudience = false
	};
});

builder.Services.AddControllers();
builder.Services.AddControllersWithViews(options =>
{
	options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
	options.Filters.Add(new RequireSessionFilter());
});
builder.Services.AddRazorPages();
builder.Services.AddHttpContextAccessor();
var sessionWarning = builder.AddPersistentSessions();

builder.Services.Configure<FormOptions>(options =>
{
	options.MultipartBodyLengthLimit = 20_000_000;
});

builder.Services.Configure<MaintenanceSettings>(
	builder.Configuration.GetSection("Maintenance"));

// Adds the maintenance mode watcher script to every view
builder.Services.AddTransient<ITagHelperComponent, MaintenanceWatcherTagHelperComponent>();

// Created here so that a wrong key stops the application at startup, not when somebody opens a page
var qrCodeSigner = new QrCodeSigner(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(qrCodeSigner);

// Place search (Photon) and route calculation (OSRM) for the organization route; both are free OpenStreetMap-based services
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("geo", client =>
{
	client.Timeout = TimeSpan.FromSeconds(30);
	client.DefaultRequestHeaders.UserAgent.ParseAdd("SuperTransp/1.0");
});

// reCAPTCHA v2 on the login after several failed attempts (section "ReCaptcha"): off while the keys are empty
builder.Services.Configure<ReCaptchaOptions>(builder.Configuration.GetSection(ReCaptchaOptions.SectionName));
builder.Services.AddHttpClient<IReCaptchaVerifier, ReCaptchaVerifier>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddSingleton<LoginAttempts>();

// BDV C2P integration (section "Bdv"): disabled until Bdv:Enabled is true and the API key is configured
builder.Services.Configure<BdvC2POptions>(builder.Configuration.GetSection("Bdv"));
builder.Services.AddHttpClient<BdvC2PService>((sp, client) =>
{
	var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BdvC2POptions>>().Value;
	client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 30);
})
.ConfigurePrimaryHttpMessageHandler(sp =>
{
	var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BdvC2POptions>>().Value;
	var handler = new HttpClientHandler();
	if (options.SkipCertificateValidation)
	{
		handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
	}
	return handler;
});
builder.Services.AddTransient<ISecurity, Security>();
builder.Services.AddTransient<IGeography, SuperTransp.Core.Geography>();
builder.Services.AddTransient<IPublicTransportGroup, PublicTransportGroup>();
builder.Services.AddTransient<IDesignation, Designation>();
builder.Services.AddTransient<IMode, Mode>();
builder.Services.AddTransient<IUnion, Union>();
builder.Services.AddTransient<IDriver, Driver>();
builder.Services.AddTransient<ISupervision, Supervision>();
builder.Services.AddTransient<ICommonData, CommonData>();
builder.Services.AddTransient<IReport, Reports>();
builder.Services.AddTransient<IProcedure, Procedures>();
builder.Services.AddTransient<IExchangeRate, ExchangeRate>();
builder.Services.AddSingleton<BcvScraperService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<BcvScraperService>());
builder.Services.AddScoped<ClientInfoService>();
// FtpSettings:BaseUrl decides where the pictures are stored: a folder of the server or an ftp:// address
if (LocalFileStorageService.IsLocalFolder(builder.Configuration["FtpSettings:BaseUrl"]))
	builder.Services.AddScoped<IFtpService, LocalFileStorageService>();
else
	builder.Services.AddScoped<IFtpService, FtpService>();
builder.Services.AddScoped<IUniverse, Universe>();
builder.Services.AddScoped<IExcelExporter, ExcelExporter>();
builder.Services.AddScoped<IApiCore, ApiCore>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Maintenance task from the command line: does its work and ends without starting the web site
if (TemporaryPasswordsCommand.IsRequested(args))
{
	Environment.ExitCode = TemporaryPasswordsCommand.Run(app.Services, args);
	return;
}

app.UseWebSecurity();

// Before Swagger, routing and session: while maintenance mode is on nothing else is available
app.UseMiddleware<MaintenanceMiddleware>();

// The documentation of the API is not public
if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

//app.UseDeveloperExceptionPage();

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
	ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

app.UseStaticFiles();
app.UseRouting();
app.UseSession();

app.UseAuthorization();

app.Use(async (context, next) =>
{
	if (context.Request.Body != null && context.Request.ContentLength > 0)
	{
		context.Request.EnableBuffering();
	}
	await next();
});

app.MapControllerRoute(
	name: "default",
	pattern: "{controller=Security}/{action=Login}/{id?}");

app.MapControllers();

app.MapRazorPages();
if (sessionWarning != null) app.Logger.LogWarning("{SessionWarning}", sessionWarning);
if (qrCodeSigner.Warning != null) app.Logger.LogWarning("{QrWarning}", qrCodeSigner.Warning);

app.Run();