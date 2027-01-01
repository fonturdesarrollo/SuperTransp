using SuperTransp.Models;
using Microsoft.Data.SqlClient;
using static SuperTransp.Core.Interfaces;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Data;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using System.Security.Cryptography;
using System.Text;

namespace SuperTransp.Core
{
    public class Security : ISecurity
    {
        private readonly IConfiguration _configuration;
		private string Key = string.Empty;
		private readonly IHttpContextAccessor _httpContextAccessor;
		private const string allowedCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
		private static RSA rsa = RSA.Create();
		private readonly ClientInfoService _clientInfoService;

		public Security(IConfiguration configuration, IHttpContextAccessor httpContextAccessor, ClientInfoService clientInfoService)
		{
			this._configuration = configuration;
			this._httpContextAccessor = httpContextAccessor;
			this.Key = _configuration["Cryptography:Key"];
			_clientInfoService = clientInfoService;
		}

		private SqlConnection GetConnection()
		{
			SqlConnection sqlConnection = new(_configuration.GetConnectionString("connectionString"));
			return sqlConnection;
		}

		public SecurityUserViewModel GetValidUser(string login, string password)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SecurityUserViewModel user = new();
					SqlCommand cmd = new("SELECT dbo.SecurityUser.SecurityUserId, dbo.SecurityUser.SecurityUserDocumentIdNumber, dbo.SecurityUser.Login, dbo.SecurityUser.Password, " +
					" dbo.SecurityUser.FullName, dbo.SecurityUser.SecurityGroupId, " +
					" dbo.SecurityUser.SecurityStatusId, dbo.State.StateId, dbo.State.StateName, dbo.SecurityUser.SecurityUserDateAdded, dbo.SecurityGroup.SecurityGroupName, dbo.SecurityGroup.SecurityGroupDescription" +
					" FROM  dbo.SecurityUser INNER JOIN  dbo.State ON dbo.SecurityUser.StateId = dbo.State.StateId " +
					" INNER JOIN  dbo.SecurityGroup ON dbo.SecurityUser.SecurityGroupId = dbo.SecurityGroup.SecurityGroupId " +
					" WHERE  (dbo.SecurityUser.Login = @Login) AND (dbo.SecurityUser.Password = @Password)", sqlConnection);

