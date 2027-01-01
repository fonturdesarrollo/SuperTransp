
using SuperTransp.Models;

namespace SuperTransp.Core
{
	public class Interfaces
	{
		public interface ISecurity
		{
			public SecurityUserViewModel GetValidUser(string login, string password);
			public List<SecurityUserViewModel> GetAllUsers();
			public List<SecurityUserViewModel> GetAllUsersByStateId(int stateId);
			public List<SecurityUserViewModel> GetAllUsersByGroupId(int securityGroupId);
			public SecurityUserViewModel GetUserById(int securityUserId);
			public bool GroupHasAccessToModule(int securityGroupId, int securityModuleId);
			public List<SecurityGroupModel> GetAllGroups();
			public List<SecurityGroupModel> GetGroupById(int groupId);
			public List<SecurityModuleModel> GetModuleById(int securityModuleId);
			public List<SecurityModuleModel> GetAllModules();
			public List<SecurityStatusUserModel> GetAllUsersStatus();
			public List<SecurityAccessTypeModel> GetAllAccessTypes();
			public List<SecurityGroupModuleModel> GetAllSecurityGroupModuleDetail();
			public List<SecurityModuleModel> GetModulesByGroupId(int groupId);
			public int AddOrEditUser(SecurityUserViewModel model);
			public int RegisteredUser(string paramValue, string verifyBy);
			public int AddOrEditGroup(SecurityGroupModel model);
			public int AddOrEditModule(SecurityModuleModel model);
			public int AddOrEditGroupModules(SecurityGroupModuleModel model);
			public int DeleteGroupModules(int securityGroupModuleId);
			public int ChangePassword(SecurityUserViewModel model);
			public int ResetPassword(int securityUserId);
			public bool OldPasswordValid(int securityUserId, string oldPassword);
			public string? Encrypt(string plainText);
			public string? Decrypt(string encryptedText);
			public int AddLogbook(int processId, bool isDeleteAction, string actionDescription);
			public void AddLoginLockLogbook(string login, int failedAttempts, int lockMinutes);
			public bool IsTotalAccess(int securityModuleId);
			public bool IsUpdateAccess(int securityModuleId);
			public bool IsBlockedLogin(string login);
			public bool IsInactiveLogin(string login);
			public string GeneratePublicKey();
			public bool ValidateKey(string key, byte[] sign);
			// Cambiados por: GetLogbookServerSideAsync() para que lea directamente del servidor
			//public List<SecurityLogbookModel> GetLogbookByStateName(string userState, string filterType);
			//public List<SecurityLogbookModel> GetLogbookAllExceptAdminByStateName(string selectStateName, string filterType);
			//public List<SecurityLogbookModel> GetLogbookAllBySelectedStateName(string selectedStateName, string filterType);
			//**********************************************
			public Task<object> GetLogbookServerSideAsync(int draw, int start, int length, string searchValue, string selectedStateName, string filterType, int securityGroupId);
		}
		public interface IGeography
		{
			public List<GeographyViewModel> GetAllStates();
			public List<GeographyViewModel> GetStateById(int stateId);
			public List<GeographyViewModel> GetAllMunicipalities();
			public List<GeographyViewModel> GetMunicipalityByStateId(int stateId);
			public List<GeographyViewModel> GetDistrictByMunicipalityId(int municipalityId);
		}

		public interface IDesignation
		{
			public List<DesignationViewModel> GetAll();
			public int AddOrEdit(DesignationViewModel model);
		}

		public interface IMode
		{
			public int AddOrEdit(ModeViewModel model);
			public List<ModeViewModel> GetAll();
		}

		public interface IUnion
		{
			public int AddOrEdit(UnionViewModel model);
			public List<UnionViewModel> GetAll();
			public List<UnionViewModel> GetByStateId(int stateId);
		}

		public interface IVehicleData
		{
			public List<VehicleDataViewModel> GetAll();
		}

