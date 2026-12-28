using System.Security.Cryptography;

namespace SuperTransp.Core
{
	// Rules for the passwords chosen by the users, and generator of the temporary ones
	public static class PasswordPolicy
	{
		public const int MinimumLength = 10;

		// Returns the message for the user, or null if the password is acceptable
		public static string? Validate(string? password, string? login, int? documentIdNumber)
		{
			if (string.IsNullOrEmpty(password) || password.Length < MinimumLength)
				return $"La clave debe tener al menos {MinimumLength} caracteres.";

			if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
				return "La clave debe tener letras y números.";

			if (!string.IsNullOrWhiteSpace(login) && password.Contains(login.Trim(), StringComparison.OrdinalIgnoreCase))
				return "La clave no puede contener el nombre de usuario.";

			if (documentIdNumber > 0 && password.Contains(documentIdNumber.Value.ToString()))
				return "La clave no puede contener la cédula.";

			return null;
		}

		// Without characters that are easy to confuse (0/O, 1/l/I)
		public static string GenerateTemporary() =>
			RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789", 12);
	}
}
