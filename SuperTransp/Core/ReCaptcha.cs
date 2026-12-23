using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace SuperTransp.Core
{
	// Settings bound from the "ReCaptcha" section of appsettings.json. Same scheme as CallCenterPlus.
	public class ReCaptchaOptions
	{
		public const string SectionName = "ReCaptcha";

		// reCAPTCHA v2 ("No soy un robot") keys from https://www.google.com/recaptcha/admin.
		// With either key empty the captcha is off and the login works without it.
		public string SiteKey { get; set; } = string.Empty;
		public string SecretKey { get; set; } = string.Empty;

		// Failed login attempts (per session or per IP) allowed before the captcha is required.
		public int FailedAttemptsBeforeCaptcha { get; set; } = 3;

		// How long failed attempts from the same IP are remembered after the last one.
		public int FailedAttemptsWindowMinutes { get; set; } = 15;

		// Failed attempts on the same user before the user is blocked in the database (SecurityStatusId).
		// Applies even when the captcha is off. 0 or less turns the automatic block off.
		public int FailedAttemptsBeforeBlock { get; set; } = 10;

		// How long failed attempts on the same user are remembered after the last one.
		public int BlockWindowHours { get; set; } = 24;

		// Hosts (no scheme, port or path) the captcha may be solved on, e.g. "190.202.9.37".
		// Required when "domain validation" is turned off for the key in the reCAPTCHA
		// admin console (needed when the site is reached by IP); Google then leaves this
		// check to the server. Leave empty to accept any host, e.g. with Google's test keys.
		public string[] AllowedHostnames { get; set; } = [];

		public bool IsConfigured => !string.IsNullOrWhiteSpace(SiteKey) && !string.IsNullOrWhiteSpace(SecretKey);
	}

	public interface IReCaptchaVerifier
	{
		Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default);
	}

	public class ReCaptchaVerifier : IReCaptchaVerifier
	{
		private const string VerifyUrl = "https://www.google.com/recaptcha/api/siteverify";

		private readonly HttpClient _httpClient;
		private readonly ReCaptchaOptions _options;
		private readonly ILogger<ReCaptchaVerifier> _logger;

		public ReCaptchaVerifier(HttpClient httpClient, IOptions<ReCaptchaOptions> options, ILogger<ReCaptchaVerifier> logger)
		{
			_httpClient = httpClient;
			_options = options.Value;
			_logger = logger;
		}

		public async Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default)
		{
			if (string.IsNullOrWhiteSpace(token))
			{
				return false;
			}

			var form = new Dictionary<string, string>
			{
				["secret"] = _options.SecretKey,
				["response"] = token,
			};
			if (!string.IsNullOrEmpty(remoteIp))
			{
				form["remoteip"] = remoteIp;
			}

			try
			{
				using var response = await _httpClient.PostAsync(VerifyUrl, new FormUrlEncodedContent(form), cancellationToken);
				response.EnsureSuccessStatusCode();

				var result = await response.Content.ReadFromJsonAsync<SiteVerifyResponse>(cancellationToken);
				if (result is null || !result.Success)
				{
					_logger.LogWarning("reCAPTCHA rechazado: {ErrorCodes}",
						result?.ErrorCodes is null ? "(sin detalle)" : string.Join(", ", result.ErrorCodes));
					return false;
				}

				if (_options.AllowedHostnames.Length > 0
					&& !_options.AllowedHostnames.Contains(result.Hostname ?? string.Empty, StringComparer.OrdinalIgnoreCase))
				{
					_logger.LogWarning("reCAPTCHA resuelto en un host no permitido: {Hostname}", result.Hostname);
					return false;
				}

				return true;
			}
			catch (Exception ex)
			{
				// Fail closed: if Google can't be reached, the captcha isn't considered solved.
				_logger.LogError(ex, "Error al verificar el reCAPTCHA con Google");
				return false;
			}
		}

		private sealed class SiteVerifyResponse
		{
			[JsonPropertyName("success")]
			public bool Success { get; set; }

			[JsonPropertyName("hostname")]
			public string? Hostname { get; set; }

			[JsonPropertyName("error-codes")]
			public string[]? ErrorCodes { get; set; }
		}
	}

	// Counts failed logins three ways:
	// - per session and per client IP, to decide when the captcha is required. The IP count stops
	//   someone from skipping the captcha by dropping the session cookie; the session count covers
	//   clients whose IP can't be read.
	// - per user login, to decide when that user is blocked in the database. Counting per user (and
	//   not per session) means a mistyped login doesn't block whoever is typed next.
	public class LoginAttempts
	{
		private const string SessionKey = "LoginFailedAttempts";

		private readonly IMemoryCache _cache;
		private readonly ReCaptchaOptions _options;

		public LoginAttempts(IMemoryCache cache, IOptions<ReCaptchaOptions> options)
		{
			_cache = cache;
			_options = options.Value;
		}

		public bool IsCaptchaRequired(HttpContext context)
		{
			if (!_options.IsConfigured)
			{
				return false;
			}

			var threshold = _options.FailedAttemptsBeforeCaptcha;
			return GetSessionCount(context) >= threshold || GetIpCount(context) >= threshold;
		}

		// Registers a failed attempt with the given login. Returns true when that login has just
		// reached the block threshold and must be blocked.
		public bool RegisterFailure(HttpContext context, string login)
		{
			context.Session.SetInt32(SessionKey, GetSessionCount(context) + 1);

			var ipKey = IpCacheKey(context);
			if (ipKey is not null)
			{
				_cache.Set(ipKey, GetIpCount(context) + 1,
					TimeSpan.FromMinutes(Math.Max(1, _options.FailedAttemptsWindowMinutes)));
			}

			if (_options.FailedAttemptsBeforeBlock <= 0)
			{
				return false;
			}

			var loginKey = LoginCacheKey(login);
			var loginCount = (_cache.TryGetValue(loginKey, out int count) ? count : 0) + 1;
			if (loginCount >= _options.FailedAttemptsBeforeBlock)
			{
				// Start from zero once blocked, so a single mistake after an admin unblocks
				// the user doesn't block it again.
				_cache.Remove(loginKey);
				return true;
			}

			_cache.Set(loginKey, loginCount, TimeSpan.FromHours(Math.Max(1, _options.BlockWindowHours)));
			return false;
		}

		// The IP count is not cleared on success: clearing it would let someone with one valid
		// account reset the limit between guesses.
		public void Reset(HttpContext context, string login)
		{
			context.Session.Remove(SessionKey);
			_cache.Remove(LoginCacheKey(login));
		}

		private static int GetSessionCount(HttpContext context) => context.Session.GetInt32(SessionKey) ?? 0;

		private int GetIpCount(HttpContext context)
		{
			var ipKey = IpCacheKey(context);
			return ipKey is not null && _cache.TryGetValue(ipKey, out int count) ? count : 0;
		}

		private static string? IpCacheKey(HttpContext context)
		{
			var ip = context.Connection.RemoteIpAddress;
			return ip is null ? null : $"LoginFailedAttempts:Ip:{ip}";
		}

		private static string LoginCacheKey(string login) => $"LoginFailedAttempts:Login:{login.Trim().ToUpperInvariant()}";
	}
}