		public interface IPublicTransportGroup
		{
			public int AddOrEdit(PublicTransportGroupViewModel model);
			public PublicTransportGroupViewModel GetPublicTransportGroupById(int publicTransportGroupId);
			public PublicTransportGroupDeleteSummary? GetDeleteSummary(int publicTransportGroupId);
			public PublicTransportGroupDeleteSummary? Delete(int publicTransportGroupId);
			public HashSet<int> GetPublicTransportGroupIdsWithRoute();
			public Dictionary<int, List<PublicTransportGroupRouteViewModel>> GetAllRoutesByPublicTransportGroupId();
			bool RoutesEnabled { get; }
			public string? RegisteredRif(string publicTransportGroupRif);
			public bool EmailUsedByOtherRepresentative(string representativeEmail, int representativeIdentityDocument); // TEMP-EMAIL-UNIQUE
			public List<PublicTransportGroupViewModel> GetAll();
			public List<PublicTransportGroupViewModel> GetAllByStateId(int stateId);
			public List<PublicTransportGroupViewModel> GetAllStatisticsByStateId(int stateId);
			public List<PublicTransportGroupViewModel> GetAllStatistics();
			public List<PublicTransportGroupViewModel> GetAllBySupervisedDriversAndStateIdAndNotSummaryAdded(int stateId);
			public List<PublicTransportGroupViewModel> GetAllBySupervisedDriversAndNotSummaryAdded();
			public PublicTransportGroupViewModel GetByGUIDId(string guidId);
			public List<PublicTransportGroupViewModel> GetAllRepresentativesByIdentityDocument(int representativeIdentityDocument);
		}
		public interface IDriver
		{
			public int AddOrEdit(DriverViewModel model, bool updatePlate = false, bool updatePlateAddDriver = false);
			public int UpdateDriverPlate(DriverViewModel model);
			public List<DriverViewModel> GetByPublicTransportGroupId(int publicTransportGroupId);
			public DriverViewModel GetByDriverPublicTransportGroupId(int driverPublicTransportGroupId);
			public DriverViewModel GetByIdentityDocument(int driverIdentityDocument);
			public List<DriverViewModel> GetAllByIdentityDocument(int driverIdentityDocument);
			public bool RegisteredDocumentId(int driverIdentityDocument, int publicTransportGroupId);
			public bool RegisteredPhone(string driverPhone, int publicTransportGroupId);
			public bool EmailUsedByOtherIdentityDocument(string driverEmail, int driverIdentityDocument); // TEMP-EMAIL-UNIQUE
			public bool RegisteredPartnerNumber(int partnerNumber, int publicTransportGroupId);
			public DriverViewModel GetById(int driverId, int publicTransportGroupId);
			public DriverViewModel GetPartnerById(int driverPublicTransportGroupId);
			public bool DeletePartner(int driverId, int driverPublicTransportGroupId, int partnerNumber);
			public int TotalDriversByPublicTransportGroupId(int publicTransportGroupId);
		}

