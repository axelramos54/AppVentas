/* 02_procedimientos.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.5 · 2026-12-09
   Estado consolidado más reciente de todos los procedimientos almacenados.
   Re-ejecutable: CREATE OR ALTER PROCEDURE. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- sqlcmd lo deja en OFF; los índices filtrados y los SPs que escriben en sus tablas lo requieren (B1.3)
GO

/* ===== dbo: sistema ===== */

/* dbo.usp_System_Ping · F1/B1.1 · 2026-12-06
   Comprueba la conexión: devuelve BD, versión y edición del servidor, compatibilidad y hora UTC. */
CREATE OR ALTER PROCEDURE dbo.usp_System_Ping
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    SELECT
        DatabaseName       = DB_NAME(),
        ServerVersion      = CAST(SERVERPROPERTY('ProductVersion') AS NVARCHAR(128)),
        ServerEdition      = CAST(SERVERPROPERTY('Edition') AS NVARCHAR(128)),
        CompatibilityLevel = CAST(d.compatibility_level AS INT),
        ServerUtcNow       = SYSUTCDATETIME()
    FROM sys.databases AS d
    WHERE d.database_id = DB_ID();
END
GO

/* dbo.usp_SchemaVersions_GetLatest · F1/B1.1 · 2026-12-06
   Devuelve los últimos @Top scripts aplicados (1 a 100), del más reciente al más antiguo. */
CREATE OR ALTER PROCEDURE dbo.usp_SchemaVersions_GetLatest
    @Top INT = 10
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Top IS NULL OR @Top < 1 OR @Top > 100
        THROW 50002, N'@Top debe estar entre 1 y 100.', 1;

    SELECT TOP (@Top) Id, AppliedAt, Block, Description
    FROM dbo.SchemaVersions
    ORDER BY AppliedAt DESC, Id DESC;
END
GO

/* ===== logs ===== */

/* logs.usp_ErrorLogs_Insert · F1/B1.3 · 2026-12-06
   Registra un error y devuelve su Id. */
CREATE OR ALTER PROCEDURE logs.usp_ErrorLogs_Insert
    @Level      NVARCHAR(20),
    @Source     NVARCHAR(256),
    @Message    NVARCHAR(2000),
    @StackTrace NVARCHAR(MAX) = NULL,
    @Path       NVARCHAR(512) = NULL,
    @UserId     INT = NULL,
    @RequestId  NVARCHAR(128) = NULL,
    @Block      NVARCHAR(10) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Level IS NULL OR @Level NOT IN (N'Warning', N'Error', N'Critical')
        THROW 50002, N'@Level debe ser Warning, Error o Critical.', 1;
    IF NULLIF(LTRIM(@Source), N'') IS NULL OR NULLIF(LTRIM(@Message), N'') IS NULL
        THROW 50002, N'@Source y @Message son obligatorios.', 1;

    INSERT INTO logs.ErrorLogs (Level, Source, Message, StackTrace, Path, UserId, RequestId, Block)
    VALUES (@Level, @Source, @Message, @StackTrace, @Path, @UserId, @RequestId, @Block);

    SELECT Id = CAST(SCOPE_IDENTITY() AS BIGINT);
END
GO

/* logs.usp_ErrorLogs_GetLatest · F1/B1.3 · 2026-12-06
   Últimos @Top errores (1 a 500), sin stack trace, con filtros opcionales (bloque, nivel, texto, RequestId). */
CREATE OR ALTER PROCEDURE logs.usp_ErrorLogs_GetLatest
    @Top       INT = 50,
    @Block     NVARCHAR(10) = NULL,
    @Level     NVARCHAR(20) = NULL,
    @Search    NVARCHAR(200) = NULL,
    @RequestId NVARCHAR(128) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Top IS NULL OR @Top < 1 OR @Top > 500
        THROW 50002, N'@Top debe estar entre 1 y 500.', 1;

    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');

    SELECT TOP (@Top) Id, OccurredAt, Level, Source, Message, Path, UserId, RequestId, Block
    FROM logs.ErrorLogs
    WHERE (@Block IS NULL OR Block = @Block)
      AND (@Level IS NULL OR Level = @Level)
      AND (@RequestId IS NULL OR RequestId = @RequestId)
      AND (@Search IS NULL OR CHARINDEX(@Search, Message) > 0 OR CHARINDEX(@Search, Source) > 0)
    ORDER BY OccurredAt DESC, Id DESC;
END
GO

/* logs.usp_ErrorLogs_GetById · F1/B1.3 · 2026-12-06
   Un error con su stack trace. 50001 si no existe. */
CREATE OR ALTER PROCEDURE logs.usp_ErrorLogs_GetById
    @Id BIGINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM logs.ErrorLogs WHERE Id = @Id)
        THROW 50001, N'El error no existe.', 1;

    SELECT Id, OccurredAt, Level, Source, Message, StackTrace, Path, UserId, RequestId, Block
    FROM logs.ErrorLogs
    WHERE Id = @Id;
END
GO

