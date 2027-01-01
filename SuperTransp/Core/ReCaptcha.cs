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

		// Failed login attempts allowed before the captcha is required, per browser session, per user
		// login and per IP. The IP limit is higher because a whole office can share one address.
		public int FailedAttemptsBeforeCaptcha { get; set; } = 3;
		public int FailedAttemptsBeforeCaptchaPerUser { get; set; } = 3;
		public int FailedAttemptsBeforeCaptchaPerIp { get; set; } = 15;

		// How long the failed attempts that lead to the captcha (per user and per IP) are remembered after the last one.
		public int FailedAttemptsWindowMinutes { get; set; } = 15;

		// Failed attempts on the same user before its login is locked for BlockMinutes.
		// Applies even when the captcha is off. 0 or less turns the automatic lock off.
		public int FailedAttemptsBeforeBlock { get; set; } = 10;

		// How long the automatic lock lasts.
		public int BlockMinutes { get; set; } = 15;

		// How long the failed attempts that lead to the lock are remembered after the last one.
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

	// Counts failed logins:
	// - per session, per user login and per client IP, to decide when the captcha is required. The
	//   user and IP counts stop someone from skipping it by dropping the session cookie.
	// - per user login, to lock that login for a few minutes. The lock lives in memory, not in the
	//   database, so it ends by itself and nobody can disable someone else's account for good.
	// Logins that don't exist are counted and locked too, so none of this tells which ones do.
	public class LoginAttempts
	{
		private const string SessionKey = "LoginFailedAttempts";

		private readonly object _counterLock = new();
		private readonly IMemoryCache _cache;
		private readonly ReCaptchaOptions _options;

		public LoginAttempts(IMemoryCache cache, IOptions<ReCaptchaOptions> options)
		{
			_cache = cache;
			_options = options.Value;
		}

		public int BlockMinutes => Math.Max(1, _options.BlockMinutes);

		public int FailedAttemptsBeforeBlock => _options.FailedAttemptsBeforeBlock;

		// The login is null when the page is opened, before anyone has typed it
		public bool IsCaptchaRequired(HttpContext context, string? login)
		{
			if (!_options.IsConfigured)
			{
				return false;
			}

			return GetSessionCount(context) >= _options.FailedAttemptsBeforeCaptcha
				|| GetCount(IpKey(context)) >= _options.FailedAttemptsBeforeCaptchaPerIp
				|| (!string.IsNullOrWhiteSpace(login) && GetCount(LoginKey("Captcha", login)) >= _options.FailedAttemptsBeforeCaptchaPerUser);
		}

		public bool IsLocked(string login) => _cache.TryGetValue(LoginKey("Locked", login), out _);

		// Registers a failed attempt with the given login. Returns true when it has just locked that login.
		public bool RegisterFailure(HttpContext context, string login)
		{
			context.Session.SetInt32(SessionKey, GetSessionCount(context) + 1);

			var captchaWindow = TimeSpan.FromMinutes(Math.Max(1, _options.FailedAttemptsWindowMinutes));

			// Attempts sent at the same time must not overwrite each other's count
			lock (_counterLock)
			{
				Increment(IpKey(context), captchaWindow);
				Increment(LoginKey("Captcha", login), captchaWindow);

				if (_options.FailedAttemptsBeforeBlock <= 0)
				{
					return false;
				}

				var blockKey = LoginKey("Block", login);
				if (Increment(blockKey, TimeSpan.FromHours(Math.Max(1, _options.BlockWindowHours))) < _options.FailedAttemptsBeforeBlock)
				{
					return false;
				}

				// Start from zero, so a single mistake after the lock ends doesn't lock the login again
				_cache.Remove(blockKey);
				_cache.Set(LoginKey("Locked", login), true, TimeSpan.FromMinutes(BlockMinutes));
				return true;
			}
		}

		// The IP count is not cleared on success: clearing it would let someone with one valid
		// account reset the limit between guesses.
		public void Reset(HttpContext context, string login)
		{
			context.Session.Remove(SessionKey);
			_cache.Remove(LoginKey("Captcha", login));
			_cache.Remove(LoginKey("Block", login));
		}

		private int Increment(string key, TimeSpan window)
		{
			var count = GetCount(key) + 1;
			_cache.Set(key, count, window);
			return count;
		}

		private int GetCount(string key) => _cache.TryGetValue(key, out int count) ? count : 0;

		private static int GetSessionCount(HttpContext context) => context.Session.GetInt32(SessionKey) ?? 0;

		private static string IpKey(HttpContext context) => $"LoginFailedAttempts:Ip:{context.Connection.RemoteIpAddress}";

		private static string LoginKey(string counter, string login) => $"LoginFailedAttempts:{counter}:{login.Trim().ToUpperInvariant()}";
	}
}
