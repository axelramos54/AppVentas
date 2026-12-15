/* 2026-12-09_003_F1-B1.5_auth.sql · F1/B1.5 · 2026-12-09
   Esquema auth: usuarios, roles, permisos y sus relaciones; SPs de inicio de sesión, bloqueo,
   sesión, contraseña, roles y limpieza de datos __dev__; roles y permisos base.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ===== Tablas ===== */

-- auth.Users: cuentas (administración ahora; clientes desde B4.1). Phone en E.164 (+52XXXXXXXXXX).
IF OBJECT_ID(N'auth.Users', N'U') IS NULL
BEGIN
    CREATE TABLE auth.Users
    (
        Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        Phone              NVARCHAR(16)     NOT NULL CONSTRAINT CK_Users_Phone CHECK (Phone LIKE N'+[1-9]%' AND LEN(Phone) BETWEEN 9 AND 16),
        Email              NVARCHAR(256)    NULL,
        PasswordHash       NVARCHAR(512)    NOT NULL,
        SecurityStamp      UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Users_SecurityStamp DEFAULT NEWID(),
        FailedAttempts     INT              NOT NULL CONSTRAINT DF_Users_FailedAttempts DEFAULT 0,
        LockoutEnd         DATETIME2(3)     NULL,
        MustChangePassword BIT              NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT 0,
        IsActive           BIT              NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,
        LastLoginAt        DATETIME2(3)     NULL,
        CreatedAt          DATETIME2(3)     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          INT              NULL,
        UpdatedAt          DATETIME2(3)     NULL,
        UpdatedBy          INT              NULL,
        CONSTRAINT UQ_Users_Phone UNIQUE (Phone)
    );
    CREATE UNIQUE INDEX UX_Users_Email ON auth.Users (Email) WHERE Email IS NOT NULL;
END
GO

-- auth.Roles: conjuntos de permisos. Code en inglés (para el código), Name en español (para la interfaz).
IF OBJECT_ID(N'auth.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE auth.Roles
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
        Code        NVARCHAR(50)   NOT NULL CONSTRAINT UQ_Roles_Code UNIQUE,
        Name        NVARCHAR(100)  NOT NULL,
        Description NVARCHAR(300)  NULL,
        IsSystem    BIT            NOT NULL CONSTRAINT DF_Roles_IsSystem DEFAULT 0,
        CreatedAt   DATETIME2(3)   NOT NULL CONSTRAINT DF_Roles_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy   INT            NULL,
        UpdatedAt   DATETIME2(3)   NULL,
        UpdatedBy   INT            NULL
    );
END
GO

-- auth.Permissions: permisos granulares (Modulo.Accion).
IF OBJECT_ID(N'auth.Permissions', N'U') IS NULL
BEGIN
    CREATE TABLE auth.Permissions
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Permissions PRIMARY KEY,
        Code        NVARCHAR(100)  NOT NULL CONSTRAINT UQ_Permissions_Code UNIQUE,
        Description NVARCHAR(300)  NOT NULL,
        Module      NVARCHAR(50)   NOT NULL
    );
END
GO

IF OBJECT_ID(N'auth.RolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE auth.RolePermissions
    (
        RoleId       INT NOT NULL CONSTRAINT FK_RolePermissions_Roles REFERENCES auth.Roles (Id),
        PermissionId INT NOT NULL CONSTRAINT FK_RolePermissions_Permissions REFERENCES auth.Permissions (Id),
        CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, PermissionId)
    );
    CREATE INDEX IX_RolePermissions_PermissionId ON auth.RolePermissions (PermissionId);
END
GO

IF OBJECT_ID(N'auth.UserRoles', N'U') IS NULL
BEGIN
    CREATE TABLE auth.UserRoles
    (
        UserId INT NOT NULL CONSTRAINT FK_UserRoles_Users REFERENCES auth.Users (Id),
        RoleId INT NOT NULL CONSTRAINT FK_UserRoles_Roles REFERENCES auth.Roles (Id),
        CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId)
    );
    CREATE INDEX IX_UserRoles_RoleId ON auth.UserRoles (RoleId);
END
GO

/* ===== Procedimientos ===== */

/* auth.usp_Users_GetForLogin · F1/B1.5 · 2026-12-09
   Datos para verificar el inicio de sesión. Sin fila si el teléfono no existe. */
