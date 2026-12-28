using System.Text;
using Microsoft.Data.SqlClient;
using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Core
{
	// Command line task, run on the server after Database/SecurityUser_password_hash.sql; it does not start the web site:
	//   dotnet SuperTransp.dll --create-temporary-passwords <file.csv>                 every user without a password hash
	//   dotnet SuperTransp.dll --create-temporary-passwords <file.csv> --login <name>  only that user, even with a hash
	// Writes the temporary passwords to the file (the only place where they can be read) and removes the old passwords.
	public static class TemporaryPasswordsCommand
	{
		private const string Option = "--create-temporary-passwords";
		private const int InactiveStatusId = 2;

		private sealed record PendingUser(int Id, string Login, string FullName, string GroupName, string StateName);

		public static bool IsRequested(string[] args) => args.Contains(Option);

		public static int Run(IServiceProvider services, string[] args)
		{
			var file = ValueOf(args, Option);
			var login = ValueOf(args, "--login");

			if (file == null || (args.Contains("--login") && login == null))
			{
				Console.Error.WriteLine($"Uso: {Option} <archivo.csv> [--login <usuario>]");
				return 1;
			}

			if (File.Exists(file))
			{
				Console.Error.WriteLine($"El archivo ya existe: {file}. Indique otro nombre.");
				return 1;
			}

			using var scope = services.CreateScope();
			var security = scope.ServiceProvider.GetRequiredService<ISecurity>();
			var connectionString = scope.ServiceProvider.GetRequiredService<IConfiguration>().GetConnectionString("connectionString");

			using var connection = new SqlConnection(connectionString);
			connection.Open();

			var users = GetUsers(connection, login);

			if (users.Count == 0)
			{
				Console.WriteLine("No hay usuarios pendientes.");
				return login == null ? 0 : 1;
			}

			// CreateNew: never overwrites a previous list, whose passwords could not be recovered
			var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
			if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

			// BOM and semicolons, so Excel in Spanish opens it correctly
			using var writer = new StreamWriter(file, new UTF8Encoding(true), options) { AutoFlush = true };
			writer.WriteLine("Usuario;Nombre;Grupo;Estado;Clave temporal");

			foreach (var user in users)
			{
				var password = PasswordPolicy.GenerateTemporary();

				// The file first: if the process stops in between, the user is still pending and gets another one next time
				writer.WriteLine(string.Join(';', new[] { user.Login, user.FullName, user.GroupName, user.StateName, password }.Select(CsvField)));
				security.SetPassword(user.Id, password, mustChange: true);
			}

			Console.WriteLine($"Claves temporales creadas: {users.Count}. Archivo: {Path.GetFullPath(file)}");
			Console.WriteLine("Entregue cada clave por un medio seguro y borre el archivo al terminar.");

			return 0;
		}

		private static List<PendingUser> GetUsers(SqlConnection connection, string? login)
		{
			// Inactive users do not get a password: it is set with "Restablecer contraseña" if they are activated again
			const string columns = @"SELECT u.SecurityUserId, u.Login, u.FullName, g.SecurityGroupName, s.StateName
				FROM SecurityUser u
				INNER JOIN SecurityGroup g ON g.SecurityGroupId = u.SecurityGroupId
				INNER JOIN State s ON s.StateId = u.StateId";

			using var cmd = connection.CreateCommand();

			if (login == null)
			{
				cmd.CommandText = $"{columns} WHERE u.PasswordHash IS NULL AND u.SecurityStatusId <> @InactiveStatusId ORDER BY s.StateName, u.FullName";
				cmd.Parameters.AddWithValue("@InactiveStatusId", InactiveStatusId);
			}
			else
			{
				cmd.CommandText = $"{columns} WHERE u.Login = @Login";
				cmd.Parameters.AddWithValue("@Login", login);
			}

			var users = new List<PendingUser>();
			using var dr = cmd.ExecuteReader();
			while (dr.Read())
			{
				users.Add(new PendingUser((int)dr["SecurityUserId"], dr["Login"].ToString()!, dr["FullName"].ToString()!,
					dr["SecurityGroupName"].ToString()!, dr["StateName"].ToString()!));
			}

			return users;
		}

		private static string? ValueOf(string[] args, string option)
		{
			int index = Array.IndexOf(args, option);
			var value = index >= 0 && index + 1 < args.Length ? args[index + 1] : null;

			return string.IsNullOrWhiteSpace(value) || value.StartsWith("--") ? null : value;
		}

		// The apostrophe stops Excel from running a name as a formula
		private static string CsvField(string value)
		{
			if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;

			return $"\"{value.Replace("\"", "\"\"")}\"";
		}
	}
}
