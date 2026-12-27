-- Modulo 42: al iniciar sesion, los usuarios de los grupos que lo tengan entran directo a Reports/Dashboard.
-- El codigo busca el modulo por su id (DashboardOnlyModuleId = 42 en ReportsController), por eso el id se fija
-- aqui y debe ser el mismo en todas las bases de datos. No asigna el modulo a ningun grupo.
-- Idempotente: si el modulo 42 ya existe no hace nada. Si el id o el nombre ya estan en uso de otra forma,
-- se detiene con un error y no cambia nada.
-- Run it while connected to the SuperTransp database.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.SecurityModule WHERE SecurityModuleId = 42 AND SecurityModuleName <> 'Solo Dashboard')
	THROW 50001, 'El id 42 ya pertenece a otro modulo. No se hizo ningun cambio.', 1;

IF EXISTS (SELECT 1 FROM dbo.SecurityModule WHERE SecurityModuleName = 'Solo Dashboard' AND SecurityModuleId <> 42)
	THROW 50002, 'El modulo Solo Dashboard ya existe con otro id. No se hizo ningun cambio.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.SecurityModule WHERE SecurityModuleId = 42)
BEGIN
	SET IDENTITY_INSERT dbo.SecurityModule ON;

	INSERT INTO dbo.SecurityModule (SecurityModuleId, SecurityModuleName, SecurityModuleDescription)
	VALUES (42, 'Solo Dashboard', 'Al iniciar sesion muestra directamente el Dashboard de reportes');

	SET IDENTITY_INSERT dbo.SecurityModule OFF;
END
GO

-- Check: must return one row, 42 / Solo Dashboard.
SELECT SecurityModuleId, SecurityModuleName, SecurityModuleDescription
FROM dbo.SecurityModule
WHERE SecurityModuleId = 42;
GO