CREATE OR ALTER PROCEDURE auth.usp_Users_GetForLogin
    @Phone NVARCHAR(16)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Id, Phone, Email, PasswordHash, SecurityStamp, FailedAttempts, LockoutEnd, MustChangePassword, IsActive
    FROM auth.Users
    WHERE Phone = @Phone;
END
GO

/* auth.usp_Users_RegisterFailedLogin · F1/B1.5 · 2026-12-09
   Suma un intento fallido de forma atómica; al llegar a @MaxAttempts bloquea @LockoutMinutes y reinicia el contador.
   Devuelve el estado resultante. */
CREATE OR ALTER PROCEDURE auth.usp_Users_RegisterFailedLogin
    @UserId         INT,
    @MaxAttempts    INT,
    @LockoutMinutes INT
AS
BEGIN
    SET NOCOUNT ON;

    IF @MaxAttempts IS NULL OR @MaxAttempts < 1 OR @LockoutMinutes IS NULL OR @LockoutMinutes < 1
        THROW 50002, N'@MaxAttempts y @LockoutMinutes deben ser mayores que cero.', 1;

    UPDATE auth.Users
    SET FailedAttempts = CASE WHEN FailedAttempts + 1 >= @MaxAttempts THEN 0 ELSE FailedAttempts + 1 END,
        LockoutEnd     = CASE WHEN FailedAttempts + 1 >= @MaxAttempts
                              THEN DATEADD(MINUTE, @LockoutMinutes, SYSUTCDATETIME()) ELSE LockoutEnd END
    OUTPUT inserted.FailedAttempts, inserted.LockoutEnd
    WHERE Id = @UserId;

    IF @@ROWCOUNT = 0
        THROW 50001, N'El usuario no existe.', 1;
END
GO

/* auth.usp_Users_RegisterSuccessfulLogin · F1/B1.5 · 2026-12-09
   Reinicia intentos y bloqueo y guarda la fecha del último acceso. */
CREATE OR ALTER PROCEDURE auth.usp_Users_RegisterSuccessfulLogin
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE auth.Users
    SET FailedAttempts = 0, LockoutEnd = NULL, LastLoginAt = SYSUTCDATETIME()
    WHERE Id = @UserId;

    IF @@ROWCOUNT = 0
        THROW 50001, N'El usuario no existe.', 1;
END
GO

/* auth.usp_Users_GetSessionState · F1/B1.5 · 2026-12-09
   Estado para revalidar una sesión (cada N minutos). Sin fila si el usuario ya no existe. */
CREATE OR ALTER PROCEDURE auth.usp_Users_GetSessionState
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Id, Phone, SecurityStamp, IsActive, LockoutEnd, MustChangePassword
    FROM auth.Users
    WHERE Id = @UserId;
END
GO

/* auth.usp_Users_GetPermissions · F1/B1.5 · 2026-12-09
   Códigos de permiso del usuario (unión de sus roles), sin repetidos. */
CREATE OR ALTER PROCEDURE auth.usp_Users_GetPermissions
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT DISTINCT p.Code
    FROM auth.UserRoles ur
    JOIN auth.RolePermissions rp ON rp.RoleId = ur.RoleId
    JOIN auth.Permissions p      ON p.Id = rp.PermissionId
    WHERE ur.UserId = @UserId
    ORDER BY p.Code;
END
GO

/* auth.usp_Users_GetRoles · F1/B1.5 · 2026-12-09
   Roles del usuario (código y nombre). */
CREATE OR ALTER PROCEDURE auth.usp_Users_GetRoles
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT r.Code, r.Name
    FROM auth.UserRoles ur
    JOIN auth.Roles r ON r.Id = ur.RoleId
    WHERE ur.UserId = @UserId
    ORDER BY r.Code;
END
GO

/* auth.usp_Users_Create · F1/B1.5 · 2026-12-09
   Crea un usuario con sus roles (@RoleCodes separados por coma). Devuelve su Id.
   50004 si el teléfono o el correo ya existen; 50002 si un rol no existe. */
