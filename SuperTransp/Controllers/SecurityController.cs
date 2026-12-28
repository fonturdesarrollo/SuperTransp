using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Options;
using SuperTransp.Core;
using SuperTransp.Models;
using static SuperTransp.Core.Interfaces;
using SuperTransp.Middleware;

namespace SuperTransp.Controllers
{
    public class SecurityController : BaseController
    {
        private readonly ISecurity _security;
        private readonly IGeography _geography;
        private readonly LoginAttempts _loginAttempts;
        private readonly IReCaptchaVerifier _reCaptcha;
        private readonly ReCaptchaOptions _reCaptchaOptions;

        public SecurityController(ISecurity security, IGeography geography, LoginAttempts loginAttempts,
            IReCaptchaVerifier reCaptcha, IOptions<ReCaptchaOptions> reCaptchaOptions)
        {
            _security = security;
            _geography = geography;
            _loginAttempts = loginAttempts;
            _reCaptcha = reCaptcha;
            _reCaptchaOptions = reCaptchaOptions.Value;
        }

        // Métodos auxiliares para validaciones de sesión y acceso
        private bool IsUserLoggedIn() => !string.IsNullOrEmpty(HttpContext.Session.GetString("SecurityUserId"));
        private int? GetSessionInt(string key) => HttpContext.Session.GetInt32(key);
        private bool HasAccessToModule(int moduleId) =>
            GetSessionInt("SecurityGroupId") == 1 ||
            _security.GroupHasAccessToModule(GetSessionInt("SecurityGroupId") ?? 0, moduleId);

        // Same scope as the lists of the user forms: administrators (group 1) manage everyone; the others, only users of
        // the groups assigned to theirs (table SecurityGroupAccessToGroup, never the administrators) and, without the
        // states module (6), of their own state. Never trust the values of the form alone.
        private bool CanManageUser(int userGroupId, int userStateId)
        {
            int? groupId = GetSessionInt("SecurityGroupId");

            if (groupId == 1) return true;

            if (groupId is null || userGroupId == 1) return false;

            return _security.GetGroupById(groupId.Value).Any(group => group.SecurityGroupId == userGroupId) &&
                (HasAccessToModule(6) || userStateId == GetSessionInt("StateId"));
        }

        [AllowAnonymous]
        public IActionResult Login()
        {
            foreach (var key in new[]
            {
                "SecurityUserId", "FullName", "UserLogin", "SecurityGroupId", "StateId", "StateName",
                "DeviceIP", "SystemVersion", "SecurityGroupName", "SecurityGroupDescription"
            })
                HttpContext.Session.Remove(key);

            // The failed-attempt counters are kept on purpose: reloading the page must not skip the captcha
            return LoginView();
        }

        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> Login(SecurityUserViewModel model)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(model.Login) || string.IsNullOrEmpty(model.Password))
                {
                    ViewBag.InvalidUser = "true";
                    return LoginView();
                }

                // After too many failed attempts the captcha must be solved before the credentials
                // are even looked up, so they can't be guessed or used to probe for valid users
                if (_loginAttempts.IsCaptchaRequired(HttpContext))
                {
                    var token = Request.Form["g-recaptcha-response"].ToString();
                    var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
                    if (!await _reCaptcha.VerifyAsync(token, remoteIp, HttpContext.RequestAborted))
                    {
                        ViewBag.InvalidUser = "captcha";
                        return LoginView();
                    }
                }

                if (_security.IsInactiveLogin(model.Login))
                {
                    ViewBag.InvalidUser = "inactive";
                    return LoginView();
                }

                if (_security.IsBlockedLogin(model.Login))
                {
                    ViewBag.InvalidUser = "blocked";
                    return LoginView();
                }

                var validUser = _security.GetValidUser(model.Login, model.Password);

                if (validUser != null && validUser.SecurityUserId != 0)
                {
                    _loginAttempts.Reset(HttpContext, model.Login);
                    SetUserSession(validUser);

                    if (validUser.MustChangePassword)
                        return RedirectToAction("ChangePassword");

                    return RedirectToStartPage(validUser.SecurityGroupId);
                }

