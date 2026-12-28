-- AppSession: user sessions, so an IIS restart does not send everyone to the login. Idempotent.
-- The structure is the one required by Microsoft.Extensions.Caching.SqlServer; expired rows are deleted by the application.
-- The application needs SELECT, INSERT, UPDATE and DELETE (db_datareader and db_datawriter). Restart it after running this.
SET NOCOUNT ON;

IF OBJECT_ID('dbo.AppSession', 'U') IS NULL
BEGIN
	CREATE TABLE dbo.AppSession
	(
		Id NVARCHAR(449) COLLATE SQL_Latin1_General_CP1_CS_AS NOT NULL,
		[Value] VARBINARY(MAX) NOT NULL,
		ExpiresAtTime DATETIMEOFFSET NOT NULL,
		SlidingExpirationInSeconds BIGINT NULL,
		AbsoluteExpiration DATETIMEOFFSET NULL,
		CONSTRAINT PK_AppSession PRIMARY KEY CLUSTERED (Id)
	);
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.AppSession') AND name = 'IX_AppSession_ExpiresAtTime')
	CREATE NONCLUSTERED INDEX IX_AppSession_ExpiresAtTime ON dbo.AppSession (ExpiresAtTime);