CREATE OR ALTER PROCEDURE auth.usp_Users_Create
    @Phone              NVARCHAR(16),
    @Email              NVARCHAR(256) = NULL,
    @PasswordHash       NVARCHAR(512),
    @MustChangePassword BIT,
    @RoleCodes          NVARCHAR(500) = NULL,
    @CreatedBy          INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF EXISTS (SELECT 1 FROM auth.Users WHERE Phone = @Phone)
        THROW 50004, N'Ya existe un usuario con ese teléfono.', 1;
    IF @Email IS NOT NULL AND EXISTS (SELECT 1 FROM auth.Users WHERE Email = @Email)
        THROW 50004, N'Ya existe un usuario con ese correo.', 1;

    DECLARE @Roles TABLE (Code NVARCHAR(50) PRIMARY KEY);
    INSERT INTO @Roles (Code)
    SELECT DISTINCT LTRIM(RTRIM(value)) FROM STRING_SPLIT(ISNULL(@RoleCodes, N''), N',') WHERE LTRIM(RTRIM(value)) <> N'';

    IF EXISTS (SELECT 1 FROM @Roles x WHERE NOT EXISTS (SELECT 1 FROM auth.Roles r WHERE r.Code = x.Code))
        THROW 50002, N'Uno de los roles no existe.', 1;

    DECLARE @Id INT;
    BEGIN TRANSACTION;
        INSERT INTO auth.Users (Phone, Email, PasswordHash, MustChangePassword, CreatedBy)
        VALUES (@Phone, @Email, @PasswordHash, @MustChangePassword, @CreatedBy);
        SET @Id = SCOPE_IDENTITY();

        INSERT INTO auth.UserRoles (UserId, RoleId)
        SELECT @Id, r.Id FROM auth.Roles r JOIN @Roles x ON x.Code = r.Code;
    COMMIT TRANSACTION;

    SELECT @Id;
END
GO

/* auth.usp_Users_SetRoles · F1/B1.5 · 2026-12-09
   Reemplaza los roles de un usuario (@RoleCodes separados por coma; vacío = sin roles). */
CREATE OR ALTER PROCEDURE auth.usp_Users_SetRoles
    @UserId    INT,
    @RoleCodes NVARCHAR(500) = NULL,
    @UpdatedBy INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Id = @UserId)
        THROW 50001, N'El usuario no existe.', 1;

    DECLARE @Roles TABLE (Code NVARCHAR(50) PRIMARY KEY);
    INSERT INTO @Roles (Code)
    SELECT DISTINCT LTRIM(RTRIM(value)) FROM STRING_SPLIT(ISNULL(@RoleCodes, N''), N',') WHERE LTRIM(RTRIM(value)) <> N'';

    IF EXISTS (SELECT 1 FROM @Roles x WHERE NOT EXISTS (SELECT 1 FROM auth.Roles r WHERE r.Code = x.Code))
        THROW 50002, N'Uno de los roles no existe.', 1;

    BEGIN TRANSACTION;
        DELETE FROM auth.UserRoles WHERE UserId = @UserId;
        INSERT INTO auth.UserRoles (UserId, RoleId)
        SELECT @UserId, r.Id FROM auth.Roles r JOIN @Roles x ON x.Code = r.Code;
        UPDATE auth.Users SET UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UpdatedBy WHERE Id = @UserId;
    COMMIT TRANSACTION;
END
GO

/* auth.usp_Users_UpdatePassword · F1/B1.5 · 2026-12-09
   Guarda un hash nuevo. @RotateStamp = 1 (cambio de contraseña) invalida las demás sesiones; 0 (rehash) no.
   Devuelve el SecurityStamp vigente. */
CREATE OR ALTER PROCEDURE auth.usp_Users_UpdatePassword
    @UserId             INT,
    @PasswordHash       NVARCHAR(512),
    @MustChangePassword BIT,
    @RotateStamp        BIT,
    @UpdatedBy          INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE auth.Users
    SET PasswordHash       = @PasswordHash,
        MustChangePassword = @MustChangePassword,
        SecurityStamp      = CASE WHEN @RotateStamp = 1 THEN NEWID() ELSE SecurityStamp END,
        UpdatedAt          = SYSUTCDATETIME(),
        UpdatedBy          = @UpdatedBy
    OUTPUT inserted.SecurityStamp
    WHERE Id = @UserId;

    IF @@ROWCOUNT = 0
        THROW 50001, N'El usuario no existe.', 1;
END
GO

/* auth.usp_Users_CountReal · F1/B1.5 · 2026-12-09
   Cuántos usuarios reales hay (sin los de prueba __dev__). Lo usa la creación del usuario inicial. */
CREATE OR ALTER PROCEDURE auth.usp_Users_CountReal
AS
BEGIN
    SET NOCOUNT ON;

    SELECT COUNT(*) FROM auth.Users WHERE Email IS NULL OR Email NOT LIKE N'\_\_dev\_\_%' ESCAPE N'\';
