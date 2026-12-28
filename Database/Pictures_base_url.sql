-- Replaces the old base address of the supervision pictures with the one of the new server. Idempotent: rows that
-- already have the new address are not touched.
-- BEFORE RUNNING: back up the database and set @NewBaseUrl to the same value as FtpSettings:BaseImagesUrl
-- (with the final slash).
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @NewBaseUrl VARCHAR(200) = ''; -- e.g. 'https://<server>/SuperTransp/imagenes-supervision/'

DECLARE @OldBaseUrls TABLE (BaseUrl VARCHAR(200) NOT NULL);
INSERT INTO @OldBaseUrls (BaseUrl) VALUES
	('http://186.167.4.54:8087/imagenes-supervision/'),
	('http://190.202.9.37:8087/imagenes-supervision/');

IF @NewBaseUrl NOT LIKE 'https://_%/'
BEGIN
	RAISERROR('Set @NewBaseUrl first: it must start with https:// and end with a slash. Nothing was changed.', 16, 1);
	RETURN;
END

BEGIN TRANSACTION;

UPDATE p
SET VehicleImageUrl = @NewBaseUrl + STUFF(p.VehicleImageUrl, 1, LEN(o.BaseUrl), '')
FROM dbo.SupervisionPicture p
INNER JOIN @OldBaseUrls o ON LEFT(p.VehicleImageUrl, LEN(o.BaseUrl)) = o.BaseUrl;
PRINT CONCAT('SupervisionPicture: ', @@ROWCOUNT);

UPDATE p
SET SupervisionSummaryPictureUrl = @NewBaseUrl + STUFF(p.SupervisionSummaryPictureUrl, 1, LEN(o.BaseUrl), '')
FROM dbo.SupervisionSummaryPicture p
INNER JOIN @OldBaseUrls o ON LEFT(p.SupervisionSummaryPictureUrl, LEN(o.BaseUrl)) = o.BaseUrl;
PRINT CONCAT('SupervisionSummaryPicture: ', @@ROWCOUNT);

UPDATE s
SET VehicleImageUrl = @NewBaseUrl + STUFF(s.VehicleImageUrl, 1, LEN(o.BaseUrl), '')
FROM dbo.Supervision s
INNER JOIN @OldBaseUrls o ON LEFT(s.VehicleImageUrl, LEN(o.BaseUrl)) = o.BaseUrl;
PRINT CONCAT('Supervision: ', @@ROWCOUNT);

COMMIT TRANSACTION;

-- Addresses that are still not the new one (should return no rows)
SELECT 'SupervisionPicture' AS TableName, LEFT(VehicleImageUrl, 50) AS UrlStart, COUNT(*) AS Total
FROM dbo.SupervisionPicture WHERE VehicleImageUrl <> '' AND LEFT(VehicleImageUrl, LEN(@NewBaseUrl)) <> @NewBaseUrl
GROUP BY LEFT(VehicleImageUrl, 50)
UNION ALL
SELECT 'SupervisionSummaryPicture', LEFT(SupervisionSummaryPictureUrl, 50), COUNT(*)
FROM dbo.SupervisionSummaryPicture WHERE SupervisionSummaryPictureUrl <> '' AND LEFT(SupervisionSummaryPictureUrl, LEN(@NewBaseUrl)) <> @NewBaseUrl
GROUP BY LEFT(SupervisionSummaryPictureUrl, 50);