					cmd.Parameters.AddWithValue("@Login", login);
					cmd.Parameters.AddWithValue("@Password", password);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							user.SecurityUserId = (int)dr["SecurityUserId"];
							user.FullName = (string)dr["FullName"];
							user.Login = (string)dr["Login"];
							user.Password = (string)dr["Password"];
							user.SecurityGroupId = (int)dr["SecurityGroupId"];
							user.StateId = (int)dr["StateId"];
							user.StateName = (string)dr["StateName"];
							user.SecurityGroupName = (string)dr["SecurityGroupName"];
							user.SecurityGroupDescription = (string)dr["SecurityGroupDescription"];
						}
					}

					return user;
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al obtener el usuario válido {ex.Message}", ex);
			}
		}

		public bool GroupHasAccessToModule(int securityGroupId, int securityModuleId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					using (SqlCommand cmd = new SqlCommand("SELECT * FROM Security_GetUserGroupModuleAccess WHERE SecurityGroupId = @SecurityGroupId AND SecurityModuleId = @SecurityModuleId", sqlConnection))
					{
						cmd.Parameters.Add("@SecurityGroupId", SqlDbType.Int).Value = securityGroupId;
						cmd.Parameters.Add("@SecurityModuleId", SqlDbType.Int).Value = securityModuleId;

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							return dr.HasRows;
						}
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error al verificar el acceso del módulo del grupo", ex);
			}
		}

		public bool IsInactiveLogin(string login)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					using (SqlCommand cmd = new SqlCommand("SELECT * FROM SecurityUser WHERE Login = @Login AND SecurityStatusId = @SecurityStatusId", sqlConnection))
					{
						cmd.Parameters.Add("@Login", SqlDbType.VarChar).Value = login;
						cmd.Parameters.Add("@SecurityStatusId", SqlDbType.Int).Value = 2;

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							return dr.HasRows;
						}
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al verificar el tipo de acceso al modulo {ex.Message}", ex);
			}
		}

		public bool IsBlockedLogin(string login)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					using (SqlCommand cmd = new SqlCommand("SELECT * FROM SecurityUser WHERE Login = @Login AND SecurityStatusId = @SecurityStatusId", sqlConnection))
					{
						cmd.Parameters.Add("@Login", SqlDbType.VarChar).Value = login;
						cmd.Parameters.Add("@SecurityStatusId", SqlDbType.Int).Value = 3;

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							return dr.HasRows;
						}
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al verificar el tipo de acceso al modulo {ex.Message}", ex);
			}
		}

		public bool IsTotalAccess(int securityModuleId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}
					
					var userGroup = _httpContextAccessor.HttpContext?.Session.GetInt32("SecurityGroupId");

					using (SqlCommand cmd = new SqlCommand("SELECT * FROM Security_GetUserGroupModuleAccess WHERE SecurityGroupId = @SecurityGroupId AND SecurityModuleId = @SecurityModuleId AND SecurityAccessTypeId = @SecurityAccessTypeId", sqlConnection))
					{
						cmd.Parameters.Add("@SecurityGroupId", SqlDbType.Int).Value = userGroup;
						cmd.Parameters.Add("@SecurityModuleId", SqlDbType.Int).Value = securityModuleId;
						cmd.Parameters.Add("@SecurityAccessTypeId", SqlDbType.Int).Value = 1; //total access

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							return dr.HasRows;
						}
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al verificar el tipo de acceso al modulo {ex.Message}", ex);
			}
		}

		public bool IsUpdateAccess(int securityModuleId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					var userGroup = _httpContextAccessor.HttpContext?.Session.GetInt32("SecurityGroupId");

					using (SqlCommand cmd = new SqlCommand("SELECT * FROM Security_GetUserGroupModuleAccess WHERE SecurityGroupId = @SecurityGroupId AND SecurityModuleId = @SecurityModuleId AND SecurityAccessTypeId = @SecurityAccessTypeId", sqlConnection))
					{
						cmd.Parameters.Add("@SecurityGroupId", SqlDbType.Int).Value = userGroup;
						cmd.Parameters.Add("@SecurityModuleId", SqlDbType.Int).Value = securityModuleId;
						cmd.Parameters.Add("@SecurityAccessTypeId", SqlDbType.Int).Value = 3; //update access

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							return dr.HasRows;
						}
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al verificar el tipo de acceso al modulo {ex.Message}", ex);
			}
		}

		public List<SecurityGroupModel> GetAllGroups()
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityGroupModel> groups = new();
				SqlCommand cmd = new("SELECT * FROM SecurityGroup WHERE SecurityGroupId <> 1", sqlConnection);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						groups.Add(new SecurityGroupModel
						{
							SecurityGroupId = (int)dr["SecurityGroupId"],
							SecurityGroupName = (string)dr["SecurityGroupName"],
							SecurityGroupDescription = (string)dr["SecurityGroupDescription"]
						});
					}
				}

				return groups.ToList();
			}
		}

		public List<SecurityGroupModel> GetGroupById(int groupId)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityGroupModel> group = new();
				SqlCommand cmd = new("SELECT * FROM SecurityGroup", sqlConnection);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						group.Add(new SecurityGroupModel
						{
							SecurityGroupId = (int)dr["SecurityGroupId"],
							SecurityGroupName = (string)dr["SecurityGroupName"],
							SecurityGroupDescription = (string)dr["SecurityGroupDescription"]
						});
					}
				}

				if (group?.Any() == true)
				{
					var groupIds = GetGroupAccessToGroupByGroupId(groupId)
									.Select(g => g.SecurityGroupAccessId)
									.ToHashSet();

					return group.Where(u => groupIds.Contains(u.SecurityGroupId)).ToList();
				}

				return group.ToList();
			}
		}

		public List<SecurityStatusUserModel> GetAllUsersStatus()
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityStatusUserModel> status = new();
				SqlCommand cmd = new("SELECT * FROM SecurityStatus WHERE SecurityStatusId < @SecurityStatusId", sqlConnection);
				cmd.Parameters.AddWithValue("@SecurityStatusId", 3);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						status.Add(new SecurityStatusUserModel
						{
							SecurityStatusId = (int)dr["SecurityStatusId"],
							SecurityStatusName = (string)dr["SecurityStatusName"],
						});
					}
				}

				return status.ToList();
			}
		}

		public int AddOrEditUser(SecurityUserViewModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("Security_UserAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SecurityUserId", model.SecurityUserId);
						cmd.Parameters.AddWithValue("@SecurityUserDocumentIdNumber", model.SecurityUserDocumentIdNumber);
						cmd.Parameters.AddWithValue("@Login", model.Login);
						cmd.Parameters.AddWithValue("@Password", model.Password);
						cmd.Parameters.AddWithValue("@FullName", model.FullName.ToUpper());
						cmd.Parameters.AddWithValue("@SecurityGroupId", model.SecurityGroupId);
						cmd.Parameters.AddWithValue("@SecurityStatusId", model.SecurityStatusId);
						cmd.Parameters.AddWithValue("@StateId", model.StateId);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						AddLogbook(model.SecurityUserId, false, $"usuario {model.FullName.ToUpper()} login {model.Login} grupo Id {model.SecurityGroupId} estatus {model.SecurityStatusId}");
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir o editar el usuario {ex.Message}", ex);
			}
		}

		public SecurityUserViewModel GetUserById(int securityUserId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SecurityUserViewModel user = new();
					SqlCommand cmd = new("SELECT * FROM SecurityUser WHERE SecurityUserId = @SecurityUserId", sqlConnection);
					cmd.Parameters.AddWithValue("@SecurityUserId", securityUserId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							user.SecurityUserId = (int)dr["SecurityUserId"];
							user.SecurityUserDocumentIdNumber = (int)dr["SecurityUserDocumentIdNumber"];
							user.FullName = (string)dr["FullName"];
							user.Login = (string)dr["Login"];
							user.Password = (string)dr["Password"];
							user.SecurityGroupId = (int)dr["SecurityGroupId"];
							user.StateId = (int)dr["StateId"];
							user.SecurityStatusId = (int)dr["SecurityStatusId"];
						}
					}

					return user;
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error al obtener el usuario por ID", ex);
			}
		}

		public int RegisteredUser(string paramValue, string verifyBy)
		{
			SecurityUserViewModel user = new();
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				string queryParam = verifyBy switch
				{
					"SecurityUserDocumentIdNumber" => "SELECT * FROM SecurityUser WHERE SecurityUserDocumentIdNumber = @ParamValue",
					"Login" => "SELECT * FROM SecurityUser WHERE Login = @ParamValue",
					_ => throw new ArgumentException("Invalid verification parameter")
				};

				SqlCommand cmd = new(queryParam, sqlConnection);
				cmd.Parameters.AddWithValue("@ParamValue", paramValue);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						user.SecurityUserId = (int)dr["SecurityUserId"];
					}
				}

				return user.SecurityUserId;
			}
		}

		public List<SecurityUserViewModel> GetAllUsers()
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SecurityUserViewModel> users = new();
					SqlCommand cmd = new("SELECT * FROM Security_GetAllUsers", sqlConnection);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							users.Add(new SecurityUserViewModel
							{
								SecurityUserDocumentIdNumber = (int)dr["SecurityUserDocumentIdNumber"],
								Login = (string)dr["Login"],
								Password = (string)dr["Password"],
								FullName = (string)dr["FullName"],
								StateName = (string)dr["StateName"],
								SecurityGroupName = (string)dr["SecurityGroupName"],
								SecurityStatusName = (string)dr["SecurityStatusName"],
								SecurityStatusId = (int)dr["SecurityStatusId"],
								SecurityUserId = (int)dr["SecurityUserId"],
								SecurityGroupId = (int)dr["SecurityGroupId"],
								StateId = (int)dr["StateId"],
							});
						}
					}

					return users.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error al obtener todos los usuarios", ex);
			}
		}

		public List<SecurityUserViewModel> GetAllUsersByGroupId(int securityGroupId)
		{
			try
			{
				if(securityGroupId == 1)
				{
					return GetAllUsers();
				}

				List<SecurityUserViewModel> users = new();

				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("SELECT * FROM Security_GetAllUsers", sqlConnection);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							users.Add(new SecurityUserViewModel
							{
								SecurityUserDocumentIdNumber = (int)dr["SecurityUserDocumentIdNumber"],
								Login = (string)dr["Login"],
								Password = (string)dr["Password"],
								FullName = (string)dr["FullName"],
								StateName = (string)dr["StateName"],
								SecurityGroupName = (string)dr["SecurityGroupName"],
								SecurityStatusName = (string)dr["SecurityStatusName"],
								SecurityStatusId = (int)dr["SecurityStatusId"],
								SecurityUserId = (int)dr["SecurityUserId"],
								SecurityGroupId = (int)dr["SecurityGroupId"],
								StateId = (int)dr["StateId"],
							});
						}
					}

					users.ToList();

					if (users?.Any() == true)
					{
						var groupIds = GetGroupAccessToGroupByGroupId(securityGroupId)
										.Select(g => g.SecurityGroupAccessId)
										.ToHashSet();

						return users.Where(u => groupIds.Contains(u.SecurityGroupId)).ToList();
					}
				}

				return users;

			}
			catch (Exception ex)
			{
				throw new Exception("Error al obtener todos los usuarios", ex);
			}
		}

		private List<SecurityGroupAccessToGroup> GetGroupAccessToGroupByGroupId(int securityGroupId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SecurityGroupAccessToGroup> group = new();
					SqlCommand cmd = new("SELECT * FROM SecurityGroupAccessToGroup WHERE SecurityGroupId = @SecurityGroupId", sqlConnection);
					cmd.Parameters.AddWithValue("@SecurityGroupId", securityGroupId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							group.Add(new SecurityGroupAccessToGroup
							{
								SecurityGroupAccessToGroupId = (int)dr["SecurityGroupAccessToGroupId"],
								SecurityGroupId = (int)dr["SecurityGroupId"],
								SecurityGroupAccessId = (int)dr["SecurityGroupAccessId"],
							});
						}
					}

					return group.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error al obtener todos los grupo permisos por grupo", ex);
			}
		}

		public List<SecurityUserViewModel> GetAllUsersByStateId(int stateId)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					List<SecurityUserViewModel> users = new();
					SqlCommand cmd = new("SELECT * FROM Security_GetAllUsers WHERE StateId = @StateId", sqlConnection);
					cmd.Parameters.AddWithValue("@StateId", stateId);

					using (SqlDataReader dr = cmd.ExecuteReader())
					{
						while (dr.Read())
						{
							users.Add(new SecurityUserViewModel
							{
								SecurityUserDocumentIdNumber = (int)dr["SecurityUserDocumentIdNumber"],
								Login = (string)dr["Login"],
								Password = (string)dr["Password"],
								FullName = (string)dr["FullName"],
								StateName = (string)dr["StateName"],
								SecurityGroupName = (string)dr["SecurityGroupName"],
								SecurityStatusName = (string)dr["SecurityStatusName"],
								SecurityStatusId = (int)dr["SecurityStatusId"],
								SecurityUserId = (int)dr["SecurityUserId"],
								SecurityGroupId = (int)dr["SecurityGroupId"],
								StateId = (int)dr["StateId"],
							});
						}
					}

					return users.ToList();
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error al obtener todos los usuarios por estado ID", ex);
			}
		}

		public int AddOrEditGroup(SecurityGroupModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("Security_GroupAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SecurityGroupId", model.SecurityGroupId);
						cmd.Parameters.AddWithValue("@SecurityGroupName", model.SecurityGroupName);
						cmd.Parameters.AddWithValue("@SecurityGroupDescription", model.SecurityGroupDescription);

						result = Convert.ToInt32(cmd.ExecuteScalar());
					}
				}
				return result;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al añadir o editar el grupo de seguridad", ex);
			}
		}

		public int AddOrEditModule(SecurityModuleModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("Security_ModuleAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SecurityModuleId", model.SecurityModuleId);
						cmd.Parameters.AddWithValue("@SecurityModuleName", model.SecurityModuleName);
						cmd.Parameters.AddWithValue("@SecurityModuleDescription", model.SecurityModuleDescription);

						result = Convert.ToInt32(cmd.ExecuteScalar());
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al añadir o editar el módulo de seguridad", ex);
			}
		}

		public List<SecurityModuleModel> GetModuleById(int securityModuleId)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityModuleModel> module = new();
				SqlCommand cmd = new("SELECT * FROM SecurityModule WHERE SecurityModuleId = @SecurityModuleId", sqlConnection);
				cmd.Parameters.AddWithValue("@SecurityModuleId", securityModuleId);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						module.Add(new SecurityModuleModel
						{
							SecurityModuleId = (int)dr["SecurityModuleId"],
							SecurityModuleName = (string)dr["SecurityModuleName"],
							SecurityModuleDescription = (string)dr["SecurityModuleDescription"],
						});
					}
				}

				return module.ToList();
			}
		}

		public List<SecurityModuleModel> GetAllModules()
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityModuleModel> modules = new();
				SqlCommand cmd = new("SELECT * FROM SecurityModule", sqlConnection);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						modules.Add(new SecurityModuleModel
						{
							SecurityModuleId = (int)dr["SecurityModuleId"],
							SecurityModuleName = (string)dr["SecurityModuleName"],
							SecurityModuleDescription = (string?)dr["SecurityModuleDescription"]
						});
					}
				}

				return modules.ToList();
			}
		}

		public List<SecurityModuleModel> GetModulesByGroupId(int groupId)
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityModuleModel> modules = new();
				SqlCommand cmd = new("SELECT * FROM SecurityGroupModule WHERE SecurityGroupId = @SecurityGroupId ORDER BY SecurityGroupModule.SecurityModuleId", sqlConnection);
				cmd.Parameters.AddWithValue("@SecurityGroupId", groupId);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						modules.Add(new SecurityModuleModel
						{
							SecurityModuleId = (int)dr["SecurityModuleId"]
						});
					}
				}

				return modules.ToList();
			}
		}

		public List<SecurityAccessTypeModel> GetAllAccessTypes()
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityAccessTypeModel> accessTypes = new();
				SqlCommand cmd = new("SELECT * FROM SecurityAccessType", sqlConnection);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						accessTypes.Add(new SecurityAccessTypeModel
						{
							SecurityAccessTypeId = (int)dr["SecurityAccessTypeId"],
							SecurityAccessTypeName = (string)dr["SecurityAccessTypeName"]
						});
					}
				}

				return accessTypes.ToList();
			}
		}

		public List<SecurityGroupModuleModel> GetAllSecurityGroupModuleDetail()
		{
			using (SqlConnection sqlConnection = GetConnection())
			{
				if (sqlConnection.State == ConnectionState.Closed)
				{
					sqlConnection.Open();
				}

				List<SecurityGroupModuleModel> groupModulesDetail = new();
				SqlCommand cmd = new("SELECT * FROM Security_SecurityGroupModuleDetail", sqlConnection);

				using (SqlDataReader dr = cmd.ExecuteReader())
				{
					while (dr.Read())
					{
						groupModulesDetail.Add(new SecurityGroupModuleModel
						{
							SecurityGroupModuleId = (int)dr["SecurityGroupModuleId"],
							SecurityGroupId = (int)dr["SecurityGroupId"],
							SecurityGroupName = (string)dr["SecurityGroupName"],
							SecurityModuleId = (int)dr["SecurityModuleId"],
							SecurityModuleName = (string)dr["SecurityModuleName"],
							SecurityAccessTypeId = (int)dr["SecurityAccessTypeId"],
							SecurityAccessTypeName = (string)dr["SecurityAccessTypeName"]
						});
					}
				}

				return groupModulesDetail.ToList();
			}
		}

		public int AddOrEditGroupModules(SecurityGroupModuleModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("Security_GroupModuleAddOrEdit", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SecurityGroupModuleId", model.SecurityGroupModuleId);
						cmd.Parameters.AddWithValue("@SecurityGroupId", model.SecurityGroupId);
						cmd.Parameters.AddWithValue("@SecurityModuleId", model.SecurityModuleId);
						cmd.Parameters.AddWithValue("@SecurityAccessTypeId", model.SecurityAccessTypeId);

						result = Convert.ToInt32(cmd.ExecuteScalar());
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al añadir o editar los módulos de grupo de seguridad", ex);
			}
		}
		public int DeleteGroupModules(int securityGroupModuleId)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (securityGroupModuleId != 0)
					{
						SqlCommand cmd = new("DELETE FROM SecurityGroupModule WHERE SecurityGroupModuleId = @SecurityGroupModuleId", sqlConnection);
						cmd.Parameters.AddWithValue("@SecurityGroupModuleId", securityGroupModuleId);

						result = cmd.ExecuteNonQuery();
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al eliminar los módulos de grupo de seguridad", ex);
			}
		}

		public int ChangePassword(SecurityUserViewModel model)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (model != null)
					{
						SqlCommand cmd = new("Security_ChangePassword", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SecurityUserId", model.SecurityUserId);
						cmd.Parameters.AddWithValue("@Password", model.NewPassword);

						result = Convert.ToInt32(cmd.ExecuteScalar());
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al cambiar el password", ex);
			}
		}

		public int ResetPassword(int securityUserId)
		{
			int result = 0;
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					if (securityUserId != 0)
					{
						SqlCommand cmd = new("Security_ResetPassword", sqlConnection)
						{
							CommandType = System.Data.CommandType.StoredProcedure
						};

						cmd.Parameters.AddWithValue("@SecurityUserId", securityUserId);

						result = Convert.ToInt32(cmd.ExecuteScalar());

						AddLogbook(0, false, "Restablecio la clave a su version inicial");
					}
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception("Error al restablecer el password", ex);
			}
		}

		public bool OldPasswordValid(int securityUserId, string oldPassword)
		{
			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					using (SqlCommand cmd = new SqlCommand("SELECT * FROM SecurityUser WHERE SecurityUserId = @SecurityUserId AND Password = @Password", sqlConnection))
					{
						cmd.Parameters.Add("@SecurityUserId", SqlDbType.Int).Value = securityUserId;
						cmd.Parameters.Add("@Password", SqlDbType.VarChar).Value = oldPassword;

						using (SqlDataReader dr = cmd.ExecuteReader())
						{
							return dr.HasRows;
						}
					}
				}
			}
			catch (Exception ex)
			{
				throw new Exception("Error al verificar el password anterior", ex);
			}
		}

		public string? Encrypt(string plainText)
		{
			using (Aes aes = Aes.Create())
			{
				aes.Key = Encoding.UTF8.GetBytes(Key);
				aes.IV = new byte[16];

				using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
				using (var ms = new MemoryStream())
				{
					using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
					using (var writer = new StreamWriter(cs))
					{
						writer.Write(plainText);
					}
					return Convert.ToBase64String(ms.ToArray());
				}
			}
		}

		public string Decrypt(string encryptedText)
		{
			using (Aes aes = Aes.Create())
			{
				aes.Key = Encoding.UTF8.GetBytes(Key);
				aes.IV = new byte[16];

				using (var decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
				using (var ms = new MemoryStream(Convert.FromBase64String(encryptedText)))
				using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read))
				using (var reader = new StreamReader(cs))
				{
					return reader.ReadToEnd();
				}
			}
		}

		public int AddLogbook(int processId, bool isDeleteAction, string actionDescription)
		{
			int result = 0;
			string addEditDelete = processId == 0 ? "Agrego" : "Modifico";

			try
			{
				using (SqlConnection sqlConnection = GetConnection())
				{
					if (sqlConnection.State == ConnectionState.Closed)
					{
						sqlConnection.Open();
					}

					SqlCommand cmd = new("Security_LogbookAdd", sqlConnection)
					{
						CommandType = System.Data.CommandType.StoredProcedure
					};

					var client = _clientInfoService.GetClientDetails();
					var userFullName = _httpContextAccessor.HttpContext?.Session.GetString("FullName");
					var userLogin = _httpContextAccessor.HttpContext?.Session.GetString("UserLogin");
					var userState = _httpContextAccessor.HttpContext?.Session.GetString("StateName");
					var deviceIP = _httpContextAccessor.HttpContext?.Session.GetString("DeviceIP");
					var userId = _httpContextAccessor.HttpContext?.Session.GetInt32("SecurityUserId");

					if (isDeleteAction)
					{
						addEditDelete = "Elimino";
					}					

					cmd.Parameters.AddWithValue("@SecurityUserId", userId == null ? 0 : userId);
					cmd.Parameters.AddWithValue("@DeviceIP", !string.IsNullOrEmpty(deviceIP) ? deviceIP : "API");
					cmd.Parameters.AddWithValue("@DeviceType", client.DeviceType);
					cmd.Parameters.AddWithValue("@DeviceBrowser", client.Browser);
					cmd.Parameters.AddWithValue("@DeviceOperatingSystem", client.OperatingSystem);
					cmd.Parameters.AddWithValue("@UserFullName", !string.IsNullOrEmpty(userFullName) ? userFullName : "API");
					cmd.Parameters.AddWithValue("@UserLogin", !string.IsNullOrEmpty(userLogin) ? userLogin : "API");
					cmd.Parameters.AddWithValue("@UserState", !string.IsNullOrEmpty(userState) ? userState : "API");
					cmd.Parameters.AddWithValue("@ActionDescription",  $"{addEditDelete} {actionDescription}");

					result = Convert.ToInt32(cmd.ExecuteScalar());					
				}

				return result;
			}
			catch (Exception ex)
			{
				throw new Exception($"Error al añadir el logbook {ex.Message}", ex);
			}
		}

		// Logs that a login was locked after too many failed attempts. Apart from AddLogbook because nobody is
		// logged in yet: the user is the owner of the login, and the device, whoever made the last attempt
		public void AddLoginLockLogbook(string login, int failedAttempts, int lockMinutes)
		{
			login = login.Trim();

			int userId = 0;
			// What was typed is not logged when there is no such user: it could be a password typed in the wrong field
			string userLogin = "USUARIO INEXISTENTE";
			string userFullName = "USUARIO INEXISTENTE";
			string userState = "NO DISPONIBLE";

			using SqlConnection sqlConnection = GetConnection();
			sqlConnection.Open();

			// Trimmed like the attempt counters, because some stored logins have spaces around
			using (SqlCommand cmd = new("SELECT TOP 1 u.SecurityUserId, u.Login, u.FullName, s.StateName FROM SecurityUser u" +
				" LEFT JOIN State s ON s.StateId = u.StateId WHERE LTRIM(RTRIM(u.Login)) = @Login", sqlConnection))
			{
				cmd.Parameters.AddWithValue("@Login", login);

				using SqlDataReader dr = cmd.ExecuteReader();

				// Compared again because SQL Server also matches other spellings, which don't lock this user
				if (dr.Read() && string.Equals(dr["Login"].ToString()?.Trim(), login, StringComparison.OrdinalIgnoreCase))
				{
					userId = (int)dr["SecurityUserId"];
					userLogin = login;
					userFullName = dr["FullName"].ToString() ?? "";
					userState = dr["StateName"] is string stateName ? stateName : userState;
				}
			}

			var client = _clientInfoService.GetClientDetails();
			var deviceIP = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

			using SqlCommand logCmd = new("Security_LogbookAdd", sqlConnection) { CommandType = CommandType.StoredProcedure };

			logCmd.Parameters.AddWithValue("@SecurityUserId", userId);
			logCmd.Parameters.AddWithValue("@DeviceIP", (object?)deviceIP ?? DBNull.Value);
			logCmd.Parameters.AddWithValue("@DeviceType", (object?)client.DeviceType ?? DBNull.Value);
			logCmd.Parameters.AddWithValue("@DeviceBrowser", (object?)client.Browser ?? DBNull.Value);
			logCmd.Parameters.AddWithValue("@DeviceOperatingSystem", (object?)client.OperatingSystem ?? DBNull.Value);
			logCmd.Parameters.AddWithValue("@UserFullName", userFullName);
			logCmd.Parameters.AddWithValue("@UserLogin", userLogin);
			logCmd.Parameters.AddWithValue("@UserState", userState);
			logCmd.Parameters.AddWithValue("@ActionDescription",
				$"Bloqueo temporal de {lockMinutes} minutos por {failedAttempts} intentos fallidos al iniciar sesión");

			logCmd.ExecuteNonQuery();
		}

		// Text of a logbook row as shown in the grid; accent and case insensitive
		private const string LogbookSearchText = @"CONCAT(SecurityLogbookId, ' ',
				CONVERT(varchar(10), SecurityLogbookDate, 103), ' ',
				RIGHT(CONCAT('0', (DATEPART(HOUR, SecurityLogbookDate) + 11) % 12 + 1), 2), ':',
				RIGHT(CONCAT('0', DATEPART(MINUTE, SecurityLogbookDate)), 2), ' ',
				CASE WHEN DATEPART(HOUR, SecurityLogbookDate) < 12 THEN @Am ELSE @Pm END, ' ',
				ISNULL(DeviceType, 'NO DISPONIBLE'), ' ', ISNULL(DeviceOperatingSystem, 'NO DISPONIBLE'), ' ',
				ISNULL(DeviceBrowser, 'NO DISPONIBLE'), ' ', DeviceIP, ' ', UserFullName, ' ', UserLogin, ' ',
				UserState, ' ', ActionDescription) COLLATE Latin1_General_CI_AI";

		// LIKE wildcards typed by the user are searched literally
		private static string EscapeLike(string value) =>
			value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

		public async Task<object> GetLogbookServerSideAsync(
			int draw, int start, int length, string searchValue,
			string selectedStateName, string filterType, int securityGroupId)
		{
			// Whole months, so that in January the previous month is December of the previous year
			DateTime currentMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
			DateTime fromDate = filterType == "currentMonth" ? currentMonth : currentMonth.AddMonths(-1);
			DateTime toDate = currentMonth.AddMonths(1);

			bool hasStateFilter = !string.IsNullOrEmpty(selectedStateName) &&
								  selectedStateName.ToLower() != "todos los estados";

			string whereClause = "WHERE SecurityLogbookDate >= @FromDate AND SecurityLogbookDate < @ToDate";
			if (securityGroupId != 1) whereClause += "  AND SecurityUserId <> 1";
			if (hasStateFilter) whereClause += " AND UserState = @StateName";

			// Every typed word must appear in some visible column, in any order.
			// Capped because SQL Server rejects queries with too many parameters
			string[] searchWords = (searchValue ?? "")
				.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Take(200)
				.ToArray();
			for (int i = 0; i < searchWords.Length; i++)
				whereClause += $@" AND {LogbookSearchText} LIKE @Search{i} ESCAPE '\'";

			void AddSearchParameters(SqlCommand cmd)
			{
				if (searchWords.Length == 0) return;

				// Same AM/PM text the "fecha" column shows, which depends on the server culture
				var dateFormat = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat;
				cmd.Parameters.Add("@Am", SqlDbType.VarChar, 20).Value = dateFormat.AMDesignator;
				cmd.Parameters.Add("@Pm", SqlDbType.VarChar, 20).Value = dateFormat.PMDesignator;
				for (int i = 0; i < searchWords.Length; i++)
					cmd.Parameters.Add($"@Search{i}", SqlDbType.VarChar, 8000).Value = $"%{EscapeLike(searchWords[i])}%";
			}

			await using var cn = GetConnection();
			await cn.OpenAsync();

			// CONTAR
			var countCmd = cn.CreateCommand();
			countCmd.CommandText = $"SELECT COUNT(*) FROM dbo.SecurityLogbook {whereClause}";
			if (hasStateFilter) countCmd.Parameters.AddWithValue("@StateName", selectedStateName);
			countCmd.Parameters.Add("@FromDate", SqlDbType.DateTime).Value = fromDate;
			countCmd.Parameters.Add("@ToDate", SqlDbType.DateTime).Value = toDate;
			AddSearchParameters(countCmd);
			int recordsFiltered = (int)await countCmd.ExecuteScalarAsync();

			// DATOS
			var dataCmd = cn.CreateCommand();
			dataCmd.CommandText = $@"
			SELECT SecurityLogbookId, SecurityLogbookDate, DeviceType, DeviceOperatingSystem,
				   DeviceBrowser, DeviceIP, UserFullName, UserLogin, UserState, ActionDescription
			FROM dbo.SecurityLogbook
			{whereClause}
			ORDER BY SecurityLogbookId DESC
			OFFSET @Start ROWS FETCH NEXT @Length ROWS ONLY";
			dataCmd.Parameters.AddWithValue("@Start", start);
			dataCmd.Parameters.AddWithValue("@Length", length);
			if (hasStateFilter) dataCmd.Parameters.AddWithValue("@StateName", selectedStateName);
			dataCmd.Parameters.Add("@FromDate", SqlDbType.DateTime).Value = fromDate;
			dataCmd.Parameters.Add("@ToDate", SqlDbType.DateTime).Value = toDate;
			AddSearchParameters(dataCmd);

			var data = new List<object>();
			using var dr = await dataCmd.ExecuteReaderAsync();
			while (await dr.ReadAsync())
			{
				data.Add(new
				{
					id = dr.GetInt32(0),
					fecha = dr.GetDateTime(1).ToString("dd/MM/yyyy hh:mm tt"),
					dispositivo = dr.IsDBNull(2) ? "NO DISPONIBLE" : dr.GetString(2),
					os = dr.IsDBNull(3) ? "NO DISPONIBLE" : dr.GetString(3),
					navegador = dr.IsDBNull(4) ? "NO DISPONIBLE" : dr.GetString(4),
					ip = dr.GetString(5),
					nombre = dr.GetString(6),
					login = dr.GetString(7),
					estado = dr.GetString(8),
					accion = dr.GetString(9)
				});
			}

			return new { draw, recordsTotal = recordsFiltered, recordsFiltered, data };
		}

		public string GeneratePublicKey()
		{
			byte[] byteArray = new byte[6];
			RandomNumberGenerator.Fill(byteArray);
			return new string(byteArray.Select(b => allowedCharacters[b % allowedCharacters.Length]).ToArray());
		}

		public bool ValidateKey(string key, byte[] sign)
		{
			return rsa.VerifyData(Encoding.UTF8.GetBytes(key), sign, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
		}

		private static byte[] SignPublicKey(string key)
		{
			return rsa.SignData(Encoding.UTF8.GetBytes(key), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
		}
	}
}