                HandleLoginAttempts(model.Login);
                return LoginView();
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        private IActionResult RedirectToStartPage(int securityGroupId)
        {
            // Not HasAccessToModule: it is always true for the administrators (group 1)
            if (_security.GroupHasAccessToModule(securityGroupId, ReportsController.DashboardOnlyModuleId))
            {
                return RedirectToAction("Dashboard", "Reports");
            }

            return RedirectToAction("Index", "Home");
        }

        private void SetUserSession(SecurityUserViewModel user)
        {
            HttpContext.Session.SetInt32(RequireSessionFilter.MustChangePasswordKey, user.MustChangePassword ? 1 : 0);
            HttpContext.Session.SetInt32("SecurityUserId", user.SecurityUserId);
            HttpContext.Session.SetString("FullName", user.FullName ?? "");
            HttpContext.Session.SetString("UserLogin", user.Login ?? "");
            HttpContext.Session.SetInt32("SecurityGroupId", user.SecurityGroupId);
            HttpContext.Session.SetInt32("StateId", user.StateId);
            HttpContext.Session.SetString("StateName", user.StateName ?? "");
            HttpContext.Session.SetString("DeviceIP", HttpContext.Connection.RemoteIpAddress?.ToString() ?? "");
            HttpContext.Session.SetString("SystemVersion", "1.0 r1");
            HttpContext.Session.SetString("SecurityGroupName", user.SecurityGroupName ?? "");
            HttpContext.Session.SetString("SecurityGroupDescription", user.SecurityGroupDescription ?? "");
        }

        // Counts the failure; blocks the user in the database when it reaches ReCaptcha:FailedAttemptsBeforeBlock
        private void HandleLoginAttempts(string login)
        {
            if (_loginAttempts.RegisterFailure(HttpContext, login))
            {
                _security.BlockLogin(login);
                ViewBag.InvalidUser = "blocked";
            }
            else
            {
                ViewBag.InvalidUser = "true";
            }
        }

        // Login view, with the captcha when the failed attempts reached the limit
        private IActionResult LoginView()
        {
            if (_loginAttempts.IsCaptchaRequired(HttpContext))
            {
                ViewData["ReCaptchaSiteKey"] = _reCaptchaOptions.SiteKey;
            }

            return View("Login");
        }

