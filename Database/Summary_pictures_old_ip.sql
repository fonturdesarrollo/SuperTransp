-- Supervision summary files (images and PDF) saved with the previous public IP of the server do not open.
-- Changes only the start of the address: 186.167.4.54 -> 190.202.9.37. The files on disk are not touched.
-- Idempotent: rows that already have the current address are not changed. Back up the database before running.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @OldBaseUrl VARCHAR(200) = 'http://186.167.4.54:8087/imagenes-supervision/';
DECLARE @NewBaseUrl VARCHAR(200) = 'http://190.202.9.37:8087/imagenes-supervision/';

BEGIN TRANSACTION;

UPDATE dbo.SupervisionSummaryPicture
SET SupervisionSummaryPictureUrl = @NewBaseUrl + STUFF(SupervisionSummaryPictureUrl, 1, LEN(@OldBaseUrl), '')
WHERE LEFT(SupervisionSummaryPictureUrl, LEN(@OldBaseUrl)) = @OldBaseUrl;

PRINT CONCAT('Updated rows: ', @@ROWCOUNT);

COMMIT TRANSACTION;

-- Must return 0
SELECT COUNT(*) AS PendingRows
FROM dbo.SupervisionSummaryPicture
WHERE SupervisionSummaryPictureUrl LIKE '%186.167.4.54%';
