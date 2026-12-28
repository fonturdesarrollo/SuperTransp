-- SecurityUser: stores a one-way hash of the password instead of the reversible encrypted text. Idempotent.
--
-- Run it together with the version of the application that uses PasswordHash: the previous version stops working.
-- Order: 1) back up the database  2) stop the site  3) run this script  4) publish the new version
--        5) dotnet SuperTransp.dll --create-temporary-passwords <file.csv>   6) start the site
-- Until step 5 nobody can log in. That step also removes the old passwords.
SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.SecurityUser', 'PasswordHash') IS NULL
	ALTER TABLE dbo.SecurityUser ADD PasswordHash VARCHAR(200) NULL;
GO

IF COL_LENGTH('dbo.SecurityUser', 'MustChangePassword') IS NULL
	ALTER TABLE dbo.SecurityUser ADD MustChangePassword BIT NOT NULL
		CONSTRAINT DF_SecurityUser_MustChangePassword DEFAULT (1);
GO

-- The old column is no longer written
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SecurityUser') AND name = 'Password' AND is_nullable = 0)
	ALTER TABLE dbo.SecurityUser ALTER COLUMN [Password] VARCHAR(50) NULL;
GO

-- Inactive users do not get a temporary password, so their old one is removed here
UPDATE dbo.SecurityUser SET [Password] = NULL WHERE SecurityStatusId = 2 AND [Password] IS NOT NULL;
GO

-- @PasswordHash is only used to create the user; editing never touches the password
CREATE OR ALTER PROCEDURE [dbo].[Security_UserAddOrEdit]
	@SecurityUserId INT,
	@SecurityUserDocumentIdNumber INT,
	@Login VARCHAR(50),
	@PasswordHash VARCHAR(200) = NULL,
	@FullName VARCHAR(50),
	@SecurityGroupId INT,
	@SecurityStatusId INT,
	@StateId INT
AS
BEGIN
	SET NOCOUNT ON

	IF @SecurityUserId = 0
	BEGIN
		INSERT INTO SecurityUser(SecurityUserDocumentIdNumber, Login, PasswordHash, MustChangePassword, FullName, SecurityGroupId, SecurityStatusId, StateId)
		VALUES(@SecurityUserDocumentIdNumber, @Login, @PasswordHash, 1, @FullName, @SecurityGroupId, @SecurityStatusId, @StateId)
		SELECT @@IDENTITY
	END

	ELSE
	BEGIN
		UPDATE SecurityUser
		SET
			SecurityUserDocumentIdNumber = @SecurityUserDocumentIdNumber,
			Login = @Login,
			FullName = @FullName,
			SecurityGroupId = @SecurityGroupId,
			SecurityStatusId = @SecurityStatusId,
			StateId = @StateId

		WHERE SecurityUserId   = @SecurityUserId
	END
END
GO

CREATE OR ALTER PROCEDURE [dbo].[Security_ChangePassword]
	@SecurityUserId INT,
	@PasswordHash VARCHAR(200),
	@MustChangePassword BIT
AS
BEGIN
	SET NOCOUNT ON

	UPDATE SecurityUser
	SET
		PasswordHash = @PasswordHash,
		MustChangePassword = @MustChangePassword,
		[Password] = NULL

	WHERE SecurityUserId   = @SecurityUserId
END
GO

-- Always set the same known password; replaced by Security_ChangePassword with a random one
DROP PROCEDURE IF EXISTS [dbo].[Security_ResetPassword];
GO

-- Both views without the password
CREATE OR ALTER VIEW [dbo].[Security_GetAllUsers]
AS
SELECT        dbo.SecurityUser.SecurityUserDocumentIdNumber, dbo.SecurityUser.Login, dbo.SecurityUser.FullName, dbo.State.StateName, dbo.SecurityGroup.SecurityGroupName, 
                         dbo.SecurityStatus.SecurityStatusName, dbo.SecurityUser.SecurityUserId, dbo.SecurityGroup.SecurityGroupId, dbo.State.StateId, dbo.SecurityStatus.SecurityStatusId
FROM            dbo.SecurityUser INNER JOIN
                         dbo.SecurityGroup ON dbo.SecurityUser.SecurityGroupId = dbo.SecurityGroup.SecurityGroupId INNER JOIN
                         dbo.State ON dbo.SecurityUser.StateId = dbo.State.StateId INNER JOIN
                         dbo.SecurityStatus ON dbo.SecurityUser.SecurityStatusId = dbo.SecurityStatus.SecurityStatusId
GO

CREATE OR ALTER VIEW [dbo].[Security_GetUserGroupModuleAccess]
AS
SELECT        dbo.SecurityUser.Login, dbo.SecurityUser.FullName, dbo.State.StateName, dbo.SecurityStatus.SecurityStatusName, dbo.SecurityGroup.SecurityGroupName, 
                         dbo.SecurityGroup.SecurityGroupDescription, dbo.SecurityModule.SecurityModuleName, dbo.SecurityAccessType.SecurityAccessTypeName, dbo.SecurityUser.SecurityUserId, dbo.State.StateId, 
                         dbo.SecurityStatus.SecurityStatusId, dbo.SecurityGroup.SecurityGroupId, dbo.SecurityGroupModule.SecurityModuleId, dbo.SecurityAccessType.SecurityAccessTypeId
FROM            dbo.SecurityUser INNER JOIN
                         dbo.State ON dbo.SecurityUser.StateId = dbo.State.StateId INNER JOIN
                         dbo.SecurityGroup ON dbo.SecurityUser.SecurityGroupId = dbo.SecurityGroup.SecurityGroupId INNER JOIN
                         dbo.SecurityGroupModule ON dbo.SecurityGroup.SecurityGroupId = dbo.SecurityGroupModule.SecurityGroupId INNER JOIN
                         dbo.SecurityModule ON dbo.SecurityGroupModule.SecurityModuleId = dbo.SecurityModule.SecurityModuleId INNER JOIN
                         dbo.SecurityStatus ON dbo.SecurityUser.SecurityStatusId = dbo.SecurityStatus.SecurityStatusId INNER JOIN
                         dbo.SecurityAccessType ON dbo.SecurityGroupModule.SecurityAccessTypeId = dbo.SecurityAccessType.SecurityAccessTypeId
GO
