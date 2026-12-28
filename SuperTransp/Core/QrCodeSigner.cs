using System.Security.Cryptography;
using System.Text;

namespace SuperTransp.Core
{
	/// <summary>
	/// Signs and verifies the code carried by the driver QR (verification page QR/DriverData).
	/// Format: "{organization GUID}|{partner number}|{signature}". The organization GUID is shared by every
	/// partner of the organization and partner numbers are sequential, so without a signature anyone holding a
	/// single valid QR could walk through all the partners of that organization.
	/// </summary>
	public class QrCodeSigner
	{
		private const int MinimumKeyLength = 32;

		private readonly byte[] _key;

		/// <summary>Problem with the configuration that development tolerates; null when the key is correct.</summary>
		public string? Warning { get; }

		public QrCodeSigner(IConfiguration configuration, IHostEnvironment environment)
		{
			var signingKey = configuration["Qr:SigningKey"];
			var jwtKey = configuration["Jwt:SecretKey"];
			var problem = FindProblem(signingKey, jwtKey);

			if (problem == null)
			{
				_key = Encoding.UTF8.GetBytes(signingKey!);
				return;
			}

			// Printed codes last for years: they must not depend on a key that is changed for other reasons
			if (!environment.IsDevelopment())
			{
				throw new InvalidOperationException(problem);
			}

			// Development works without new settings; these codes are not valid in production
			_key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(jwtKey ?? string.Empty), Encoding.UTF8.GetBytes("supertransp-qr-v1"));
			Warning = problem + " En desarrollo se usa una clave provisional.";
		}

		private static string? FindProblem(string? signingKey, string? jwtKey)
		{
			if (string.IsNullOrWhiteSpace(signingKey))
				return "Falta la clave para firmar los códigos QR: configure 'Qr:SigningKey' en appsettings.json.";

			if (signingKey.Length < MinimumKeyLength)
				return $"La clave 'Qr:SigningKey' es muy corta: debe tener al menos {MinimumKeyLength} caracteres.";

			if (signingKey == jwtKey)
				return "La clave 'Qr:SigningKey' debe ser distinta de 'Jwt:SecretKey'.";

			return null;
		}

		public string BuildDriverCode(string publicTransportGroupGUID, int partnerNumber)
		{
			return $"{publicTransportGroupGUID}|{partnerNumber}|{Sign(publicTransportGroupGUID, partnerNumber)}";
		}

		/// <summary>True when the code is well formed and its signature is valid.</summary>
		public bool TryParseDriverCode(string? driverCode, out string publicTransportGroupGUID, out int partnerNumber)
		{
			publicTransportGroupGUID = string.Empty;
			partnerNumber = 0;

			if (string.IsNullOrWhiteSpace(driverCode)) return false;

			var parts = driverCode.Split('|');
			// Only signed codes exist: "guid|partner|signature"
			if (parts.Length != 3) return false;
			if (string.IsNullOrWhiteSpace(parts[0]) || parts[0].Length > 100) return false;
			if (!int.TryParse(parts[1], out var partner) || partner <= 0) return false;

			var expected = Encoding.ASCII.GetBytes(Sign(parts[0], partner));
			var received = Encoding.ASCII.GetBytes(parts[2]);
			if (!CryptographicOperations.FixedTimeEquals(expected, received)) return false;

			publicTransportGroupGUID = parts[0];
			partnerNumber = partner;
			return true;
		}

		private string Sign(string publicTransportGroupGUID, int partnerNumber)
		{
			var hash = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{publicTransportGroupGUID}|{partnerNumber}"));

			// 128 bits are enough and keep the QR small; base64url so it is safe inside the URL
			return Convert.ToBase64String(hash, 0, 16).TrimEnd('=').Replace('+', '-').Replace('/', '_');
		}
	}
}