/* logs.usp_EventLogs_Insert · F1/B1.3 · 2026-12-06
   Registra un evento importante del sitio y devuelve su Id. @Data debe ser JSON válido. */
CREATE OR ALTER PROCEDURE logs.usp_EventLogs_Insert
    @EventType   NVARCHAR(100),
    @Entity      NVARCHAR(100) = NULL,
    @EntityId    NVARCHAR(100) = NULL,
    @UserId      INT = NULL,
    @Description NVARCHAR(1000) = NULL,
    @Data        NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(@EventType), N'') IS NULL
        THROW 50002, N'@EventType es obligatorio.', 1;
    IF @Data IS NOT NULL AND ISJSON(@Data) = 0
        THROW 50002, N'@Data debe ser JSON válido.', 1;

    INSERT INTO logs.EventLogs (EventType, Entity, EntityId, UserId, Description, Data)
    VALUES (@EventType, @Entity, @EntityId, @UserId, @Description, @Data);

    SELECT Id = CAST(SCOPE_IDENTITY() AS BIGINT);
END
GO

/* logs.usp_EventLogs_GetLatest · F1/B1.3 · 2026-12-06
   Últimos @Top eventos (1 a 500), con filtro opcional por tipo. */
CREATE OR ALTER PROCEDURE logs.usp_EventLogs_GetLatest
    @Top       INT = 50,
    @EventType NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Top IS NULL OR @Top < 1 OR @Top > 500
        THROW 50002, N'@Top debe estar entre 1 y 500.', 1;

    SELECT TOP (@Top) Id, OccurredAt, EventType, Entity, EntityId, UserId, Description, Data
    FROM logs.EventLogs
    WHERE (@EventType IS NULL OR EventType = @EventType)
    ORDER BY OccurredAt DESC, Id DESC;
END
GO

/* logs.usp_AnalyticsEvents_Insert · F1/B1.3 · 2026-12-06
   Registra un evento de analítica (sin IP) y devuelve su Id. */
CREATE OR ALTER PROCEDURE logs.usp_AnalyticsEvents_Insert
    @EventType NVARCHAR(50),
    @Channel   NVARCHAR(20),
    @SessionId NVARCHAR(64) = NULL,
    @UserId    INT = NULL,
    @Data      NVARCHAR(MAX) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(@EventType), N'') IS NULL
        THROW 50002, N'@EventType es obligatorio.', 1;
    IF @Channel IS NULL OR @Channel NOT IN (N'Web', N'Telegram', N'WhatsApp')
        THROW 50002, N'@Channel debe ser Web, Telegram o WhatsApp.', 1;
    IF @Data IS NOT NULL AND ISJSON(@Data) = 0
        THROW 50002, N'@Data debe ser JSON válido.', 1;

    INSERT INTO logs.AnalyticsEvents (EventType, Channel, SessionId, UserId, Data)
    VALUES (@EventType, @Channel, @SessionId, @UserId, @Data);

    SELECT Id = CAST(SCOPE_IDENTITY() AS BIGINT);
END
GO

/* logs.usp_AnalyticsEvents_GetLatest · F1/B1.3 · 2026-12-06
   Últimos @Top eventos de analítica (1 a 500), con filtros opcionales por tipo y canal. */
CREATE OR ALTER PROCEDURE logs.usp_AnalyticsEvents_GetLatest
    @Top       INT = 50,
    @EventType NVARCHAR(50) = NULL,
    @Channel   NVARCHAR(20) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Top IS NULL OR @Top < 1 OR @Top > 500
        THROW 50002, N'@Top debe estar entre 1 y 500.', 1;

    SELECT TOP (@Top) Id, OccurredAt, EventType, Channel, SessionId, UserId, Data
    FROM logs.AnalyticsEvents
    WHERE (@EventType IS NULL OR EventType = @EventType)
      AND (@Channel IS NULL OR Channel = @Channel)
    ORDER BY OccurredAt DESC, Id DESC;
END
GO

/* logs.usp_Logs_DeleteDevRows · F1/B1.3 · 2026-12-06
   Borra solo los registros de prueba de los checks (Source/EventType que empiezan con "__dev__").
   Devuelve cuántos borró de cada tabla. */
CREATE OR ALTER PROCEDURE logs.usp_Logs_DeleteDevRows
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Errors INT, @Events INT, @Analytics INT;

    BEGIN TRANSACTION;
        DELETE FROM logs.ErrorLogs       WHERE Source    LIKE N'\_\_dev\_\_%' ESCAPE N'\';
        SET @Errors = @@ROWCOUNT;
        DELETE FROM logs.EventLogs       WHERE EventType LIKE N'\_\_dev\_\_%' ESCAPE N'\';
        SET @Events = @@ROWCOUNT;
        DELETE FROM logs.AnalyticsEvents WHERE EventType LIKE N'\_\_dev\_\_%' ESCAPE N'\';
        SET @Analytics = @@ROWCOUNT;
    COMMIT TRANSACTION;

    SELECT ErrorLogs = @Errors, EventLogs = @Events, AnalyticsEvents = @Analytics;
END
GO


/* ===== auth (F1/B1.5) ===== */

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