END
GO

/* auth.usp_Users_DeleteDev · F1/B1.5 · 2026-12-09
   Borra un usuario de prueba (correo "__dev__…") y sus roles. Nunca borra usuarios reales: 50005 si no es __dev__. */
CREATE OR ALTER PROCEDURE auth.usp_Users_DeleteDev
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Id = @UserId)
        RETURN;
    IF NOT EXISTS (SELECT 1 FROM auth.Users WHERE Id = @UserId AND Email LIKE N'\_\_dev\_\_%' ESCAPE N'\')
        THROW 50005, N'Solo se pueden borrar usuarios de prueba (__dev__).', 1;

    BEGIN TRANSACTION;
        DELETE FROM auth.UserRoles WHERE UserId = @UserId;
        DELETE FROM auth.Users     WHERE Id = @UserId;
    COMMIT TRANSACTION;
END
GO

/* auth.usp_Permissions_GetAll · F1/B1.5 · 2026-12-09
   Catálogo de permisos (para checks y, en B5.2, la matriz de permisos). */
CREATE OR ALTER PROCEDURE auth.usp_Permissions_GetAll
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Id, Code, Description, Module FROM auth.Permissions ORDER BY Module, Code;
END
GO

/* ===== Datos: permisos base, roles y sus permisos (también en 03_datos_iniciales.sql) ===== */

MERGE auth.Permissions AS t
USING (VALUES
    (N'Dev.Access',      N'Entrar al hub de desarrollador /dev.',            N'Dev'),
    (N'Admin.Access',    N'Entrar al área de administración.',               N'Admin'),
    (N'Catalog.View',    N'Ver el catálogo en la administración.',           N'Catalog'),
    (N'Catalog.Edit',    N'Crear y editar categorías y elementos.',          N'Catalog'),
    (N'Orders.View',     N'Ver pedidos.',                                    N'Orders'),
    (N'Orders.Confirm',  N'Confirmar pagos de pedidos.',                     N'Orders'),
    (N'Orders.Deliver',  N'Enviar entregables y terminar pedidos.',          N'Orders'),
    (N'Users.Manage',    N'Administrar usuarios.',                           N'Users'),
    (N'Roles.Manage',    N'Administrar roles y permisos.',                   N'Users'),
    (N'Settings.Manage', N'Cambiar la configuración del sitio.',             N'Settings'),
    (N'Logs.View',       N'Ver logs de errores y eventos.',                  N'Logs'),
    (N'Stats.View',      N'Ver el panel de estadísticas.',                   N'Stats')
) AS s (Code, Description, Module)
ON t.Code = s.Code
WHEN NOT MATCHED THEN INSERT (Code, Description, Module) VALUES (s.Code, s.Description, s.Module);
GO

MERGE auth.Roles AS t
USING (VALUES
    (N'Developer',     N'Desarrollador', N'Todos los permisos, incluido /dev.'),
    (N'Administrator', N'Administrador', N'Todos los permisos excepto /dev.'),
    (N'Customer',      N'Cliente',       N'Cuenta de cliente (permisos en F4).')
) AS s (Code, Name, Description)
ON t.Code = s.Code
WHEN NOT MATCHED THEN INSERT (Code, Name, Description, IsSystem) VALUES (s.Code, s.Name, s.Description, 1);
GO

-- Desarrollador: siempre todos. Administrador: todos menos Dev.Access, solo si aún no tiene permisos
-- (así, re-ejecutar no devuelve lo que se le quite en B5.2).
INSERT INTO auth.RolePermissions (RoleId, PermissionId)
SELECT r.Id, p.Id
FROM auth.Roles r
CROSS JOIN auth.Permissions p
WHERE (r.Code = N'Developer'
       OR (r.Code = N'Administrator' AND p.Code <> N'Dev.Access'
           AND NOT EXISTS (SELECT 1 FROM auth.RolePermissions y WHERE y.RoleId = r.Id)))
  AND NOT EXISTS (SELECT 1 FROM auth.RolePermissions x WHERE x.RoleId = r.Id AND x.PermissionId = p.Id);
GO

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-09_003_F1-B1.5_auth')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-09_003_F1-B1.5_auth', N'B1.5', N'Esquema auth (usuarios, roles, permisos), SPs de sesión y datos base.');
GO
