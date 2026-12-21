-- Modulo 41: los grupos que lo tengan ven el boton "Eliminar organizacion" en Organizaciones > Modificar
-- y pueden borrar una organizacion con toda su informacion. El administrador (grupo 1) no lo necesita.
-- Idempotente: si el modulo 41 ya existe no hace nada.
IF NOT EXISTS (SELECT 1 FROM dbo.SecurityModule WHERE SecurityModuleId = 41)
BEGIN
	SET IDENTITY_INSERT dbo.SecurityModule ON;

	INSERT INTO dbo.SecurityModule (SecurityModuleId, SecurityModuleName, SecurityModuleDescription)
	VALUES (41, 'Eliminar Organizacion', 'Eliminar una organizacion y toda su informacion asociada');

	SET IDENTITY_INSERT dbo.SecurityModule OFF;
END
GO

SELECT SecurityModuleId, SecurityModuleName, SecurityModuleDescription
FROM dbo.SecurityModule
WHERE SecurityModuleId = 41;
GO
