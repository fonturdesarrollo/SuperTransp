-- Asigna el modulo 42 (Solo Dashboard) al grupo Presidencia, con acceso "Solo Lectura" (2).
-- Desde su proximo inicio de sesion, los usuarios de ese grupo entran directo a Reports/Dashboard.
-- Ejecutar despues de SecurityModule_solo_dashboard.sql. El grupo se busca por nombre porque su id puede variar
-- entre bases de datos.
-- Idempotente: si el grupo ya tiene el modulo no hace nada. Si falta el modulo, o el grupo no existe o esta
-- repetido, se detiene con un error y no cambia nada.
-- Run it while connected to the SuperTransp database.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SecurityModule WHERE SecurityModuleId = 42 AND SecurityModuleName = 'Solo Dashboard')
	THROW 50003, 'Falta el modulo 42 (Solo Dashboard). Ejecutar antes SecurityModule_solo_dashboard.sql.', 1;

IF (SELECT COUNT(*) FROM dbo.SecurityGroup WHERE SecurityGroupName = 'Presidencia') <> 1
	THROW 50004, 'Debe existir un solo grupo llamado Presidencia. No se hizo ningun cambio.', 1;

INSERT INTO dbo.SecurityGroupModule (SecurityGroupId, SecurityModuleId, SecurityAccessTypeId)
SELECT g.SecurityGroupId, 42, 2
FROM dbo.SecurityGroup g
WHERE g.SecurityGroupName = 'Presidencia'
	AND NOT EXISTS (SELECT 1 FROM dbo.SecurityGroupModule gm
		WHERE gm.SecurityGroupId = g.SecurityGroupId AND gm.SecurityModuleId = 42);
GO

-- Check: must return one row.
SELECT g.SecurityGroupId, g.SecurityGroupName, gm.SecurityModuleId, gm.SecurityAccessTypeId
FROM dbo.SecurityGroupModule gm
JOIN dbo.SecurityGroup g ON g.SecurityGroupId = gm.SecurityGroupId
WHERE gm.SecurityModuleId = 42;
GO