		public interface ISupervision
		{
			public int AddOrEdit(SupervisionViewModel model);
			public int AddSimple(SupervisionViewModel model);
			public int AddOrEditRound(SupervisionRoundModel model);
			public int AddFuelDistribution(int stateId, DateTime startDate, string remarks);
			public bool IsFuelDistributionOpenByStateId(int stateId);
			public bool CloseFuelDistribution(int stateId);
			public FuelDistributionLoadViewModel? GetOpenFuelDistributionByStateId(int stateId);
			public bool IsFuelDistributionDateClosedByStateId(int stateId, DateTime startDate);
			public int AddFuelDistributionLoad(FuelDistributionLoadViewModel load);
			public bool UpdateFuelDistributionLoad(FuelDistributionLoadViewModel load, int currentStateId);
			public bool DeleteFuelDistributionLoad(int fuelDistributionId, int stateId);
			public List<FuelDistributionLoadViewModel> GetFuelDistributionLoadsByStateId(int stateId);
			public List<FuelDistributionSummaryViewModel> GetLatestFuelDistributionByState(int? stateId);
			public List<FuelDistributionLoadViewModel> GetFuelDistributionDetail(int stateId, DateTime startDate);
			public int CloseRound(SupervisionRoundModel model);
			public SupervisionViewModel GetById(int supervisionId);
			public SupervisionViewModel GetByPublicTransportGroupIdAndDriverPublicTransportGroupIdAndPartnerNumberStateId(int publicTransportGroupId, int driverId, int partnerNumber, int stateId);
			public SupervisionViewModel GetByPublicTransportGroupIdAndDriverIdAndPartnerNumberStateId(int publicTransportGroupId, int driverId, int partnerNumber, int stateId);
			public SupervisionViewModel GetByPublicTransportGroupGUIDAndPartnerNumber(string publicTransportGroupGUID, int partnerNumber);
			public List<PublicTransportGroupViewModel> GetDriverPublicTransportGroupByStateIdAndPTGRif(int stateId, string ptgRif);
			public List<PublicTransportGroupViewModel> GetDriverPublicTransportGroupByPtgId(int publicTransportGroupId);
			public List<PublicTransportGroupViewModel> GetDriverByDriverIdentityDocument(int driverIdentityDocument);
			public List<PublicTransportGroupViewModel> GetDriverPTGByIdentityDocument(int driverIdentityDocument);
			public List<PublicTransportGroupViewModel> GetAllDriverPublicTransportGroup(string ptgRif);
			public List<PublicTransportGroupViewModel> GetSupervisionPlate(string plate, int stateId);
			public List<PublicTransportGroupViewModel> RegisteredPlate(string plate);
			public List<PublicTransportGroupViewModel> RegisteredVehicleIdentifiers(string niv, string bodySerial, string engineSerial);
			public int AddOrEditSummary(SupervisionSummaryViewModel model);
			public List<SupervisionSummaryViewModel> GetAllSupervisionSummary(int stateId = 0, int supervisionRoundId = 0);
			public List<SupervisionSummaryViewModel> GetSupervisionSummaryByStateId(int stateId, int supervisionRoundId = 0);
			public SupervisionSummaryViewModel GetSupervisionSummaryById(int supervisionSummaryId, bool isClosed = false);
			public SupervisionRoundModel GetActiveSupervisionRoundByStateId(int stateId);
			public List<SupervisionRoundModel> GetClosedRoundsByStateId(int stateId);
			public List<SupervisionRoundModel> GetSupervisionRoundsByStateId(int stateId);
			public SupervisionRoundModel GetClosedRoundsBySupervisionRoundIdAndStateId(int supervisionRoundId, int stateId);
			public bool IsActiveSupervisionRoundByStateMonthAndYear(int stateId, int month, int year);
			public bool IsFinishedSupervisionRoundByStateMonthAndYear(int stateId, int month, int year);
			public bool IsActiveSupervisionRoundByStateId(int stateId);
			public bool IsSupervisionSummaryDoneByPtgId(int publicTransportGroupId);
			public int IsSupervisionSummaryDoneByRIF(string publicTransportGroupRif);
			public bool IsUserSupervisingPublicTransportGroup(int securityUserId, int publicTransportGroupId);
			public bool DeletePicturesByPTGIdAndPartnerNumber(int publicTransportGroupId, int partnerNumber);
			public SupervisionPictures? GetPictureById(int supervisionPictureId);
			public bool DeletePictureById(int supervisionPictureId);
			public List<SupervisionPictures> GetPicturesByPTGIdAndDriverPublicTransportGroupId(int publicTransportGroupId, int driverPublicTransportGroupId);
			public bool DeleteSupervisionSummaryById(int supervisionSummaryId);
		}

		public interface ICommonData
		{
			public List<CommonDataViewModel> GetYesNo();
			public List<CommonDataViewModel> GetYears();
			public List<CommonDataViewModel> GetCurrentYears();
			public List<CommonDataViewModel> GetMonthNames();
			public List<CommonDataViewModel> GetMakesByYear(int year);
			public List<CommonDataViewModel> GetModelsByYearAndMake(int year, string make);
			public CommonDataViewModel GetVehicleDataById(int? vehicleDataId);
			public List<CommonDataViewModel> GetPassengers();
			public List<CommonDataViewModel> GetRims();
			public List<CommonDataViewModel> GetWheels();
			public List<CommonDataViewModel> GetFuelTypes();
			public List<CommonDataViewModel> GetTankCapacity();
			public List<CommonDataViewModel> GetBatteries();
			public List<CommonDataViewModel> GetNumberOfBatteries();
			public List<CommonDataViewModel> GetMotorOil();
			public List<CommonDataViewModel> GetOilLitters();
			public List<CommonDataViewModel> GetFailureType();
			public int AddOrEditMakeModel(CommonDataViewModel model);
			public CommonDataViewModel GetCommonDataValueByName(string commonDataName);
			public List<CommonDataViewModel> GetSex();
			public List<GastStationViewModel> GetGasStationsAll();
			public List<GastStationViewModel> GetGasStationsByStateId(int stateId);
			public List<GastStationViewModel> GetGasStationsByDistrictId(int districtId);
			public List<GastStationViewModel> GetGasStationsByPTGId(int publicTransportGroupId);
			public List<PublicTransportGroupViewModel> GetPTGsByGasStationId(int gasStationId);
			public (int TotalStates, int TotalMunicipalities, int TotalStations, int TotalPTG) GetGasStationsGlobalStats();
			public int GasStationAddOrEdit(GastStationViewModel model);
			public List<BankViewModel> GetBanksAll();
			public List<AccounTypeViewModel> GetAccounTypesAll();
		}

