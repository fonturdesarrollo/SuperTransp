-- PublicTransportGroup.RepresentativeEmail: NCHAR(80) pads every email with trailing spaces.
-- Changes the column to VARCHAR(80) NULL (the type @RepresentativeEmail already has in
-- SuperTransp_PublicTransportGroupAddOrEdit), removes the stored padding and refreshes the views that
-- expose the column. Idempotent: if the column is already VARCHAR it only trims leftover spaces.
-- Run it while connected to the SuperTransp database.
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM sys.columns
	WHERE object_id = OBJECT_ID('dbo.PublicTransportGroup') AND name = 'RepresentativeEmail' AND TYPE_NAME(user_type_id) = 'nchar')
BEGIN
	-- Stop before losing data if an email has characters that VARCHAR cannot store.
	IF EXISTS (SELECT 1 FROM dbo.PublicTransportGroup
		WHERE CAST(RepresentativeEmail AS VARCHAR(80)) <> RepresentativeEmail)
		THROW 50001, 'Hay correos con caracteres que VARCHAR no admite. No se hizo ningun cambio.', 1;

	ALTER TABLE dbo.PublicTransportGroup ALTER COLUMN RepresentativeEmail VARCHAR(80) NULL;
END

UPDATE dbo.PublicTransportGroup
SET RepresentativeEmail = RTRIM(RepresentativeEmail)
WHERE DATALENGTH(RepresentativeEmail) <> DATALENGTH(RTRIM(RepresentativeEmail));

-- Views keep the old column type in their metadata until they are refreshed.
IF OBJECT_ID('dbo.SuperTransp_PublicTransportGroupDetail', 'V') IS NOT NULL
	EXEC sp_refreshview 'dbo.SuperTransp_PublicTransportGroupDetail';

IF OBJECT_ID('dbo.SuperTransp_PublicTransportGroupAndRepresentatives', 'V') IS NOT NULL
	EXEC sp_refreshview 'dbo.SuperTransp_PublicTransportGroupAndRepresentatives';

COMMIT TRANSACTION;
GO

-- Check: the three rows must say varchar / 80.
SELECT OBJECT_NAME(object_id) AS ObjectName, TYPE_NAME(user_type_id) AS ColumnType, max_length AS MaxLength
FROM sys.columns
WHERE name = 'RepresentativeEmail';

-- Check: must be 0.
SELECT COUNT(*) AS EmailsWithTrailingSpaces
FROM dbo.PublicTransportGroup
WHERE DATALENGTH(RepresentativeEmail) <> DATALENGTH(RTRIM(RepresentativeEmail));
GO
