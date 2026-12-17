/* 2026-12-16_016_F4-B4.1_registro_clientes.sql · F4/B4.1 · 2026-12-16
   Registro e inicio de sesión de clientes (decisiones 1A, 2A, 3 correo opcional sin repetirse, 4A, 5 sin vinculación automática):
   - auth.Users: FullName (nombre del cliente) y PrivacyAcceptedAt (cuándo aceptó el aviso de privacidad al registrarse);
   - auth.usp_Users_Register: crea la cuenta con el rol Cliente (Customer), sin elegir roles desde fuera;
   - auth.usp_Users_GetSessionState: devuelve también FullName (para el menú de la cuenta);
   - descripciones de Legal.PrivacyNotice (admite subtítulos con «## ») y del rol Cliente.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Tablas ===== */

IF COL_LENGTH(N'auth.Users', N'FullName') IS NULL
    ALTER TABLE auth.Users ADD FullName NVARCHAR(100) NULL;
GO
IF COL_LENGTH(N'auth.Users', N'PrivacyAcceptedAt') IS NULL
    ALTER TABLE auth.Users ADD PrivacyAcceptedAt DATETIME2(3) NULL;
GO


/* ===== Procedimientos ===== */

/* auth.usp_Users_GetSessionState · F1/B1.5 · actualizado F4/B4.1 · 2026-12-16
   Estado mínimo para revalidar la sesión; B4.1 agrega FullName para el menú de la cuenta. */
CREATE OR ALTER PROCEDURE auth.usp_Users_GetSessionState
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Id, Phone, SecurityStamp, IsActive, LockoutEnd, MustChangePassword, FullName
    FROM auth.Users
    WHERE Id = @UserId;
END
GO

/* auth.usp_Users_Register · F4/B4.1 · 2026-12-16
   Registro público: crea la cuenta con el rol Cliente y la fecha de aceptación del aviso de privacidad.
   Teléfono o correo repetidos → 50004 (el mensaje dice cuál, para marcar el campo). Devuelve el Id. */
CREATE OR ALTER PROCEDURE auth.usp_Users_Register
    @Phone        NVARCHAR(16),
    @FullName     NVARCHAR(100),
    @Email        NVARCHAR(256) = NULL,
    @PasswordHash NVARCHAR(512)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SET @FullName = NULLIF(LTRIM(RTRIM(@FullName)), N'');
    SET @Email    = NULLIF(LTRIM(RTRIM(@Email)), N'');
    IF @FullName IS NULL
        THROW 50002, N'Escribe tu nombre.', 1;

    IF EXISTS (SELECT 1 FROM auth.Users WHERE Phone = @Phone)
        THROW 50004, N'Ya existe una cuenta con ese teléfono.', 1;
    IF @Email IS NOT NULL AND EXISTS (SELECT 1 FROM auth.Users WHERE Email = @Email)
        THROW 50004, N'Ya existe una cuenta con ese correo.', 1;

    DECLARE @RoleId INT = (SELECT Id FROM auth.Roles WHERE Code = N'Customer');
    IF @RoleId IS NULL
        THROW 50001, N'No existe el rol Cliente.', 1;

    DECLARE @Id INT;
    BEGIN TRANSACTION;
        INSERT INTO auth.Users (Phone, Email, FullName, PasswordHash, MustChangePassword, PrivacyAcceptedAt)
        VALUES (@Phone, @Email, @FullName, @PasswordHash, 0, SYSUTCDATETIME());
        SET @Id = SCOPE_IDENTITY();

        INSERT INTO auth.UserRoles (UserId, RoleId) VALUES (@Id, @RoleId);
    COMMIT TRANSACTION;

    SELECT @Id;
END
GO


/* ===== Datos ===== */

UPDATE dbo.SiteSettings
SET Description = N'Texto de /privacidad: un párrafo por línea; una línea que empieza con «## » es un subtítulo. Vacío = «Aviso de privacidad en preparación».'
WHERE [Key] = N'Legal.PrivacyNotice';
GO

UPDATE auth.Roles
SET Description = N'Cuenta de cliente: se crea al registrarse en el sitio (B4.1).'
WHERE Code = N'Customer';
GO


/* ===== Versión ===== */

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_016_F4-B4.1_registro_clientes')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_016_F4-B4.1_registro_clientes', N'B4.1', N'Registro de clientes: nombre, aceptación del aviso de privacidad y alta con el rol Cliente.');
GO