		public interface IReport
		{
			public List<PublicTransportGroupViewModel> GetAllSupervisedVehiclesStatistics();
			public List<PublicTransportGroupViewModel> GetAllSupervisedVehiclesStatisticsByStateId(int stateId);
			public List<PublicTransportGroupViewModel> GetAllSupervisedDriversStatisticsInEstate();
			public List<PublicTransportGroupViewModel> GetAllSupervisedDriversStatisticsInEstateByStateId(int stateId);
		}
		public interface IFileStorageService
		{
			Task DeleteFilesInFolderAsync(string folderPath);
			Task UploadFileAsync(Stream fileStream, string folderPath, string fileName);
			Task<List<string>> ListFilesAsync(string folderPath);
			Task<bool> FolderExistsAsync(string folderPath);
			Task CreateFolderAsync(string folderPath);
			Task DeleteFolderAsync(string folderPath);
			Task TransferFileAsync(string sourcePath, string destinationPath);
			Task DeleteFileAsync(string filePath);
		}

		public interface IExcelExporter
		{
			public Task<byte[]> GenerateExcelPublicTransportGroupAsync(int stateId);
			public Task<byte[]> GenerateExcelPublicTransportGroupAndDriversAsync(int stateId);
			public Task<byte[]> GenerateExcelSupervisionDetailAsync(int stateId);
		}

		public interface IUniverse
		{
			public int AddOrEdit(UniverseViewModel model);
			public UniverseViewModel GetByStateId(int stateId);
		}

		public interface IApiCore
		{
			public DriversModel? MapToDriversModel(int idCard);
			public RoutesModel? MapToRoutesModel();
			public RoutesByRifModel? MapToRoutesByRifModel(string publicTransportGroupRif);
			public List<RepresentativeModel> MapToRepresentativeByIdentityDocument(int representativeIdentityDocument);
			public List<DriverModel> MapToDriverByIdentityDocument(int driverIdentityDocument);
			public List<DriverByPTGModel> MapToDriverPTGByIdentityDocument(int driverIdentityDocument);
			public DashboardApiModel MapToDashboardModel();
		}

		public interface IProcedure
		{
			public int AddOrEdit(ProcedureViewModel model);
			public List<ProcedureViewModel> GetAll();
			public List<ProcedureViewModel> GetById(int procedureId);
			public List<ProcedureViewModel> GetAllByMode(int modeId, int procedureId = 0);
			public List<ProcedureByDriverViewModel> GetByDriverByProcedureStatusId(int procedureStatusId);
			public List<DriverVehicleOptionViewModel> GetDriverVehiclesByIdentityDocument(int driverIdentityDocument);
			public int GetMonthlyFeePendingsByPTG(int publicTransportGroupId);
			public int AddOrEditByDriver(ProcedureByDriverViewModel model);
			public void LogProcedureRequest(int procedureByDriverId);
			public RegistrationRequestViewModel? GetRegistrationRequestData(int procedureByDriverId);
			public List<ProcedureBankAccountViewModel> GetByBankAccounTypeId(int accounTypeId);
			public List<ProcedureBankAccountViewModel> GetByBankAccountId(int procedureBankAccountId);
			public int GetProcedureBankAccountId(int procedureId);
			public decimal? GetTariffForDriver(int procedureId, int driverId, string? ptgRif);
			public List<ProcedureStatusViewModel> GetStatusAll();
			public List<ProcedureCategoryViewModel> ProcedureCategoryAll();
			public List<ProcedureFrequencyViewModel> ProcedureFrequencyAll();

		}

		public interface IExchangeRate
		{
			public List<ExchangeRateViewModel> GetAll();
			public void Save(string currencyCode, decimal rate);
		}
	}
}