        public IActionResult AddUser()
        {
            try
            {
                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                if (!HasAccessToModule(8))
                    return RedirectToAction("Login", "Security");

                var model = new SecurityUserViewModel();
                int? groupId = GetSessionInt("SecurityGroupId");
                int? stateId = GetSessionInt("StateId");

                if (groupId.HasValue)
                {
                    if (groupId != 1)
                    {
                        if (_security.GroupHasAccessToModule(groupId.Value, 6))
                            ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
                        else if (stateId.HasValue)
                            ViewBag.States = new SelectList(_geography.GetStateById(stateId.Value), "StateId", "StateName");

                        ViewBag.Groups = new SelectList(_security.GetGroupById(groupId.Value), "SecurityGroupId", "SecurityGroupName");
                    }
                    else
                    {
                        ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
                        ViewBag.Groups = new SelectList(_security.GetAllGroups(), "SecurityGroupId", "SecurityGroupName");
                    }
                    ViewBag.Status = new SelectList(_security.GetAllUsersStatus(), "SecurityStatusId", "SecurityStatusName");
                }

                return View(model);
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult AddUser(SecurityUserViewModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid || !HasAccessToModule(8))
                    return RedirectToAction("Login", "Security");

                if (!CanManageUser(model.SecurityGroupId, model.StateId))
                    return RedirectToAction("Login", "Security");

                model.SecurityUserId = 0; // This form only creates users

                var passwordError = PasswordPolicy.Validate(model.Password, model.Login, model.SecurityUserDocumentIdNumber);
                if (passwordError != null)
                {
                    TempData["ErrorMessage"] = passwordError;
                    return RedirectToAction("AddUser");
                }

                int securityUserId = _security.AddOrEditUser(model);

                if (securityUserId > 0)
                    TempData["SuccessMessage"] = "Datos actualizados correctamente";

                return RedirectToAction("AddUser");
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        [HttpGet]
        public IActionResult EditUser(int securityUserId)
        {
            if (!IsUserLoggedIn())
                return RedirectToAction("Login", "Security");

            if (!HasAccessToModule(9))
                return RedirectToAction("Login", "Security");

            var model = _security.GetUserById(securityUserId);

            if (!CanManageUser(model.SecurityGroupId, model.StateId))
                return RedirectToAction("UserList");

            int? groupId = GetSessionInt("SecurityGroupId");
            int? stateId = GetSessionInt("StateId");

            if (groupId.HasValue)
            {
                if (groupId != 1)
                {
                    if (_security.GroupHasAccessToModule(groupId.Value, 6))
                        ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
                    else if (stateId.HasValue)
                        ViewBag.States = new SelectList(_geography.GetStateById(stateId.Value), "StateId", "StateName");

                    ViewBag.Groups = new SelectList(_security.GetGroupById(groupId.Value), "SecurityGroupId", "SecurityGroupName");
                }
                else
                {
                    ViewBag.States = new SelectList(_geography.GetAllStates(), "StateId", "StateName");
                    ViewBag.Groups = new SelectList(_security.GetAllGroups(), "SecurityGroupId", "SecurityGroupName");
                }
                ViewBag.Status = new SelectList(_security.GetAllUsersStatus(), "SecurityStatusId", "SecurityStatusName");

                if (_security.GroupHasAccessToModule(groupId.Value, 31) || groupId.Value == 1)
                {
                    ViewBag.ResetPassword = true;
                }
                else
                {
                    ViewBag.ResetPassword = false;
                }
            }

            return View(model);
        }

        [HttpPost]
        public IActionResult EditUser(SecurityUserViewModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid || !HasAccessToModule(9))
                    return RedirectToAction("Login", "Security");

                var currentUser = _security.GetUserById(model.SecurityUserId);

                // Both the stored user and the submitted values must be in scope
                if (!CanManageUser(currentUser.SecurityGroupId, currentUser.StateId) || !CanManageUser(model.SecurityGroupId, model.StateId))
                    return RedirectToAction("UserList");

                _security.AddOrEditUser(model);

                TempData["SuccessMessage"] = "Datos actualizados correctamente";

                return RedirectToAction("EditUser", new { securityUserId = model.SecurityUserId });
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult UserList()
        {
            try
            {
                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                if (!HasAccessToModule(9))
                    return RedirectToAction("Login", "Security");

                int? groupId = GetSessionInt("SecurityGroupId");
                int? stateId = GetSessionInt("StateId");

                List<SecurityUserViewModel> model = _security.GetAllUsersByGroupId((int)groupId);

                if (!_security.GroupHasAccessToModule((int)groupId, 6) && groupId != 1)
                {
                    var modelByState = model.Where(x => x.StateId == stateId).ToList();

                    return View(modelByState);
                }

                return View(model);
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public JsonResult CheckUserExist(string paramValue1, string paramValue2, string paramValue3)
        {
            if (!IsUserLoggedIn())
                return Json("ERROR");

            string? securityUpdatingUserId = paramValue3;
            var registeredUserIdNumber = 0;
            var registeredUserLogin = _security.RegisteredUser(paramValue2, "Login");

            if (!string.IsNullOrEmpty(securityUpdatingUserId))
            {
                if (registeredUserLogin != 0 && int.Parse(securityUpdatingUserId) != registeredUserLogin)
                {
                    return Json("El usuario " + paramValue2 + " ya está registrado.");
                }
            }
            else
            {
                if (registeredUserLogin != 0)
                {
                    return Json("El usuario " + paramValue2 + " ya está registrado.");
                }
            }

            return Json("OK");
        }

        public IActionResult AddGroup()
        {
            try
            {
                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                var model = new SecurityGroupModel
                {

                };

                return View(model);
            }

            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult AddGroup(SecurityGroupModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                int securityGroupId = _security.AddOrEditGroup(model);

                if (securityGroupId > 0)
                {
                    return RedirectToAction("EditGroup", new { securityGroupId = securityGroupId });
                }

                return RedirectToAction("Login", "Security");
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult EditGroup(int securityGroupId)
        {
            if (!IsUserLoggedIn())
                return RedirectToAction("Login", "Security");

            if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
            {
                return RedirectToAction("Login", "Security");
            }

            var model = _security.GetGroupById(securityGroupId);

            return View(model);
        }

        [HttpPost]
        public IActionResult EditGroup(SecurityGroupModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                _security.AddOrEditGroup(model);

                return RedirectToAction("EditGroup", new { securityGroupId = model.SecurityGroupId });
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult GroupList()
        {
            try
            {
                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                List<SecurityGroupModel> model = _security.GetAllGroups();

                return View(model);
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult AddModule()
        {
            try
            {
                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                var model = new SecurityModuleModel();
                {

                };

                return View(model);
            }

            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult AddModule(SecurityModuleModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                int securityModuleId = _security.AddOrEditModule(model);

                if (securityModuleId > 0)
                {
                    return RedirectToAction("EditModule", new { securityModuleId = securityModuleId });
                }

                return RedirectToAction("Login", "Security");
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult EditModule(int securityModuleId)
        {
            if (!IsUserLoggedIn())
                return RedirectToAction("Login", "Security");

            if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
            {
                return RedirectToAction("Login", "Security");
            }

            var model = _security.GetModuleById(securityModuleId);

            return View(model);
        }

        [HttpPost]
        public IActionResult EditModule(SecurityModuleModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                _security.AddOrEditModule(model);

                return RedirectToAction("EditModule", new { securityModuleId = model.SecurityModuleId });
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult ModuleList()
        {
            try
            {
                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                List<SecurityModuleModel> model = _security.GetAllModules();

                return View(model);
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult AddModulesToGroups(int securityGroupModuleId)
        {
            try
            {
                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                if (!IsUserLoggedIn())
                    return RedirectToAction("Login", "Security");

                SecurityGroupModuleModel model = new()
                {

                };

                ViewBag.Groups = new SelectList(_security.GetAllGroups(), "SecurityGroupId", "SecurityGroupName");
                ViewBag.Modules = new SelectList(_security.GetAllModules(), "SecurityModuleId", "SecurityModuleName");
                ViewBag.AccessTypes = new SelectList(_security.GetAllAccessTypes(), "SecurityAccessTypeId", "SecurityAccessTypeName");

                ViewBag.SecurityGroupModuleDetail = _security.GetAllSecurityGroupModuleDetail();

                return View(model);
            }
            catch (Exception)
            {

                throw;
            }

            return View();
        }

        [HttpPost]
        public IActionResult AddModulesToGroups(SecurityGroupModuleModel model)
        {
            try
            {
                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                int securityGroupModuleId = _security.AddOrEditGroupModules(model);

                return RedirectToAction("AddModulesToGroups", new { securityGroupModuleId = securityGroupModuleId });
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        public IActionResult DeleteModuleToGroup(int securityGroupModuleId)
        {
            try
            {
                if (HttpContext.Session.GetInt32("SecurityGroupId") != 1)
                {
                    return RedirectToAction("Login", "Security");
                }

                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                int securityGroupModule = _security.DeleteGroupModules(securityGroupModuleId);

                return RedirectToAction("AddModulesToGroups", new { securityGroupModuleId = securityGroupModuleId });
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        [HttpGet]
        public IActionResult ChangePassword()
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                var securityUserId = HttpContext.Session.GetInt32("SecurityUserId");

                var model = _security.GetUserById((int)securityUserId);

                ViewBag.ResultMessage = string.Empty;

                return View(model);
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

        [HttpPost]
        public IActionResult ChangePassword(SecurityUserViewModel model)
        {
            try
            {
                if (!IsUserLoggedIn() || !ModelState.IsValid)
                    return RedirectToAction("Login", "Security");

                // Always the logged-in user: the id of the form could be the one of someone else
                model.SecurityUserId = HttpContext.Session.GetInt32("SecurityUserId") ?? 0;

                if (string.IsNullOrEmpty(model.Password) || !_security.OldPasswordValid(model.SecurityUserId, model.Password))
                {
                    ModelState.AddModelError(nameof(model.Password), "Clave anterior incorrecta");
                    return View(model);
                }

                var user = _security.GetUserById(model.SecurityUserId);
                var passwordError = model.NewPassword == model.Password
                    ? "La nueva clave debe ser distinta de la anterior."
                    : PasswordPolicy.Validate(model.NewPassword, user.Login, user.SecurityUserDocumentIdNumber);

                if (passwordError != null)
                {
                    ModelState.AddModelError(nameof(model.NewPassword), passwordError);
                    return View(model);
                }

                _security.SetPassword(model.SecurityUserId, model.NewPassword!, mustChange: false);

                if (HttpContext.Session.GetInt32(RequireSessionFilter.MustChangePasswordKey) == 1)
                {
                    HttpContext.Session.SetInt32(RequireSessionFilter.MustChangePasswordKey, 0);
                    return RedirectToStartPage(user.SecurityGroupId);
                }

                TempData["SuccessMessage"] = "Clave cambiada correctamente";

                return View(model);
            }
            catch (Exception ex)
            {
                return RedirectToAction("Error", "Home", new { errorMessage = ex.Message });
            }
        }

		[HttpPost]
		public JsonResult ResetPassword(int securityUserId)
		{
			try
			{
				var user = _security.GetUserById(securityUserId);

				if (!HasAccessToModule(9) || !HasAccessToModule(31) || user.SecurityUserId == 0 || !CanManageUser(user.SecurityGroupId, user.StateId))
					return Json(new { success = false, message = "No tiene permiso para restablecer la clave de este usuario." });

				// Shown only once, to whoever resets it; the user has to change it at the next login
				var temporaryPassword = PasswordPolicy.GenerateTemporary();

				_security.ResetPassword(securityUserId, temporaryPassword);

				return Json(new { success = true, temporaryPassword });
			}
			catch (Exception)
			{
				return Json(new { success = false, message = "No se pudo restablecer la clave. Intente nuevamente." });
			}
		}

		// POST so the password is not written to the IIS logs as part of the URL
		[HttpPost]
		public JsonResult CheckOldPasswordExist(string paramValue1)
        {
            if (!IsUserLoggedIn())
                return Json("ERROR");

            int securityUserId = (int)HttpContext.Session.GetInt32("SecurityUserId");

            var oldPasswordValid = !string.IsNullOrEmpty(paramValue1) && _security.OldPasswordValid(securityUserId, paramValue1);

            if (!oldPasswordValid)
            {
                return Json("Clave anterior incorrecta");
            }

            return Json("OK");
        }

        public IActionResult Logbook(string selectedStateName, string filterType)
        {
            if (!IsUserLoggedIn() || string.IsNullOrEmpty(selectedStateName))
                return RedirectToAction("Login", "Security");

            ViewBag.EmployeeName = $"{(string)HttpContext.Session.GetString("FullName")} ({(string)HttpContext.Session.GetString("SecurityGroupName")})";
            ViewBag.SelectedStateName = selectedStateName;
            ViewBag.FilterType = filterType;

            int? groupId = HttpContext.Session.GetInt32("SecurityGroupId");

            if (groupId is null ||
                (groupId != 1 && !_security.GroupHasAccessToModule(groupId.Value, 4)) ||
                (groupId == 1 ? false : !_security.GroupHasAccessToModule(groupId.Value, 18)))
            {
                return RedirectToAction("Login", "Security");
            }

            return View();
        }

		[HttpPost]
		[IgnoreAntiforgeryToken]
		public async Task<IActionResult> GetLogbookDataServerSide()
		{
			try
			{
				var form = await Request.ReadFormAsync(); 

				int draw = int.TryParse(form["draw"].FirstOrDefault(), out var d) ? d : 1;
				int start = int.TryParse(form["start"].FirstOrDefault(), out var s) ? s : 0;
				int length = int.TryParse(form["length"].FirstOrDefault(), out var l) ? l : 10;

				string searchValue = form["search[value]"].FirstOrDefault() ?? "";
				string selectedStateName = form["selectedStateName"].FirstOrDefault() ?? "";
				string filterType = form["filterType"].FirstOrDefault() ?? "currentMonth";

				// Validación de sesión
				var groupId = HttpContext.Session.GetInt32("SecurityGroupId");
				if (!groupId.HasValue || !HasAccessToModule(4) || !HasAccessToModule(18)) // Same rule as the Logbook page
					return Json(new { draw, data = new object[0], recordsTotal = 0, recordsFiltered = 0 });

				var result = await _security.GetLogbookServerSideAsync(
					draw, start, length, searchValue, selectedStateName, filterType, groupId.Value);

				return Json(result);
			}
			catch (Exception ex)
			{
				return Json(new
				{
					error = "Error del servidor",
					message = ex.Message,
					details = ex.StackTrace?.Substring(0, 200)
				});
			}
		}
	}
}
