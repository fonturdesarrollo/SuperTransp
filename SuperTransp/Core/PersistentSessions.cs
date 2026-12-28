using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;

namespace SuperTransp.Core
{
	// Sessions that survive an IIS restart or recycle: the data goes to SQL Server (table dbo.AppSession) and the keys that
	// protect the session cookie and the antiforgery tokens go to a folder.
	public static class PersistentSessions
	{
		private const string SchemaName = "dbo";
		private const string TableName = "AppSession";

		// Returns a warning for the log if the sessions will be kept in memory, or null
		public static string? AddPersistentSessions(this WebApplicationBuilder builder)
		{
			AddKeys(builder);

			var connectionString = builder.Configuration.GetConnectionString("connectionString");
			string? warning = null;

			if (IsTableMissing(connectionString))
			{
				builder.Services.AddDistributedMemoryCache();
				warning = $"The table {SchemaName}.{TableName} does not exist: sessions are kept in memory and are lost when the application restarts. Run Database/AppSession.sql and restart";
			}
			else
			{
				builder.Services.AddDistributedSqlServerCache(options =>
				{
					options.ConnectionString = connectionString;
					options.SchemaName = SchemaName;
					options.TableName = TableName;
				});
			}

			builder.Services.AddSession(options =>
			{
				options.IdleTimeout = TimeSpan.FromHours(8);
				options.Cookie.HttpOnly = true;
				options.Cookie.IsEssential = true;
			});

			return warning;
		}

		// DataProtection:KeysFolder is a folder outside the published one, writable by the application pool. When it is
		// empty the default of ASP.NET Core is used (the user profile), which is enough for development.
		private static void AddKeys(WebApplicationBuilder builder)
		{
			// Fixed name: by default it is the path of the application, and moving it would invalidate every session
			var dataProtection = builder.Services.AddDataProtection().SetApplicationName("SuperTransp");
			var folder = builder.Configuration["DataProtection:KeysFolder"];

			if (string.IsNullOrWhiteSpace(folder)) return;

			dataProtection.PersistKeysToFileSystem(new DirectoryInfo(folder));

			// Encrypted for this machine: a copy of the folder is useless in another one
			if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi(protectToLocalMachine: true);
		}

		// Only true when the database answers that there is no table. If it does not answer (SQL Server still starting after
		// a reboot) the table is assumed to exist, so the application does not stay with sessions in memory.
		private static bool IsTableMissing(string? connectionString)
		{
			try
			{
				using var connection = new SqlConnection(connectionString);
				connection.Open();

				using var cmd = new SqlCommand("SELECT OBJECT_ID(@TableName, 'U')", connection);
				cmd.Parameters.AddWithValue("@TableName", $"{SchemaName}.{TableName}");

				return cmd.ExecuteScalar() is null or DBNull;
			}
			catch (SqlException)
			{
				return false;
			}
		}
	}
}
