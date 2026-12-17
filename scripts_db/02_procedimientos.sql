/* 02_procedimientos.sql · F0/B0.3 · 2026-12-06 · actualizado F4/B4.1 · 2026-12-16
   Estado consolidado más reciente de todos los procedimientos almacenados y funciones.
   Re-ejecutable: CREATE OR ALTER PROCEDURE. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- sqlcmd lo deja en OFF; los índices filtrados y los SPs que escriben en sus tablas lo requieren (B1.3)
GO

/* ===== Protección de versión (F3/B3.3) =====
   Los consolidados crean una BD desde cero (o vuelven a aplicarse sobre una que ya está al día). Sobre una BD que
   ya existe en una versión anterior NO la actualizan (no agregan columnas a tablas existentes) y dejarían errores a medias.
   Si dbo.SchemaVersions ya tiene registros pero le falta el último incremental, avisa y no ejecuta nada más del script:
   SET NOEXEC ON compila sin ejecutar los lotes siguientes (funciona igual en SSMS y en sqlcmd); al final se apaga.
   Al agregar un incremental nuevo, actualiza aquí su Id en 01, 02 y 03 (lo comprueba B3_3_ScriptGuardTests). */
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NOT NULL   -- anidado: en una BD nueva la tabla aún no existe
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions) AND NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_016_F4-B4.1_registro_clientes')
    BEGIN
        RAISERROR(N'Esta base de datos está en una versión anterior y los consolidados no la actualizan. No se ejecutó nada de este script; los errores que aparezcan después son solo de compilación. Aplica en orden los incrementales de scripts_db/historial/ que falten en dbo.SchemaVersions.', 16, 1);
        SET NOEXEC ON;
    END
END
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


/* ===== catalog (F2/B2.1) ===== */


/* catalog.usp_ActionTypes_GetAll · F2/B2.1 · 2026-12-15
   Los 9 tipos de acción en su orden. */
CREATE OR ALTER PROCEDURE catalog.usp_ActionTypes_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Code, Name, Design, Description, DefaultLabel, DefaultIcon, SortOrder
    FROM catalog.ActionTypes
    ORDER BY SortOrder, Id;
END
GO

/* catalog.usp_Categories_GetAll · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Categorías en su orden, con el número de elementos activos y el total. @IncludeInactive = 1 para el admin. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_GetAll
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.Id, c.Name, c.Slug, c.Description, c.ImagePath, c.SortOrder, c.GridSize, c.IsActive,
           (SELECT COUNT(*) FROM catalog.Items i WHERE i.CategoryId = c.Id AND i.IsActive = 1) AS ItemCount,
           (SELECT COUNT(*) FROM catalog.Items i WHERE i.CategoryId = c.Id) AS TotalItemCount,
           c.RowVer
    FROM catalog.Categories c
    WHERE c.IsActive = 1 OR @IncludeInactive = 1
    ORDER BY c.SortOrder, c.Name, c.Id;
END
GO

/* catalog.usp_CategoryAttributes_GetByCategory · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Atributos de una categoría en su orden. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_GetByCategory
    @CategoryId      INT,
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, [Key], Label, DataType, IsFilterable, IsMultiValue, SortOrder, IsActive, RowVer
    FROM catalog.CategoryAttributes
    WHERE CategoryId = @CategoryId AND (IsActive = 1 OR @IncludeInactive = 1)
    ORDER BY SortOrder, Id;
END
GO

/* catalog.usp_CategoryAttributes_GetValues · F2/B2.1 · 2026-12-15
   Valores distintos de un atributo en los elementos activos de la categoría, con su conteo (menús de filtro). */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_GetValues
    @CategoryId   INT,
    @AttributeKey NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT v.Value, COUNT(DISTINCT v.ItemId) AS ItemCount
    FROM catalog.CategoryAttributes a
    JOIN catalog.ItemAttributeValues v ON v.AttributeId = a.Id
    JOIN catalog.Items i ON i.Id = v.ItemId AND i.IsActive = 1
    WHERE a.CategoryId = @CategoryId AND a.[Key] = @AttributeKey AND a.IsActive = 1
    GROUP BY v.Value
    ORDER BY v.Value;
END
GO

/* catalog.usp_CategoryActions_GetByCategory · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Botones de una categoría con su tipo, en su orden. @OnlyEnabled = 1 para el sitio público. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_GetByCategory
    @CategoryId  INT,
    @OnlyEnabled BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ca.Id, ca.CategoryId, ca.ActionTypeId, t.Code AS ActionTypeCode, t.Design,
           ca.Label, ca.Icon, ca.IsEnabled, ca.SortOrder, ca.Config, ca.RowVer
    FROM catalog.CategoryActions ca
    JOIN catalog.ActionTypes t ON t.Id = ca.ActionTypeId
    WHERE ca.CategoryId = @CategoryId AND (ca.IsEnabled = 1 OR @OnlyEnabled = 0)
    ORDER BY ca.SortOrder, ca.Id;
END
GO

/* catalog.tvf_PromotionPrice · F2/B2.6 · 2026-12-16
   Precio con una promoción: porcentaje redondeado a pesos enteros (decisión 2A) o precio final fijo. */
CREATE OR ALTER FUNCTION catalog.tvf_PromotionPrice
(
    @DiscountType  NVARCHAR(10),
    @DiscountValue DECIMAL(10,2),
    @Price         DECIMAL(10,2)
)
RETURNS TABLE
AS
RETURN
    SELECT CAST(CASE @DiscountType
                    WHEN N'Percent' THEN ROUND(@Price * (100 - @DiscountValue) / 100, 0)
                    ELSE @DiscountValue
                END AS DECIMAL(10,2)) AS PromoPrice;
GO

/* catalog.tvf_ItemPromotion · F2/B2.6 · 2026-12-16
   La promoción vigente que deja el precio más bajo para un elemento (decisión 3A). Nada si ninguna lo baja. */
CREATE OR ALTER FUNCTION catalog.tvf_ItemPromotion
(
    @ItemId     INT,
    @CategoryId INT,
    @Price      DECIMAL(10,2),
    @Now        DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT TOP (1) p.Id AS PromotionId, x.PromoPrice, p.EndsAt AS PromoEndsAt
    FROM catalog.Promotions p
    CROSS APPLY catalog.tvf_PromotionPrice(p.DiscountType, p.DiscountValue, @Price) x
    WHERE @Price IS NOT NULL
      AND p.CategoryId = @CategoryId
      AND p.IsActive = 1
      AND (p.StartsAt IS NULL OR p.StartsAt <= @Now)
      AND (p.EndsAt IS NULL OR p.EndsAt > @Now)
      AND (p.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id AND pi.ItemId = @ItemId))
      AND x.PromoPrice < @Price
    ORDER BY x.PromoPrice, p.EndsAt, p.Id;
GO

/* catalog.tvf_ActivePromotions · F2/B2.6 · 2026-12-16
   Promociones vigentes (de una categoría o de todas) con los elementos que rebajan y el mayor porcentaje. */
CREATE OR ALTER FUNCTION catalog.tvf_ActivePromotions
(
    @CategoryId INT,
    @Now        DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT p.Id, p.CategoryId, p.Name, p.Description, p.DiscountType, p.DiscountValue, p.Scope,
           p.StartsAt, p.EndsAt, p.ThemeKey, s.ItemCount, s.MaxPercent
    FROM catalog.Promotions p
    CROSS APPLY (SELECT COUNT(*) AS ItemCount,
                        MAX(CAST(ROUND((i.Price - x.PromoPrice) * 100 / i.Price, 0) AS INT)) AS MaxPercent
                 FROM catalog.Items i
                 CROSS APPLY catalog.tvf_PromotionPrice(p.DiscountType, p.DiscountValue, i.Price) x
                 WHERE i.CategoryId = p.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price > 0
                   AND x.PromoPrice < i.Price
                   AND (p.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id AND pi.ItemId = i.Id))) s
    WHERE (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
      AND p.IsActive = 1
      AND (p.StartsAt IS NULL OR p.StartsAt <= @Now)
      AND (p.EndsAt IS NULL OR p.EndsAt > @Now)
      AND s.ItemCount > 0;
GO

/* catalog.tvf_ActiveBundles · F2/B2.6 · 2026-12-16
   Paquetes vigentes de una categoría con sus elementos elegibles y la suma normal de los N más caros (ahorro máximo). */
CREATE OR ALTER FUNCTION catalog.tvf_ActiveBundles
(
    @CategoryId INT,
    @Now        DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT b.Id, b.CategoryId, b.Name, b.Slug, b.Description, b.ItemCount, b.Price, b.Scope, b.StartsAt, b.EndsAt, b.SortOrder,
           e.EligibleCount, m.MaxNormalTotal
    FROM catalog.Bundles b
    CROSS APPLY (SELECT COUNT(*) AS EligibleCount
                 FROM catalog.Items i
                 WHERE i.CategoryId = b.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0
                   AND (b.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = i.Id))) e
    CROSS APPLY (SELECT SUM(t.Price) AS MaxNormalTotal
                 FROM (SELECT TOP (b.ItemCount) i.Price
                       FROM catalog.Items i
                       WHERE i.CategoryId = b.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0
                         AND (b.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = i.Id))
                       ORDER BY i.Price DESC) t) m
    WHERE b.CategoryId = @CategoryId
      AND b.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now)
      AND (b.EndsAt IS NULL OR b.EndsAt > @Now)
      AND e.EligibleCount >= b.ItemCount;
GO

/* catalog.usp_Items_GetPaged · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Elementos activos de una categoría, paginados (OFFSET/FETCH) con orden estable.
   - @Search: nombre, descripción corta o cualquier valor de atributo; sin acentos ni mayúsculas (decisión 4).
   - @Filters: JSON [{"key":"genre","values":["Drama","Comedia"]}] → OR dentro de una clave, AND entre claves.
   - @OnlyCollections / @OnlyFeatured: acciones Collections y destacados.
   - @Sort: Name (por defecto) | Newest (por @SortAttributeKey numérico o fecha de alta) | Popular (pedidos, destacados).
   - @OnlyPromotions: solo elementos con una promoción vigente (botón Promociones, B2.6).
   - @BundleSlug: solo los elementos elegibles de un paquete vigente (modo armado, B2.6); si no existe, ninguno.
   Cada fila trae TotalCount (total con los mismos filtros). Con PromoPrice/PromotionId/PromoEndsAt de la mejor promoción. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPaged
    @CategoryId      INT,
    @Search          NVARCHAR(100) = NULL,
    @Filters         NVARCHAR(MAX) = NULL,
    @OnlyCollections BIT = 0,
    @OnlyFeatured    BIT = 0,
    @Sort            NVARCHAR(10) = N'Name',
    @SortAttributeKey NVARCHAR(50) = NULL,
    @OnlyPromotions  BIT = 0,
    @BundleSlug      NVARCHAR(100) = NULL,
    @Page            INT = 1,
    @PageSize        INT = 24
AS
BEGIN
    SET NOCOUNT ON;

    IF @Page < 1 OR @PageSize NOT BETWEEN 1 AND 100 OR @Sort NOT IN (N'Name', N'Newest', N'Popular')
        THROW 50002, N'Parámetros de paginación u orden no válidos.', 1;
    IF @Filters IS NOT NULL AND ISJSON(@Filters) = 0
        THROW 50002, N'Filtros no válidos.', 1;

    -- Texto de búsqueda con comodines escapados ([ % _).
    DECLARE @Pattern NVARCHAR(210) = NULL;
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    IF @Search IS NOT NULL
        SET @Pattern = N'%' + REPLACE(REPLACE(REPLACE(@Search, N'[', N'[[]'), N'%', N'[%]'), N'_', N'[_]') + N'%';

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @BundleId INT = NULL, @BundleScope NVARCHAR(10) = NULL;
    IF @BundleSlug IS NOT NULL
        SELECT @BundleId = b.Id, @BundleScope = b.Scope
        FROM catalog.Bundles b
        WHERE b.CategoryId = @CategoryId AND b.Slug = @BundleSlug AND b.IsActive = 1
          AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now);

    SELECT i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest,
           i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt,
           COUNT(*) OVER () AS TotalCount
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    OUTER APPLY (SELECT MAX(TRY_CAST(v.Value AS INT)) AS SortValue
                 FROM catalog.ItemAttributeValues v
                 JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
                 WHERE @Sort = N'Newest' AND @SortAttributeKey IS NOT NULL
                   AND v.ItemId = i.Id AND a.[Key] = @SortAttributeKey) s
    WHERE i.CategoryId = @CategoryId
      AND i.IsActive = 1
      AND (@OnlyCollections = 0 OR i.IsCollection = 1)
      AND (@OnlyFeatured = 0 OR i.IsFeatured = 1)
      AND (@OnlyPromotions = 0 OR pr.PromotionId IS NOT NULL)
      AND (@BundleSlug IS NULL OR (@BundleId IS NOT NULL AND i.IsPriceOnRequest = 0
           AND (@BundleScope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = @BundleId AND bi.ItemId = i.Id))))
      AND (@Pattern IS NULL
           OR i.Name COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI
           OR i.ShortDescription COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI
           OR EXISTS (SELECT 1 FROM catalog.ItemAttributeValues v
                      WHERE v.ItemId = i.Id
                        AND v.Value COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI))
      -- División relacional: no queda ninguna clave del filtro sin un valor que coincida.
      AND (@Filters IS NULL OR NOT EXISTS (
            SELECT 1
            FROM OPENJSON(@Filters) WITH ([key] NVARCHAR(50) '$.key', [values] NVARCHAR(MAX) '$.values' AS JSON) f
            WHERE NOT EXISTS (
                SELECT 1
                FROM catalog.ItemAttributeValues v
                JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
                WHERE v.ItemId = i.Id
                  AND a.[Key] = f.[key]
                  AND v.Value IN (SELECT j.value FROM OPENJSON(f.[values]) j))))
    ORDER BY
        CASE WHEN @Sort = N'Popular' THEN i.OrderCount END DESC,
        CASE WHEN @Sort = N'Popular' THEN CAST(i.IsFeatured AS INT) END DESC,
        CASE WHEN @Sort = N'Newest' THEN s.SortValue END DESC,
        CASE WHEN @Sort = N'Newest' THEN i.CreatedAt END DESC,
        i.Name, i.Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;
END
GO

/* catalog.usp_Items_GetRecommended · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Elementos destacados al azar de una categoría (acción Recommend). Si no hay destacados, cualquiera activo. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetRecommended
    @CategoryId INT,
    @Count      INT = 3
AS
BEGIN
    SET NOCOUNT ON;
    IF @Count NOT BETWEEN 1 AND 24 THROW 50002, N'Cantidad no válida.', 1;

    SELECT TOP (@Count) i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest,
           i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt, 0 AS TotalCount
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE i.CategoryId = @CategoryId AND i.IsActive = 1
    ORDER BY i.IsFeatured DESC, NEWID();
END
GO

/* catalog.usp_Items_GetBySlug · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Detalle de un elemento activo por categoría y slug (panel de detalle, B2.5). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetBySlug
    @CategorySlug NVARCHAR(100),
    @ItemSlug     NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE c.Slug = @CategorySlug AND i.Slug = @ItemSlug AND i.IsActive = 1 AND c.IsActive = 1;
END
GO

/* catalog.usp_Promotions_GetActiveByCategory · F2/B2.6 · 2026-12-16
   Promociones vigentes de una categoría (tarjeta «Promociones»), las que terminan antes primero. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetActiveByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, Name, Description, DiscountType, DiscountValue, Scope, StartsAt, EndsAt, ThemeKey, ItemCount, MaxPercent
    FROM catalog.tvf_ActivePromotions(@CategoryId, SYSUTCDATETIME())
    ORDER BY CASE WHEN EndsAt IS NULL THEN 1 ELSE 0 END, EndsAt, MaxPercent DESC, Id;
END
GO

/* catalog.usp_Promotions_GetHighlighted · F2/B2.6 · 2026-12-16
   La promoción vigente para el aside del Inicio: de una categoría activa con el botón Promociones encendido;
   primero la que termina antes y, a igualdad, la de mayor descuento. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetHighlighted
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (1) p.Id, p.CategoryId, c.Slug AS CategorySlug, c.Name AS CategoryName, p.Name, p.Description,
           p.DiscountType, p.DiscountValue, p.Scope, p.StartsAt, p.EndsAt, p.ThemeKey, p.ItemCount, p.MaxPercent
    FROM catalog.tvf_ActivePromotions(NULL, SYSUTCDATETIME()) p
    JOIN catalog.Categories c ON c.Id = p.CategoryId AND c.IsActive = 1
    WHERE EXISTS (SELECT 1
                  FROM catalog.CategoryActions a
                  JOIN catalog.ActionTypes t ON t.Id = a.ActionTypeId
                  WHERE a.CategoryId = c.Id AND a.IsEnabled = 1 AND t.Code = N'Promotions')
    ORDER BY CASE WHEN p.EndsAt IS NULL THEN 1 ELSE 0 END, p.EndsAt, p.MaxPercent DESC, p.Id;
END
GO

/* catalog.usp_Bundles_GetActiveByCategory · F2/B2.6 · 2026-12-16
   Paquetes vigentes con suficientes elementos elegibles, en su orden. MaxNormalTotal − Price = ahorro máximo. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_GetActiveByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, Name, Slug, Description, ItemCount, Price, Scope, StartsAt, EndsAt, SortOrder, EligibleCount, MaxNormalTotal
    FROM catalog.tvf_ActiveBundles(@CategoryId, SYSUTCDATETIME())
    ORDER BY SortOrder, Name, Id;
END
GO

/* catalog.usp_Bundles_Quote · F2/B2.6 · 2026-12-16
   Cotiza un paquete vigente con los slugs elegidos (JSON ["a","b"]): exactamente N, sin repetidos y todos elegibles.
   No existe o no está vigente → 50001; selección no válida → 50002. Devuelve la suma normal y el ahorro (puede ser ≤ 0). */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_Quote
    @CategoryId INT,
    @BundleSlug NVARCHAR(100),
    @ItemSlugs  NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @BundleId INT, @Count INT, @Price DECIMAL(10,2), @Scope NVARCHAR(10), @Name NVARCHAR(120);
    SELECT @BundleId = b.Id, @Count = b.ItemCount, @Price = b.Price, @Scope = b.Scope, @Name = b.Name
    FROM catalog.Bundles b
    WHERE b.CategoryId = @CategoryId AND b.Slug = @BundleSlug AND b.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now);
    IF @BundleId IS NULL THROW 50001, N'El paquete no existe o ya no está vigente.', 1;
    IF @ItemSlugs IS NULL OR ISJSON(@ItemSlugs) = 0 THROW 50002, N'Selección no válida.', 1;

    DECLARE @Selected TABLE (Slug NVARCHAR(200) NOT NULL PRIMARY KEY);
    INSERT INTO @Selected (Slug) SELECT DISTINCT CAST(value AS NVARCHAR(200)) FROM OPENJSON(@ItemSlugs) WHERE type = 1;
    IF (SELECT COUNT(*) FROM OPENJSON(@ItemSlugs)) <> (SELECT COUNT(*) FROM @Selected)
        THROW 50002, N'Hay elementos repetidos o no válidos.', 1;
    IF (SELECT COUNT(*) FROM @Selected) <> @Count
    BEGIN
        DECLARE @Message NVARCHAR(200) = CONCAT(N'Este paquete lleva exactamente ', @Count, N' elementos.');
        THROW 50002, @Message, 1;
    END

    DECLARE @Items TABLE (Id INT NOT NULL, Price DECIMAL(10,2) NOT NULL);
    INSERT INTO @Items (Id, Price)
    SELECT i.Id, i.Price
    FROM @Selected s
    JOIN catalog.Items i ON i.CategoryId = @CategoryId AND i.Slug = s.Slug
    WHERE i.IsActive = 1 AND i.IsPriceOnRequest = 0
      AND (@Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = @BundleId AND bi.ItemId = i.Id));
    IF (SELECT COUNT(*) FROM @Items) <> @Count THROW 50002, N'Algún elemento no entra en este paquete.', 1;

    SELECT @BundleId AS BundleId, @Name AS Name, @Count AS ItemCount, @Price AS Price,
           SUM(Price) AS NormalTotal, SUM(Price) - @Price AS Savings
    FROM @Items;
END
GO

/* catalog.usp_Items_GetPrices · F2/B2.6 · 2026-12-16
   Precio normal y vigente de varios elementos (JSON [1,2,3]); F3 lo usa para congelar el precio del pedido. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPrices
    @ItemIds NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    IF @ItemIds IS NULL OR ISJSON(@ItemIds) = 0 THROW 50002, N'Lista de elementos no válida.', 1;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    SELECT i.Id, i.CategoryId, i.Price, i.IsPriceOnRequest, i.IsActive, pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    WHERE i.Id IN (SELECT TRY_CAST(value AS INT) FROM OPENJSON(@ItemIds))
    ORDER BY i.Id;
END
GO

/* catalog.usp_ItemAttributeValues_GetByItem · F2/B2.1 · 2026-12-15
   Valores de atributos de un elemento, en el orden del atributo y del valor. */
CREATE OR ALTER PROCEDURE catalog.usp_ItemAttributeValues_GetByItem
    @ItemId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.Id AS AttributeId, a.[Key], a.Label, a.DataType, v.Value
    FROM catalog.ItemAttributeValues v
    JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
    WHERE v.ItemId = @ItemId AND a.IsActive = 1
    ORDER BY a.SortOrder, a.Id, v.SortOrder, v.Value;
END
GO

/* catalog: escritura (administración, B2.7) */

/* catalog.usp_Categories_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea (@Id NULL) o actualiza una categoría. Slug duplicado → 50004; no existe → 50001;
   @RowVersion distinta (otro guardó antes) → 50004. @SortOrder NULL: al final al crear, sin cambio al actualizar. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_Save
    @Id          INT = NULL,
    @Name        NVARCHAR(100),
    @Slug        NVARCHAR(100),
    @Description NVARCHAR(500) = NULL,
    @SortOrder   INT = NULL,
    @GridSize    CHAR(1) = 'M',
    @IsActive    BIT = 1,
    @RowVersion  BINARY(8) = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@Name)), N'') IS NULL THROW 50002, N'El nombre es obligatorio.', 1;
    IF EXISTS (SELECT 1 FROM catalog.Categories WHERE Slug = @Slug AND Id <> ISNULL(@Id, 0))
        THROW 50004, N'Ya existe una categoría con ese slug.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Categories (Name, Slug, Description, SortOrder, GridSize, IsActive, CreatedBy)
        VALUES (@Name, @Slug, @Description,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.Categories)),
                @GridSize, @IsActive, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.Categories
    SET Name = @Name, Slug = @Slug, Description = @Description, SortOrder = ISNULL(@SortOrder, SortOrder), GridSize = @GridSize,
        IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND (@RowVersion IS NULL OR RowVer = @RowVersion);
    IF @@ROWCOUNT = 0
    BEGIN
        IF EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @Id)
            THROW 50004, N'Otra persona guardó cambios en esta categoría mientras la editabas. Actualiza la página e intenta de nuevo.', 1;
        THROW 50001, N'La categoría no existe.', 1;
    END
    SELECT @Id;
END
GO

/* catalog.usp_Categories_SetImage · F2/B2.1 · 2026-12-15
   Asigna (o quita con NULL) la imagen de una categoría. Devuelve la ruta anterior para borrar sus archivos. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_SetImage
    @Id        INT,
    @ImagePath NVARCHAR(260) = NULL,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Old TABLE (ImagePath NVARCHAR(260) NULL);
    UPDATE catalog.Categories
    SET ImagePath = @ImagePath, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    OUTPUT deleted.ImagePath INTO @Old
    WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La categoría no existe.', 1;
    SELECT ImagePath FROM @Old;
END
GO

/* catalog.usp_CategoryAttributes_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea o actualiza un atributo. La clave es única por categoría (50004) y no cambia de categoría.
   @RowVersion distinta → 50004. @SortOrder NULL: al final al crear, sin cambio al actualizar. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_Save
    @Id           INT = NULL,
    @CategoryId   INT,
    @Key          NVARCHAR(50),
    @Label        NVARCHAR(100),
    @DataType     NVARCHAR(10) = N'Text',
    @IsFilterable BIT = 0,
    @IsMultiValue BIT = 0,
    @SortOrder    INT = NULL,
    @IsActive     BIT = 1,
    @RowVersion   BINARY(8) = NULL,
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF EXISTS (SELECT 1 FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId AND [Key] = @Key AND Id <> ISNULL(@Id, 0))
        THROW 50004, N'Ya existe un atributo con esa clave en la categoría.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.CategoryAttributes (CategoryId, [Key], Label, DataType, IsFilterable, IsMultiValue, SortOrder, IsActive, CreatedBy)
        VALUES (@CategoryId, @Key, @Label, @DataType, @IsFilterable, @IsMultiValue,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId)),
                @IsActive, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.CategoryAttributes
    SET [Key] = @Key, Label = @Label, DataType = @DataType, IsFilterable = @IsFilterable, IsMultiValue = @IsMultiValue,
        SortOrder = ISNULL(@SortOrder, SortOrder), IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND CategoryId = @CategoryId AND (@RowVersion IS NULL OR RowVer = @RowVersion);
    IF @@ROWCOUNT = 0
    BEGIN
        IF EXISTS (SELECT 1 FROM catalog.CategoryAttributes WHERE Id = @Id AND CategoryId = @CategoryId)
            THROW 50004, N'Otra persona guardó cambios en este atributo mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
        THROW 50001, N'El atributo no existe en esa categoría.', 1;
    END
    SELECT @Id;
END
GO

/* catalog.usp_CategoryActions_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea o actualiza un botón de una categoría. Config: JSON validado antes por el servicio.
   @RowVersion distinta → 50004. @SortOrder NULL: al final al crear, sin cambio al actualizar. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_Save
    @Id           INT = NULL,
    @CategoryId   INT,
    @ActionTypeId INT,
    @Label        NVARCHAR(60),
    @Icon         NVARCHAR(60),
    @IsEnabled    BIT = 1,
    @SortOrder    INT = NULL,
    @Config       NVARCHAR(1000) = NULL,
    @RowVersion   BINARY(8) = NULL,
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF NOT EXISTS (SELECT 1 FROM catalog.ActionTypes WHERE Id = @ActionTypeId) THROW 50002, N'Tipo de acción no válido.', 1;
    IF @Config IS NOT NULL AND ISJSON(@Config) = 0 THROW 50002, N'La configuración no es JSON válido.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.CategoryActions (CategoryId, ActionTypeId, Label, Icon, IsEnabled, SortOrder, Config, CreatedBy)
        VALUES (@CategoryId, @ActionTypeId, @Label, @Icon, @IsEnabled,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.CategoryActions WHERE CategoryId = @CategoryId)),
                @Config, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.CategoryActions
    SET ActionTypeId = @ActionTypeId, Label = @Label, Icon = @Icon, IsEnabled = @IsEnabled, SortOrder = ISNULL(@SortOrder, SortOrder),
        Config = @Config, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND CategoryId = @CategoryId AND (@RowVersion IS NULL OR RowVer = @RowVersion);
    IF @@ROWCOUNT = 0
    BEGIN
        IF EXISTS (SELECT 1 FROM catalog.CategoryActions WHERE Id = @Id AND CategoryId = @CategoryId)
            THROW 50004, N'Otra persona guardó cambios en este botón mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
        THROW 50001, N'El botón no existe en esa categoría.', 1;
    END
    SELECT @Id;
END
GO

/* catalog.usp_Items_SetImage · F2/B2.1 · 2026-12-15
   Asigna (o quita con NULL) la imagen de un elemento. Devuelve la ruta anterior para borrar sus archivos. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_SetImage
    @Id        INT,
    @ImagePath NVARCHAR(260) = NULL,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Old TABLE (ImagePath NVARCHAR(260) NULL);
    UPDATE catalog.Items
    SET ImagePath = @ImagePath, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    OUTPUT deleted.ImagePath INTO @Old
    WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El elemento no existe.', 1;
    SELECT ImagePath FROM @Old;
END
GO

/* catalog.usp_Items_SetActive · F2/B2.1 · 2026-12-15
   Activa o desactiva un elemento (borrado lógico). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Items SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El elemento no existe.', 1;
END
GO

/* ===== Mover (subir / bajar) ===== */

/* catalog.usp_Categories_Move · F2/B2.7 · 2026-12-16
   Intercambia la categoría con su vecina (@Direction -1 sube, 1 baja). Antes normaliza el orden a 10, 20, 30…
   tocando solo las filas que no lo tienen. Devuelve 1 si se movió, 0 si ya estaba en el extremo. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;

    BEGIN TRANSACTION;
    WITH ordered AS
    (
        SELECT SortOrder, ROW_NUMBER() OVER (ORDER BY SortOrder, Name, Id) * 10 AS NewOrder
        FROM catalog.Categories WITH (UPDLOCK, HOLDLOCK)
    )
    UPDATE ordered SET SortOrder = NewOrder WHERE SortOrder <> NewOrder;

    DECLARE @Position INT = (SELECT SortOrder FROM catalog.Categories WHERE Id = @Id);
    IF @Position IS NULL THROW 50001, N'La categoría no existe.', 1;
    DECLARE @Other INT = (SELECT Id FROM catalog.Categories WHERE SortOrder = @Position + 10 * @Direction);
    IF @Other IS NOT NULL
    BEGIN
        UPDATE catalog.Categories SET SortOrder = @Position + 10 * @Direction, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
        UPDATE catalog.Categories SET SortOrder = @Position, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Other;
    END
    COMMIT TRANSACTION;
    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO

/* catalog.usp_CategoryAttributes_Move · F2/B2.7 · 2026-12-16
   Igual que usp_Categories_Move, dentro de la categoría del atributo. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;
    DECLARE @CategoryId INT = (SELECT CategoryId FROM catalog.CategoryAttributes WHERE Id = @Id);
    IF @CategoryId IS NULL THROW 50001, N'El atributo no existe.', 1;

    BEGIN TRANSACTION;
    WITH ordered AS
    (
        SELECT SortOrder, ROW_NUMBER() OVER (ORDER BY SortOrder, Id) * 10 AS NewOrder
        FROM catalog.CategoryAttributes WITH (UPDLOCK, HOLDLOCK)
        WHERE CategoryId = @CategoryId
    )
    UPDATE ordered SET SortOrder = NewOrder WHERE SortOrder <> NewOrder;

    DECLARE @Position INT = (SELECT SortOrder FROM catalog.CategoryAttributes WHERE Id = @Id);
    DECLARE @Other INT = (SELECT Id FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId AND SortOrder = @Position + 10 * @Direction);
    IF @Other IS NOT NULL
    BEGIN
        UPDATE catalog.CategoryAttributes SET SortOrder = @Position + 10 * @Direction, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
        UPDATE catalog.CategoryAttributes SET SortOrder = @Position, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Other;
    END
    COMMIT TRANSACTION;
    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO

/* catalog.usp_CategoryActions_Move · F2/B2.7 · 2026-12-16
   Igual que usp_Categories_Move, dentro de la categoría del botón. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;
    DECLARE @CategoryId INT = (SELECT CategoryId FROM catalog.CategoryActions WHERE Id = @Id);
    IF @CategoryId IS NULL THROW 50001, N'El botón no existe.', 1;

    BEGIN TRANSACTION;
    WITH ordered AS
    (
        SELECT SortOrder, ROW_NUMBER() OVER (ORDER BY SortOrder, Id) * 10 AS NewOrder
        FROM catalog.CategoryActions WITH (UPDLOCK, HOLDLOCK)
        WHERE CategoryId = @CategoryId
    )
    UPDATE ordered SET SortOrder = NewOrder WHERE SortOrder <> NewOrder;

    DECLARE @Position INT = (SELECT SortOrder FROM catalog.CategoryActions WHERE Id = @Id);
    DECLARE @Other INT = (SELECT Id FROM catalog.CategoryActions WHERE CategoryId = @CategoryId AND SortOrder = @Position + 10 * @Direction);
    IF @Other IS NOT NULL
    BEGIN
        UPDATE catalog.CategoryActions SET SortOrder = @Position + 10 * @Direction, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
        UPDATE catalog.CategoryActions SET SortOrder = @Position, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Other;
    END
    COMMIT TRANSACTION;
    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO


/* ===== Activar / desactivar sin abrir el formulario ===== */

/* catalog.usp_Categories_SetActive · F2/B2.7 · 2026-12-16
   Nunca se borra (decisión 2A): desactivar la saca del sitio y conserva todo. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Categories SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La categoría no existe.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_CategoryAttributes_SetActive · F2/B2.7 · 2026-12-16
   Los valores guardados se conservan; el servicio impide desactivar un atributo que usa un botón activo. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.CategoryAttributes SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El atributo no existe.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_CategoryActions_SetEnabled · F2/B2.7 · 2026-12-16
   Interruptor de la tabla de botones. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_SetEnabled
    @Id        INT,
    @IsEnabled BIT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.CategoryActions SET IsEnabled = @IsEnabled, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El botón no existe.', 1;
    SELECT @Id;
END
GO

/* ===== Elementos, promociones y paquetes en el admin (F2/B2.7) ===== */

/* catalog.usp_Items_GetAdminPaged · F2/B2.7 · 2026-12-16
   Elementos de una categoría para el admin (activos o no), por nombre.
   @Status: All | Active | Inactive. @Filter: NoImage | OnRequest | Featured | Collection | Promotion (NULL = ninguno).
   @Search: nombre, slug o valor de atributo, sin acentos ni mayúsculas. Cada fila trae TotalCount. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetAdminPaged
    @CategoryId INT,
    @Search     NVARCHAR(100) = NULL,
    @Status     NVARCHAR(10) = N'All',
    @Filter     NVARCHAR(12) = NULL,
    @Page       INT = 1,
    @PageSize   INT = 25
AS
BEGIN
    SET NOCOUNT ON;
    IF @Page < 1 OR @PageSize NOT BETWEEN 1 AND 100 OR @Status NOT IN (N'All', N'Active', N'Inactive')
       OR (@Filter IS NOT NULL AND @Filter NOT IN (N'NoImage', N'OnRequest', N'Featured', N'Collection', N'Promotion'))
        THROW 50002, N'Parámetros de la lista no válidos.', 1;

    DECLARE @Pattern NVARCHAR(210) = NULL;
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    IF @Search IS NOT NULL
        SET @Pattern = N'%' + REPLACE(REPLACE(REPLACE(@Search, N'[', N'[[]'), N'%', N'[%]'), N'_', N'[_]') + N'%';
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();

    SELECT i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest, i.DeliveryType,
           i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt, ISNULL(i.UpdatedAt, i.CreatedAt) AS UpdatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt,
           COUNT(*) OVER () AS TotalCount
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    WHERE i.CategoryId = @CategoryId
      AND (@Status = N'All' OR i.IsActive = CASE @Status WHEN N'Active' THEN 1 ELSE 0 END)
      AND (@Filter IS NULL
           OR (@Filter = N'NoImage' AND i.ImagePath IS NULL)
           OR (@Filter = N'OnRequest' AND i.IsPriceOnRequest = 1)
           OR (@Filter = N'Featured' AND i.IsFeatured = 1)
           OR (@Filter = N'Collection' AND i.IsCollection = 1)
           OR (@Filter = N'Promotion' AND pr.PromotionId IS NOT NULL))
      AND (@Pattern IS NULL
           OR i.Name COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI
           OR i.Slug LIKE @Pattern
           OR EXISTS (SELECT 1 FROM catalog.ItemAttributeValues v
                      WHERE v.ItemId = i.Id
                        AND v.Value COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI))
    ORDER BY i.Name, i.Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;
END
GO

/* catalog.usp_Items_GetById · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Un elemento por Id, activo o no (administración), con su versión de fila. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt, i.RowVer
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE i.Id = @Id;
END
GO

/* catalog.usp_Items_GetPickList · F2/B2.7 · 2026-12-16
   Todos los elementos de una categoría con su precio, para los selectores de promociones y paquetes. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPickList
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Name, Slug, ImagePath, Price, IsPriceOnRequest, IsActive
    FROM catalog.Items
    WHERE CategoryId = @CategoryId
    ORDER BY Name, Id;
END
GO

/* catalog.usp_ItemAttributeValues_GetSuggestions · F2/B2.7 · 2026-12-16
   Valores ya usados en los atributos de una categoría (los 200 más usados por atributo), para autocompletar. */
CREATE OR ALTER PROCEDURE catalog.usp_ItemAttributeValues_GetSuggestions
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AttributeId, Value, ItemCount
    FROM (SELECT v.AttributeId, v.Value, COUNT(*) AS ItemCount,
                 ROW_NUMBER() OVER (PARTITION BY v.AttributeId ORDER BY COUNT(*) DESC, v.Value) AS Rn
          FROM catalog.ItemAttributeValues v
          JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
          WHERE a.CategoryId = @CategoryId
          GROUP BY v.AttributeId, v.Value) s
    WHERE Rn <= 200
    ORDER BY AttributeId, Value;
END
GO

/* catalog.usp_Items_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea o actualiza un elemento con sus valores de atributo (JSON [{"key":"genre","values":["Drama"]}]).
   Slug repetido → 50004; @RowVersion distinta (otro guardó antes) → 50004; no existe → 50001. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_Save
    @Id               INT = NULL,
    @CategoryId       INT,
    @Name             NVARCHAR(200),
    @Slug             NVARCHAR(200),
    @ShortDescription NVARCHAR(300) = NULL,
    @Description      NVARCHAR(4000) = NULL,
    @Price            DECIMAL(10,2) = NULL,
    @IsPriceOnRequest BIT = 0,
    @DeliveryType     NVARCHAR(10),
    @IsCollection     BIT = 0,
    @IsFeatured       BIT = 0,
    @IsActive         BIT = 1,
    @AttributeValues  NVARCHAR(MAX) = NULL,
    @RowVersion       BINARY(8) = NULL,
    @UserId           INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@Name)), N'') IS NULL THROW 50002, N'El nombre es obligatorio.', 1;
    IF (@IsPriceOnRequest = 0 AND @Price IS NULL) OR (@IsPriceOnRequest = 1 AND @Price IS NOT NULL)
        THROW 50002, N'Indica un precio o marca «Consultar precio».', 1;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF EXISTS (SELECT 1 FROM catalog.Items WHERE CategoryId = @CategoryId AND Slug = @Slug AND Id <> ISNULL(@Id, 0))
        THROW 50004, N'Ya existe un elemento con ese slug en la categoría.', 1;
    IF @AttributeValues IS NOT NULL AND ISJSON(@AttributeValues) = 0 THROW 50002, N'Atributos no válidos.', 1;

    DECLARE @Values TABLE (AttributeId INT NULL, [Key] NVARCHAR(50), Value NVARCHAR(200), SortOrder INT);
    INSERT INTO @Values (AttributeId, [Key], Value, SortOrder)
    SELECT a.Id, f.[key], LTRIM(RTRIM(j.value)), CAST(j.[key] AS INT)
    FROM OPENJSON(@AttributeValues) WITH ([key] NVARCHAR(50) '$.key', [values] NVARCHAR(MAX) '$.values' AS JSON) f
    CROSS APPLY OPENJSON(f.[values]) j
    LEFT JOIN catalog.CategoryAttributes a ON a.CategoryId = @CategoryId AND a.[Key] = f.[key]
    WHERE NULLIF(LTRIM(RTRIM(j.value)), N'') IS NOT NULL;

    IF EXISTS (SELECT 1 FROM @Values WHERE AttributeId IS NULL)
        THROW 50002, N'Hay atributos que no pertenecen a la categoría.', 1;
    IF EXISTS (SELECT 1 FROM @Values v JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
               WHERE a.IsMultiValue = 0 GROUP BY v.AttributeId HAVING COUNT(*) > 1)
        THROW 50002, N'Un atributo de un solo valor recibió varios.', 1;

    BEGIN TRANSACTION;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Items (CategoryId, Name, Slug, ShortDescription, Description, Price, IsPriceOnRequest, DeliveryType,
                                   IsCollection, IsFeatured, IsActive, CreatedBy)
        VALUES (@CategoryId, @Name, @Slug, @ShortDescription, @Description, @Price, @IsPriceOnRequest, @DeliveryType,
                @IsCollection, @IsFeatured, @IsActive, @UserId);
        SET @Id = CAST(SCOPE_IDENTITY() AS INT);
    END
    ELSE
    BEGIN
        UPDATE catalog.Items
        SET Name = @Name, Slug = @Slug, ShortDescription = @ShortDescription, Description = @Description, Price = @Price,
            IsPriceOnRequest = @IsPriceOnRequest, DeliveryType = @DeliveryType, IsCollection = @IsCollection,
            IsFeatured = @IsFeatured, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id AND CategoryId = @CategoryId AND (@RowVersion IS NULL OR RowVer = @RowVersion);
        IF @@ROWCOUNT = 0
        BEGIN
            IF EXISTS (SELECT 1 FROM catalog.Items WHERE Id = @Id AND CategoryId = @CategoryId)
                THROW 50004, N'Otra persona guardó cambios en este elemento mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
            THROW 50001, N'El elemento no existe en esa categoría.', 1;
        END

        DELETE FROM catalog.ItemAttributeValues WHERE ItemId = @Id;
    END

    INSERT INTO catalog.ItemAttributeValues (ItemId, AttributeId, Value, SortOrder)
    SELECT DISTINCT @Id, AttributeId, Value, MIN(SortOrder) OVER (PARTITION BY AttributeId, Value)
    FROM @Values;

    COMMIT TRANSACTION;
    SELECT @Id;
END
GO

/* catalog.usp_Promotions_GetAdminByCategory · F2/B2.7 · 2026-12-16
   Todas las promociones de una categoría (vigentes, programadas, vencidas o inactivas), las más nuevas primero.
   ItemCount y MaxPercent: elementos activos con precio que rebajaría (sin mirar fechas). */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetAdminByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.Id, p.CategoryId, p.Name, p.Description, p.DiscountType, p.DiscountValue, p.Scope, p.StartsAt, p.EndsAt, p.ThemeKey,
           p.IsActive, ISNULL(s.ItemCount, 0) AS ItemCount, ISNULL(s.MaxPercent, 0) AS MaxPercent, p.RowVer
    FROM catalog.Promotions p
    OUTER APPLY (SELECT COUNT(*) AS ItemCount,
                        MAX(CAST(ROUND((i.Price - x.PromoPrice) * 100 / i.Price, 0) AS INT)) AS MaxPercent
                 FROM catalog.Items i
                 CROSS APPLY catalog.tvf_PromotionPrice(p.DiscountType, p.DiscountValue, i.Price) x
                 WHERE i.CategoryId = p.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price > 0
                   AND x.PromoPrice < i.Price
                   AND (p.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id AND pi.ItemId = i.Id))) s
    WHERE p.CategoryId = @CategoryId
    ORDER BY p.Id DESC;
END
GO

/* catalog.usp_Promotions_GetById · F2/B2.7 · 2026-12-16
   Una promoción con sus elementos (ItemIdList: "1,2,3") y su versión de fila. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.Id, p.CategoryId, p.Name, p.Description, p.DiscountType, p.DiscountValue, p.Scope, p.StartsAt, p.EndsAt, p.ThemeKey,
           p.IsActive, p.RowVer,
           (SELECT STRING_AGG(CAST(pi.ItemId AS NVARCHAR(MAX)), N',') FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id) AS ItemIdList
    FROM catalog.Promotions p
    WHERE p.Id = @Id;
END
GO

/* catalog.usp_Promotions_Save · F2/B2.6 · actualizado F2/B2.7 · 2026-12-16
   Crea (@Id NULL) o actualiza una promoción. @ItemIds: JSON [1,2] con Scope = Items (elementos con precio de la categoría).
   No existe → 50001; datos no válidos → 50002; @RowVersion distinta → 50004. Devuelve el Id. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_Save
    @Id            INT = NULL,
    @CategoryId    INT,
    @Name          NVARCHAR(120),
    @Description   NVARCHAR(300) = NULL,
    @DiscountType  NVARCHAR(10),
    @DiscountValue DECIMAL(10,2),
    @Scope         NVARCHAR(10),
    @StartsAt      DATETIME2(0) = NULL,
    @EndsAt        DATETIME2(0) = NULL,
    @ThemeKey      NVARCHAR(50) = NULL,
    @IsActive      BIT = 1,
    @ItemIds       NVARCHAR(MAX) = NULL,
    @RowVersion    BINARY(8) = NULL,
    @UserId        INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF @Id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Promotions WHERE Id = @Id AND CategoryId = @CategoryId)
        THROW 50001, N'La promoción no existe.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Name, N'')))) = 0 THROW 50002, N'La promoción necesita un nombre.', 1;
    IF @DiscountType NOT IN (N'Percent', N'FixedPrice') OR @Scope NOT IN (N'Category', N'Items')
       OR @DiscountValue IS NULL OR @DiscountValue <= 0 OR (@DiscountType = N'Percent' AND @DiscountValue >= 100)
        THROW 50002, N'Descuento o alcance no válido.', 1;
    IF @StartsAt IS NOT NULL AND @EndsAt IS NOT NULL AND @EndsAt <= @StartsAt THROW 50002, N'La vigencia termina antes de empezar.', 1;

    DECLARE @Items TABLE (ItemId INT NOT NULL PRIMARY KEY);
    IF @Scope = N'Items'
    BEGIN
        IF @ItemIds IS NULL OR ISJSON(@ItemIds) = 0 THROW 50002, N'Elige los elementos de la promoción.', 1;
        INSERT INTO @Items (ItemId) SELECT DISTINCT TRY_CAST(value AS INT) FROM OPENJSON(@ItemIds) WHERE TRY_CAST(value AS INT) IS NOT NULL;
        IF NOT EXISTS (SELECT 1 FROM @Items) THROW 50002, N'Elige los elementos de la promoción.', 1;
        IF EXISTS (SELECT 1 FROM @Items s LEFT JOIN catalog.Items i ON i.Id = s.ItemId AND i.CategoryId = @CategoryId AND i.IsPriceOnRequest = 0
                   WHERE i.Id IS NULL)
            THROW 50002, N'Algún elemento no es de la categoría o no tiene precio.', 1;
    END

    BEGIN TRANSACTION;
    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope, StartsAt, EndsAt, ThemeKey, IsActive, CreatedBy)
        VALUES (@CategoryId, LTRIM(RTRIM(@Name)), @Description, @DiscountType, @DiscountValue, @Scope, @StartsAt, @EndsAt, @ThemeKey, @IsActive, @UserId);
        SET @Id = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE catalog.Promotions
        SET Name = LTRIM(RTRIM(@Name)), Description = @Description, DiscountType = @DiscountType, DiscountValue = @DiscountValue,
            Scope = @Scope, StartsAt = @StartsAt, EndsAt = @EndsAt, ThemeKey = @ThemeKey, IsActive = @IsActive,
            UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id AND (@RowVersion IS NULL OR RowVer = @RowVersion);
        IF @@ROWCOUNT = 0
            THROW 50004, N'Otra persona guardó cambios en esta promoción mientras la editabas. Actualiza la página e intenta de nuevo.', 1;
    END

    DELETE FROM catalog.PromotionItems WHERE PromotionId = @Id;
    INSERT INTO catalog.PromotionItems (PromotionId, ItemId) SELECT @Id, ItemId FROM @Items;
    COMMIT TRANSACTION;

    SELECT @Id AS Id;
END
GO

/* catalog.usp_Promotions_SetActive · F2/B2.7 · 2026-12-16
   Activa o desactiva una promoción (nunca se borra, decisión 2A). */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Promotions SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La promoción no existe.', 1;
    SELECT 1;
END
GO

/* catalog.usp_Bundles_GetAdminByCategory · F2/B2.7 · 2026-12-16
   Todos los paquetes de una categoría en su orden, con elementos elegibles y la suma normal de los N más caros (sin mirar fechas). */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_GetAdminByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT b.Id, b.CategoryId, b.Name, b.Slug, b.Description, b.ItemCount, b.Price, b.Scope, b.StartsAt, b.EndsAt, b.SortOrder,
           b.IsActive, e.EligibleCount, ISNULL(m.MaxNormalTotal, 0) AS MaxNormalTotal, b.RowVer
    FROM catalog.Bundles b
    CROSS APPLY (SELECT COUNT(*) AS EligibleCount
                 FROM catalog.Items i
                 WHERE i.CategoryId = b.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0
                   AND (b.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = i.Id))) e
    CROSS APPLY (SELECT SUM(t.Price) AS MaxNormalTotal
                 FROM (SELECT TOP (b.ItemCount) i.Price
                       FROM catalog.Items i
                       WHERE i.CategoryId = b.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0
                         AND (b.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = i.Id))
                       ORDER BY i.Price DESC) t) m
    WHERE b.CategoryId = @CategoryId
    ORDER BY b.SortOrder, b.Id;
END
GO

/* catalog.usp_Bundles_GetById · F2/B2.7 · 2026-12-16
   Un paquete con sus elementos (ItemIdList: "1,2,3") y su versión de fila. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT b.Id, b.CategoryId, b.Name, b.Slug, b.Description, b.ItemCount, b.Price, b.Scope, b.StartsAt, b.EndsAt, b.SortOrder,
           b.IsActive, b.RowVer,
           (SELECT STRING_AGG(CAST(bi.ItemId AS NVARCHAR(MAX)), N',') FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id) AS ItemIdList
    FROM catalog.Bundles b
    WHERE b.Id = @Id;
END
GO

/* catalog.usp_Bundles_Save · F2/B2.6 · actualizado F2/B2.7 · 2026-12-16
   Crea (@Id NULL) o actualiza un paquete. @ItemIds: JSON [1,2] con Scope = Items (al menos N elementos con precio).
   @SortOrder NULL: al final al crear, sin cambio al actualizar.
   No existe → 50001; datos no válidos → 50002; slug repetido o @RowVersion distinta → 50004. Devuelve el Id. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_Save
    @Id          INT = NULL,
    @CategoryId  INT,
    @Name        NVARCHAR(120),
    @Slug        NVARCHAR(100),
    @Description NVARCHAR(300) = NULL,
    @ItemCount   INT,
    @Price       DECIMAL(10,2),
    @Scope       NVARCHAR(10),
    @StartsAt    DATETIME2(0) = NULL,
    @EndsAt      DATETIME2(0) = NULL,
    @SortOrder   INT = NULL,
    @IsActive    BIT = 1,
    @ItemIds     NVARCHAR(MAX) = NULL,
    @RowVersion  BINARY(8) = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF @Id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Bundles WHERE Id = @Id AND CategoryId = @CategoryId)
        THROW 50001, N'El paquete no existe.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Name, N'')))) = 0 OR @Slug IS NULL OR LEN(@Slug) = 0 OR @Slug LIKE N'%[^a-z0-9-]%'
        THROW 50002, N'Nombre o slug no válido.', 1;
    IF @ItemCount IS NULL OR @ItemCount NOT BETWEEN 2 AND 20 OR @Price IS NULL OR @Price <= 0 OR @Scope NOT IN (N'Category', N'Items')
        THROW 50002, N'Cantidad, precio o alcance no válido.', 1;
    IF @StartsAt IS NOT NULL AND @EndsAt IS NOT NULL AND @EndsAt <= @StartsAt THROW 50002, N'La vigencia termina antes de empezar.', 1;
    IF EXISTS (SELECT 1 FROM catalog.Bundles WHERE CategoryId = @CategoryId AND Slug = @Slug AND (@Id IS NULL OR Id <> @Id))
        THROW 50004, N'Ya existe un paquete con ese slug en la categoría.', 1;

    DECLARE @Items TABLE (ItemId INT NOT NULL PRIMARY KEY);
    IF @Scope = N'Items'
    BEGIN
        IF @ItemIds IS NULL OR ISJSON(@ItemIds) = 0 THROW 50002, N'Elige los elementos del paquete.', 1;
        INSERT INTO @Items (ItemId) SELECT DISTINCT TRY_CAST(value AS INT) FROM OPENJSON(@ItemIds) WHERE TRY_CAST(value AS INT) IS NOT NULL;
        IF (SELECT COUNT(*) FROM @Items) < @ItemCount THROW 50002, N'El paquete necesita al menos tantos elementos como los que se eligen.', 1;
        IF EXISTS (SELECT 1 FROM @Items s LEFT JOIN catalog.Items i ON i.Id = s.ItemId AND i.CategoryId = @CategoryId AND i.IsPriceOnRequest = 0
                   WHERE i.Id IS NULL)
            THROW 50002, N'Algún elemento no es de la categoría o no tiene precio.', 1;
    END

    BEGIN TRANSACTION;
    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Bundles (CategoryId, Name, Slug, Description, ItemCount, Price, Scope, StartsAt, EndsAt, SortOrder, IsActive, CreatedBy)
        VALUES (@CategoryId, LTRIM(RTRIM(@Name)), @Slug, @Description, @ItemCount, @Price, @Scope, @StartsAt, @EndsAt,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.Bundles WHERE CategoryId = @CategoryId)),
                @IsActive, @UserId);
        SET @Id = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE catalog.Bundles
        SET Name = LTRIM(RTRIM(@Name)), Slug = @Slug, Description = @Description, ItemCount = @ItemCount, Price = @Price, Scope = @Scope,
            StartsAt = @StartsAt, EndsAt = @EndsAt, SortOrder = ISNULL(@SortOrder, SortOrder), IsActive = @IsActive,
            UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id AND (@RowVersion IS NULL OR RowVer = @RowVersion);
        IF @@ROWCOUNT = 0
            THROW 50004, N'Otra persona guardó cambios en este paquete mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
    END

    DELETE FROM catalog.BundleItems WHERE BundleId = @Id;
    INSERT INTO catalog.BundleItems (BundleId, ItemId) SELECT @Id, ItemId FROM @Items;
    COMMIT TRANSACTION;

    SELECT @Id AS Id;
END
GO

/* catalog.usp_Bundles_SetActive · F2/B2.7 · 2026-12-16
   Activa o desactiva un paquete (nunca se borra, decisión 2A). */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Bundles SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El paquete no existe.', 1;
    SELECT 1;
END
GO

/* catalog.usp_Bundles_Move · F2/B2.7 · 2026-12-16
   Sube (@Direction -1) o baja (+1) un paquete dentro de su categoría. Normaliza el orden a 10, 20, 30…
   Devuelve 1 si se movió, 0 si ya estaba en el extremo. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @CategoryId INT = (SELECT CategoryId FROM catalog.Bundles WHERE Id = @Id);
    IF @CategoryId IS NULL THROW 50001, N'El paquete no existe.', 1;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;

    BEGIN TRANSACTION;
    DECLARE @Order TABLE (Id INT PRIMARY KEY, Pos INT NOT NULL);
    INSERT INTO @Order (Id, Pos)
    SELECT Id, ROW_NUMBER() OVER (ORDER BY SortOrder, Id) FROM catalog.Bundles WITH (UPDLOCK, HOLDLOCK) WHERE CategoryId = @CategoryId;

    DECLARE @Pos INT = (SELECT Pos FROM @Order WHERE Id = @Id);
    DECLARE @Other INT = (SELECT Id FROM @Order WHERE Pos = @Pos + @Direction);
    IF @Other IS NOT NULL
        UPDATE @Order SET Pos = CASE WHEN Id = @Id THEN @Pos + @Direction ELSE @Pos END WHERE Id IN (@Id, @Other);

    UPDATE b SET SortOrder = o.Pos * 10, UpdatedAt = CASE WHEN b.Id IN (@Id, @Other) THEN SYSUTCDATETIME() ELSE b.UpdatedAt END,
                 UpdatedBy = CASE WHEN b.Id IN (@Id, @Other) THEN @UserId ELSE b.UpdatedBy END
    FROM catalog.Bundles b JOIN @Order o ON o.Id = b.Id
    WHERE b.SortOrder <> o.Pos * 10 OR b.Id IN (@Id, @Other);
    COMMIT TRANSACTION;

    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO


/* catalog.usp_Catalog_DeleteDev · F2/B2.1 · 2026-12-15 · actualizado F3/B3.1 · 2026-12-16
   Borra físicamente una categoría de prueba (dev-) con todo lo suyo, incluidos los pedidos y carritos que la usan.
   Cualquier otra → 50005. */
CREATE OR ALTER PROCEDURE catalog.usp_Catalog_DeleteDev
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId AND Slug LIKE N'dev-%')
        THROW 50005, N'Solo se pueden borrar categorías de prueba (dev-).', 1;

    BEGIN TRANSACTION;
    -- Pedidos y carritos con elementos o paquetes de esta categoría (solo existen en pruebas).
    DECLARE @Orders TABLE (Id INT PRIMARY KEY);
    INSERT INTO @Orders (Id)
    SELECT DISTINCT oi.OrderId FROM sales.OrderItems oi
    LEFT JOIN catalog.Items i ON i.Id = oi.ItemId
    LEFT JOIN catalog.Bundles b ON b.Id = oi.BundleId
    WHERE i.CategoryId = @CategoryId OR b.CategoryId = @CategoryId;
    DELETE d FROM sales.Deliveries d JOIN sales.OrderItems oi ON oi.Id = d.OrderItemId WHERE oi.OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.PaymentReceipts WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.Payments WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.OrderStatusHistory WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.OrderItems WHERE OrderId IN (SELECT Id FROM @Orders) AND ParentOrderItemId IS NOT NULL;
    DELETE FROM sales.OrderItems WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.Orders WHERE Id IN (SELECT Id FROM @Orders);
    DELETE c FROM sales.CartItemComponents c JOIN catalog.Items i ON i.Id = c.ItemId WHERE i.CategoryId = @CategoryId;
    DELETE ci FROM sales.CartItems ci LEFT JOIN catalog.Items i ON i.Id = ci.ItemId LEFT JOIN catalog.Bundles b ON b.Id = ci.BundleId
    WHERE i.CategoryId = @CategoryId OR b.CategoryId = @CategoryId;

    DELETE pi FROM catalog.PromotionItems pi JOIN catalog.Promotions p ON p.Id = pi.PromotionId WHERE p.CategoryId = @CategoryId;
    DELETE FROM catalog.Promotions WHERE CategoryId = @CategoryId;
    DELETE bi FROM catalog.BundleItems bi JOIN catalog.Bundles b ON b.Id = bi.BundleId WHERE b.CategoryId = @CategoryId;
    DELETE FROM catalog.Bundles WHERE CategoryId = @CategoryId;
    DELETE v FROM catalog.ItemAttributeValues v JOIN catalog.Items i ON i.Id = v.ItemId WHERE i.CategoryId = @CategoryId;
    DELETE FROM catalog.Items WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.CategoryActions WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.Categories WHERE Id = @CategoryId;
    COMMIT TRANSACTION;
END
GO


/* ===== dbo: configuración del sitio (F2/B2.2) ===== */

/* dbo.usp_SiteSettings_GetAll · F2/B2.2 · 2026-12-15
   Todos los ajustes (el servicio los cachea). */
CREATE OR ALTER PROCEDURE dbo.usp_SiteSettings_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT [Key], Value, DataType, GroupName, Label, Description, SortOrder, UpdatedAt
    FROM dbo.SiteSettings
    ORDER BY GroupName, SortOrder, [Key];
END
GO

/* dbo.usp_SiteSettings_SetValue · F2/B2.2 · 2026-12-15
   Cambia el valor de un ajuste existente validando su tipo. No existe → 50001; tipo inválido → 50002. */
CREATE OR ALTER PROCEDURE dbo.usp_SiteSettings_SetValue
    @Key    NVARCHAR(100),
    @Value  NVARCHAR(4000) = NULL,
    @UserId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Type NVARCHAR(10) = (SELECT DataType FROM dbo.SiteSettings WHERE [Key] = @Key);
    IF @Type IS NULL THROW 50001, N'El ajuste no existe.', 1;
    IF @Value IS NOT NULL AND (
           (@Type = N'Int'  AND TRY_CAST(@Value AS INT) IS NULL)
        OR (@Type = N'Bool' AND @Value NOT IN (N'0', N'1', N'true', N'false'))
        OR (@Type = N'Json' AND ISJSON(@Value) = 0))
        THROW 50002, N'El valor no corresponde al tipo del ajuste.', 1;

    UPDATE dbo.SiteSettings SET Value = @Value, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE [Key] = @Key;
END
GO



/* ===== sales: modelo de ventas (F3/B3.1) ===== */

/* sales.usp_OrderStatuses_GetAll · F3/B3.1 · 2026-12-16
   Estados con su nombre y transiciones permitidas (dos resultados). */
CREATE OR ALTER PROCEDURE sales.usp_OrderStatuses_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Code, Name, SortOrder, IsFinal FROM sales.OrderStatuses ORDER BY SortOrder;
    SELECT FromStatus, ToStatus, Permission, AllowSystem, RequiresComment, ActionLabel
    FROM sales.OrderStatusTransitions ORDER BY FromStatus, ToStatus;
END
GO

/* sales.usp_Orders_Create · F3/B3.1 · 2026-12-16
   Crea un pedido «Pendiente de pago» con precios calculados aquí, nunca los del navegador.
   @Lines: JSON [{"itemId":1},{"bundleId":3,"itemIds":[4,5,6]}]. Un elemento no puede repetirse (ni dentro de paquetes).
   Elementos: activos, con precio (5A); precio vigente con la mejor promoción. Paquetes: vigentes, N elementos elegibles (4A).
   Código repetido → 50004 (la app genera otro); datos no válidos → 50002. Devuelve Id, Code, Subtotal y Total. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_Create
    @Code            NVARCHAR(12),
    @AccessTokenHash BINARY(32),
    @UserId          INT = NULL,
    @CustomerName    NVARCHAR(120),
    @Phone           NVARCHAR(16),
    @Email           NVARCHAR(256) = NULL,
    @Notes           NVARCHAR(500) = NULL,
    @Lines           NVARCHAR(MAX),
    @PaymentMethod   NVARCHAR(10) = N'Transfer',
    @Channel         NVARCHAR(10) = N'Web'
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @CustomerName = NULLIF(LTRIM(RTRIM(@CustomerName)), N'');
    SET @Email = NULLIF(LTRIM(RTRIM(@Email)), N'');
    SET @Notes = NULLIF(LTRIM(RTRIM(@Notes)), N'');
    IF @CustomerName IS NULL THROW 50002, N'Escribe tu nombre.', 1;
    IF @Phone IS NULL OR @Phone NOT LIKE N'+[1-9]%' OR LEN(@Phone) NOT BETWEEN 9 AND 16 OR @Phone LIKE N'+%[^0-9]%'
        THROW 50002, N'El teléfono no es válido.', 1;
    IF @Code IS NULL OR @Code NOT LIKE N'AV-[0-9][0-9][0-9][0-9]-____' THROW 50002, N'Código de pedido no válido.', 1;
    IF @AccessTokenHash IS NULL OR DATALENGTH(@AccessTokenHash) <> 32 THROW 50002, N'Token no válido.', 1;
    IF @PaymentMethod NOT IN (N'Transfer', N'Gateway') OR @Channel NOT IN (N'Web', N'Telegram', N'WhatsApp')
        THROW 50002, N'Método de pago o canal no válido.', 1;
    IF @Lines IS NULL OR ISJSON(@Lines) = 0 THROW 50002, N'El pedido no tiene líneas válidas.', 1;
    IF @UserId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM auth.Users WHERE Id = @UserId) THROW 50001, N'El usuario no existe.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();

    -- Líneas pedidas: Line = posición; ItemId (suelto) o BundleId con sus componentes.
    DECLARE @Requested TABLE (Line INT NOT NULL PRIMARY KEY, ItemId INT NULL, BundleId INT NULL, Components NVARCHAR(MAX) NULL);
    INSERT INTO @Requested (Line, ItemId, BundleId, Components)
    SELECT CAST([key] AS INT) + 1, TRY_CAST(JSON_VALUE(value, N'$.itemId') AS INT), TRY_CAST(JSON_VALUE(value, N'$.bundleId') AS INT),
           JSON_QUERY(value, N'$.itemIds')
    FROM OPENJSON(@Lines);
    IF NOT EXISTS (SELECT 1 FROM @Requested) THROW 50002, N'El pedido está vacío.', 1;
    IF EXISTS (SELECT 1 FROM @Requested WHERE (ItemId IS NULL AND BundleId IS NULL) OR (ItemId IS NOT NULL AND BundleId IS NOT NULL)
                                          OR (BundleId IS NOT NULL AND (Components IS NULL OR ISJSON(Components) = 0)))
        THROW 50002, N'El pedido tiene líneas no válidas.', 1;

    -- Todos los elementos (sueltos y de paquetes), cada uno una sola vez.
    DECLARE @All TABLE (Line INT NOT NULL, ItemId INT NULL);
    INSERT INTO @All (Line, ItemId) SELECT Line, ItemId FROM @Requested WHERE ItemId IS NOT NULL;
    INSERT INTO @All (Line, ItemId)
    SELECT r.Line, TRY_CAST(c.value AS INT) FROM @Requested r CROSS APPLY OPENJSON(r.Components) c WHERE r.BundleId IS NOT NULL;
    IF EXISTS (SELECT 1 FROM @All WHERE ItemId IS NULL) THROW 50002, N'El pedido tiene elementos no válidos.', 1;
    IF EXISTS (SELECT ItemId FROM @All GROUP BY ItemId HAVING COUNT(*) > 1) THROW 50002, N'Un elemento aparece más de una vez en el pedido.', 1;

    -- Precios vigentes de cada elemento.
    DECLARE @Priced TABLE (ItemId INT NOT NULL PRIMARY KEY, CategoryId INT NOT NULL, Name NVARCHAR(200) NOT NULL, CategoryName NVARCHAR(100) NOT NULL,
                           Price DECIMAL(10,2) NOT NULL, FinalPrice DECIMAL(10,2) NOT NULL, PromotionId INT NULL, PromotionName NVARCHAR(120) NULL,
                           DeliveryType NVARCHAR(10) NOT NULL);
    INSERT INTO @Priced (ItemId, CategoryId, Name, CategoryName, Price, FinalPrice, PromotionId, PromotionName, DeliveryType)
    SELECT i.Id, i.CategoryId, i.Name, c.Name, i.Price, COALESCE(pr.PromoPrice, i.Price), pr.PromotionId, p.Name, i.DeliveryType
    FROM @All a
    JOIN catalog.Items i ON i.Id = a.ItemId
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    LEFT JOIN catalog.Promotions p ON p.Id = pr.PromotionId
    WHERE i.IsActive = 1 AND c.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL;
    IF (SELECT COUNT(*) FROM @Priced) <> (SELECT COUNT(*) FROM @All)
        THROW 50002, N'Algún elemento ya no está disponible o no tiene precio.', 1;

    -- Paquetes: vigentes, exactamente N componentes, todos elegibles y de su categoría.
    DECLARE @Bundles TABLE (Line INT NOT NULL PRIMARY KEY, BundleId INT NOT NULL, Name NVARCHAR(120) NOT NULL, CategoryName NVARCHAR(100) NOT NULL, Price DECIMAL(10,2) NOT NULL);
    INSERT INTO @Bundles (Line, BundleId, Name, CategoryName, Price)
    SELECT r.Line, b.Id, b.Name, c.Name, b.Price
    FROM @Requested r
    JOIN catalog.Bundles b ON b.Id = r.BundleId
    JOIN catalog.Categories c ON c.Id = b.CategoryId
    WHERE b.IsActive = 1 AND c.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now)
      AND b.ItemCount = (SELECT COUNT(*) FROM @All a WHERE a.Line = r.Line)
      AND NOT EXISTS (SELECT 1 FROM @All a JOIN @Priced x ON x.ItemId = a.ItemId
                      WHERE a.Line = r.Line
                        AND (x.CategoryId <> b.CategoryId
                             OR (b.Scope = N'Items' AND NOT EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = x.ItemId))));
    IF (SELECT COUNT(*) FROM @Bundles) <> (SELECT COUNT(*) FROM @Requested WHERE BundleId IS NOT NULL)
        THROW 50002, N'Algún paquete ya no está vigente o su selección no es válida.', 1;

    -- Totales: los sueltos con su precio vigente; los paquetes con su precio (los componentes cuentan su precio normal en el subtotal).
    DECLARE @Subtotal DECIMAL(10,2) = (SELECT SUM(Price) FROM @Priced);
    DECLARE @Total DECIMAL(10,2) = ISNULL((SELECT SUM(x.FinalPrice) FROM @Requested r JOIN @Priced x ON x.ItemId = r.ItemId), 0)
                                 + ISNULL((SELECT SUM(Price) FROM @Bundles), 0);
    IF @Total <= 0 THROW 50002, N'El total del pedido debe ser mayor que cero.', 1;
    IF EXISTS (SELECT 1 FROM sales.Orders WHERE Code = @Code) THROW 50004, N'El código de pedido ya existe.', 1;

    BEGIN TRANSACTION;
    INSERT INTO sales.Orders (Code, AccessTokenHash, UserId, CustomerName, Phone, Email, Notes, Status, Subtotal, Total,
                              PaymentMethod, Channel, StatusChangedAt, CreatedAt, CreatedBy)
    VALUES (@Code, @AccessTokenHash, @UserId, @CustomerName, @Phone, @Email, @Notes, N'PendingPayment', @Subtotal, @Total,
            @PaymentMethod, @Channel, @Now, @Now, @UserId);
    DECLARE @OrderId INT = SCOPE_IDENTITY();

    -- Elementos sueltos.
    INSERT INTO sales.OrderItems (OrderId, ItemId, Name, CategoryName, NormalPrice, UnitPrice, PromotionId, PromotionName, DeliveryType, SortOrder)
    SELECT @OrderId, x.ItemId, x.Name, x.CategoryName, x.Price, x.FinalPrice, x.PromotionId, x.PromotionName, x.DeliveryType, r.Line * 100
    FROM @Requested r JOIN @Priced x ON x.ItemId = r.ItemId;

    -- Paquetes: la línea padre y sus componentes a $0 (sin promociones: el paquete usa precios normales).
    INSERT INTO sales.OrderItems (OrderId, BundleId, Name, CategoryName, NormalPrice, UnitPrice, SortOrder)
    SELECT @OrderId, b.BundleId, b.Name, b.CategoryName,
           (SELECT SUM(x.Price) FROM @All a JOIN @Priced x ON x.ItemId = a.ItemId WHERE a.Line = b.Line), b.Price, b.Line * 100
    FROM @Bundles b;
    INSERT INTO sales.OrderItems (OrderId, ParentOrderItemId, ItemId, Name, CategoryName, NormalPrice, UnitPrice, DeliveryType, SortOrder)
    SELECT @OrderId, parent.Id, x.ItemId, x.Name, x.CategoryName, x.Price, 0, x.DeliveryType,
           b.Line * 100 + ROW_NUMBER() OVER (PARTITION BY b.Line ORDER BY x.Name, x.ItemId)
    FROM @Bundles b
    JOIN sales.OrderItems parent ON parent.OrderId = @OrderId AND parent.BundleId = b.BundleId AND parent.SortOrder = b.Line * 100
    JOIN @All a ON a.Line = b.Line
    JOIN @Priced x ON x.ItemId = a.ItemId;

    INSERT INTO sales.OrderStatusHistory (OrderId, FromStatus, ToStatus, Source, UserId, CreatedAt)
    VALUES (@OrderId, NULL, N'PendingPayment', @Channel, @UserId, @Now);
    COMMIT TRANSACTION;

    SELECT @OrderId AS Id, @Code AS Code, @Subtotal AS Subtotal, @Total AS Total;
END
GO

/* sales.usp_Orders_GetDetail · F3/B3.1 · actualizado F3/B3.6 · 2026-12-16
   Un pedido con todo lo suyo (cinco resultados: pedido, líneas, línea de tiempo, comprobantes y entregas).
   Por @Id (admin) o por @Code + @AccessTokenHash (ticket del cliente). Si no coincide no devuelve filas: la app responde 404.
   B3.6: las entregas traen el peso del archivo y cuándo se borró por vencimiento. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetDetail
    @Id              INT = NULL,
    @Code            NVARCHAR(12) = NULL,
    @AccessTokenHash BINARY(32) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @OrderId INT =
        CASE WHEN @Id IS NOT NULL THEN (SELECT Id FROM sales.Orders WHERE Id = @Id AND IsDeleted = 0)
             ELSE (SELECT Id FROM sales.Orders WHERE Code = @Code AND AccessTokenHash = @AccessTokenHash AND IsDeleted = 0 AND @AccessTokenHash IS NOT NULL)
        END;

    SELECT o.Id, o.Code, o.UserId, o.CustomerName, o.Phone, o.Email, o.Notes, o.Status, s.Name AS StatusName, s.IsFinal,
           o.Subtotal, o.Discount, o.Total, o.PaymentMethod, o.Channel, o.StatusChangedAt, o.CreatedAt, o.RowVer
    FROM sales.Orders o JOIN sales.OrderStatuses s ON s.Code = o.Status
    WHERE o.Id = @OrderId;

    SELECT Id, ParentOrderItemId, ItemId, BundleId, Name, CategoryName, NormalPrice, UnitPrice, PromotionId, PromotionName, DeliveryType, SortOrder
    FROM sales.OrderItems WHERE OrderId = @OrderId ORDER BY SortOrder, Id;

    SELECT h.Id, h.FromStatus, h.ToStatus, s.Name AS ToStatusName, h.Comment, h.Source, h.UserId, h.CreatedAt
    FROM sales.OrderStatusHistory h JOIN sales.OrderStatuses s ON s.Code = h.ToStatus
    WHERE h.OrderId = @OrderId ORDER BY h.Id;

    SELECT Id, FilePath, OriginalName, ContentType, SizeBytes, Source, Status, ReviewComment, CreatedAt, CreatedBy, ReviewedAt, ReviewedBy
    FROM sales.PaymentReceipts WHERE OrderId = @OrderId ORDER BY Id;

    SELECT d.Id, d.OrderItemId, d.DeliveryType, d.Value, d.IsProtected, d.FileName, d.SizeBytes, d.FileExpiredAt, d.CreatedAt, d.UpdatedAt
    FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId
    WHERE i.OrderId = @OrderId ORDER BY i.SortOrder, d.Id;
END
GO

/* sales.usp_Orders_ChangeStatus · F3/B3.1 · 2026-12-16
   Cambia el estado si la transición existe (si no, 50003). Con @UserId exige el permiso de la transición (50005);
   sin usuario solo las marcadas AllowSystem. Motivo obligatorio donde se pide (50002). @RowVersion vieja → 50004.
   Reglas extra: «Enviada» exige una entrega en cada elemento; confirmar o rechazar resuelve los comprobantes pendientes;
   la primera confirmación suma 1 a OrderCount de cada elemento (cancelar después lo resta). Devuelve el estado nuevo. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_ChangeStatus
    @OrderId    INT,
    @ToStatus   NVARCHAR(20),
    @Comment    NVARCHAR(500) = NULL,
    @UserId     INT = NULL,
    @Source     NVARCHAR(10) = N'Admin',
    @RowVersion BINARY(8) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @Comment = NULLIF(LTRIM(RTRIM(@Comment)), N'');
    IF @Source NOT IN (N'Web', N'Admin', N'Telegram', N'WhatsApp', N'Gateway', N'System') THROW 50002, N'Origen no válido.', 1;
    IF @ToStatus = N'ReceiptReceived' THROW 50003, N'Este estado se alcanza registrando un comprobante.', 1;

    BEGIN TRANSACTION;
    DECLARE @From NVARCHAR(20), @Version BINARY(8);
    SELECT @From = Status, @Version = RowVer FROM sales.Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = @OrderId AND IsDeleted = 0;
    IF @From IS NULL THROW 50001, N'El pedido no existe.', 1;
    IF @RowVersion IS NOT NULL AND @RowVersion <> @Version
        THROW 50004, N'Otra persona cambió este pedido mientras lo veías. Actualiza la página e intenta de nuevo.', 1;

    DECLARE @Permission NVARCHAR(50), @AllowSystem BIT, @RequiresComment BIT;
    SELECT @Permission = Permission, @AllowSystem = AllowSystem, @RequiresComment = RequiresComment
    FROM sales.OrderStatusTransitions WHERE FromStatus = @From AND ToStatus = @ToStatus;
    IF @Permission IS NULL
    BEGIN
        DECLARE @Message NVARCHAR(300) = CONCAT(N'No se puede pasar de «', (SELECT Name FROM sales.OrderStatuses WHERE Code = @From),
            N'» a «', ISNULL((SELECT Name FROM sales.OrderStatuses WHERE Code = @ToStatus), @ToStatus), N'».');
        THROW 50003, @Message, 1;
    END
    IF @UserId IS NULL AND @AllowSystem = 0 THROW 50005, N'Esta acción la hace una persona del equipo.', 1;
    IF @UserId IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM auth.UserRoles ur
        JOIN auth.RolePermissions rp ON rp.RoleId = ur.RoleId
        JOIN auth.Permissions p ON p.Id = rp.PermissionId
        WHERE ur.UserId = @UserId AND p.Code = @Permission)
        THROW 50005, N'No tienes permiso para esta acción.', 1;
    IF @RequiresComment = 1 AND @Comment IS NULL THROW 50002, N'Escribe el motivo.', 1;
    IF @ToStatus = N'Sent' AND EXISTS (
        SELECT 1 FROM sales.OrderItems i
        WHERE i.OrderId = @OrderId AND i.ItemId IS NOT NULL
          AND NOT EXISTS (SELECT 1 FROM sales.Deliveries d WHERE d.OrderItemId = i.Id))
        THROW 50003, N'Falta registrar la entrega de algún elemento.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @WasConfirmed BIT = CASE WHEN EXISTS (SELECT 1 FROM sales.OrderStatusHistory WHERE OrderId = @OrderId AND ToStatus = N'ToFulfill') THEN 1 ELSE 0 END;

    UPDATE sales.Orders SET Status = @ToStatus, StatusChangedAt = @Now, UpdatedAt = @Now, UpdatedBy = @UserId WHERE Id = @OrderId;
    INSERT INTO sales.OrderStatusHistory (OrderId, FromStatus, ToStatus, Comment, Source, UserId, CreatedAt)
    VALUES (@OrderId, @From, @ToStatus, @Comment, @Source, @UserId, @Now);

    -- Comprobantes pendientes: aceptados al confirmar el pago, rechazados con el motivo.
    IF @ToStatus IN (N'ToFulfill', N'Rejected') AND @From IN (N'PendingPayment', N'ReceiptReceived')
        UPDATE sales.PaymentReceipts
        SET Status = CASE @ToStatus WHEN N'ToFulfill' THEN N'Accepted' ELSE N'Rejected' END,
            ReviewComment = @Comment, ReviewedAt = @Now, ReviewedBy = @UserId
        WHERE OrderId = @OrderId AND Status = N'Pending';

    -- «Más pedidos» (botón Populares): cuenta cada pedido pagado una sola vez.
    IF @ToStatus = N'ToFulfill' AND @WasConfirmed = 0
        UPDATE ci SET OrderCount = ci.OrderCount + 1
        FROM catalog.Items ci WHERE ci.Id IN (SELECT ItemId FROM sales.OrderItems WHERE OrderId = @OrderId AND ItemId IS NOT NULL);
    IF @ToStatus = N'Cancelled' AND @WasConfirmed = 1
        UPDATE ci SET OrderCount = CASE WHEN ci.OrderCount > 0 THEN ci.OrderCount - 1 ELSE 0 END
        FROM catalog.Items ci WHERE ci.Id IN (SELECT ItemId FROM sales.OrderItems WHERE OrderId = @OrderId AND ItemId IS NOT NULL);
    COMMIT TRANSACTION;

    SELECT @ToStatus;
END
GO

/* sales.usp_PaymentReceipts_Add · F3/B3.1 · 2026-12-16
   Registra un comprobante (el archivo ya está guardado) y pasa el pedido a «Comprobante recibido».
   Solo desde «Pendiente de pago» o «Rechazada» (si no, 50003). Admin con Orders.Confirm o un bot (sin usuario). Devuelve el Id. */
CREATE OR ALTER PROCEDURE sales.usp_PaymentReceipts_Add
    @OrderId      INT,
    @FilePath     NVARCHAR(260),
    @OriginalName NVARCHAR(200) = NULL,
    @ContentType  NVARCHAR(100),
    @SizeBytes    INT,
    @Source       NVARCHAR(10) = N'Admin',
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Source NOT IN (N'Admin', N'Telegram', N'WhatsApp') OR NULLIF(@FilePath, N'') IS NULL OR @SizeBytes IS NULL OR @SizeBytes <= 0
        THROW 50002, N'Comprobante no válido.', 1;
    IF @UserId IS NULL AND @Source = N'Admin' THROW 50005, N'Falta el usuario que registra el comprobante.', 1;
    IF @UserId IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM auth.UserRoles ur JOIN auth.RolePermissions rp ON rp.RoleId = ur.RoleId JOIN auth.Permissions p ON p.Id = rp.PermissionId
        WHERE ur.UserId = @UserId AND p.Code = N'Orders.Confirm')
        THROW 50005, N'No tienes permiso para esta acción.', 1;

    BEGIN TRANSACTION;
    DECLARE @From NVARCHAR(20) = (SELECT Status FROM sales.Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = @OrderId AND IsDeleted = 0);
    IF @From IS NULL THROW 50001, N'El pedido no existe.', 1;
    IF NOT EXISTS (SELECT 1 FROM sales.OrderStatusTransitions WHERE FromStatus = @From AND ToStatus = N'ReceiptReceived')
        THROW 50003, N'Este pedido ya no espera comprobante.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    INSERT INTO sales.PaymentReceipts (OrderId, FilePath, OriginalName, ContentType, SizeBytes, Source, CreatedAt, CreatedBy)
    VALUES (@OrderId, @FilePath, @OriginalName, @ContentType, @SizeBytes, @Source, @Now, @UserId);
    DECLARE @ReceiptId INT = SCOPE_IDENTITY();
    UPDATE sales.Orders SET Status = N'ReceiptReceived', StatusChangedAt = @Now, UpdatedAt = @Now, UpdatedBy = @UserId WHERE Id = @OrderId;
    INSERT INTO sales.OrderStatusHistory (OrderId, FromStatus, ToStatus, Source, UserId, CreatedAt)
    VALUES (@OrderId, @From, N'ReceiptReceived', @Source, @UserId, @Now);
    COMMIT TRANSACTION;

    SELECT @ReceiptId;
END
GO

/* sales.usp_Deliveries_Save · F3/B3.1 · actualizado F3/B3.6 · 2026-12-16
   Registra o reemplaza la entrega de una línea (solo con el pedido «Por realizar»). @SizeBytes = peso del archivo subido;
   al guardar se quita la marca de vencido (B3.6: el administrador vuelve a subir un archivo que ya se borró). */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_Save
    @OrderItemId  INT,
    @DeliveryType NVARCHAR(10),
    @Value        NVARCHAR(2000),
    @IsProtected  BIT,
    @FileName     NVARCHAR(200) = NULL,
    @UserId       INT = NULL,
    @SizeBytes    BIGINT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @DeliveryType NOT IN (N'File', N'Key', N'Link') OR NULLIF(LTRIM(RTRIM(@Value)), N'') IS NULL THROW 50002, N'Entrega no válida.', 1;
    IF @DeliveryType = N'Key' AND @IsProtected = 0 THROW 50002, N'Una clave no se guarda sin cifrar.', 1;
    IF @DeliveryType = N'Link' AND @Value NOT LIKE N'https://%' AND @Value NOT LIKE N'http://%' THROW 50002, N'El enlace debe empezar con https://.', 1;
    SET @SizeBytes = CASE WHEN @DeliveryType = N'File' AND @SizeBytes >= 0 THEN @SizeBytes END;

    BEGIN TRANSACTION;
    DECLARE @Status NVARCHAR(20), @IsItem BIT;
    SELECT @Status = o.Status, @IsItem = CASE WHEN i.ItemId IS NULL THEN 0 ELSE 1 END
    FROM sales.OrderItems i JOIN sales.Orders o WITH (UPDLOCK, HOLDLOCK) ON o.Id = i.OrderId
    WHERE i.Id = @OrderItemId AND o.IsDeleted = 0;
    IF @Status IS NULL THROW 50001, N'La línea del pedido no existe.', 1;
    IF @IsItem = 0 THROW 50002, N'Un paquete se entrega elemento por elemento.', 1;
    IF @Status <> N'ToFulfill' THROW 50003, N'Las entregas se registran con el pedido «Por realizar».', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    UPDATE sales.Deliveries
    SET DeliveryType = @DeliveryType, Value = @Value, IsProtected = @IsProtected, FileName = @FileName,
        SizeBytes = @SizeBytes, FileExpiredAt = NULL, UpdatedAt = @Now, UpdatedBy = @UserId
    WHERE OrderItemId = @OrderItemId;
    IF @@ROWCOUNT = 0
        INSERT INTO sales.Deliveries (OrderItemId, DeliveryType, Value, IsProtected, FileName, SizeBytes, CreatedAt, CreatedBy)
        VALUES (@OrderItemId, @DeliveryType, @Value, @IsProtected, @FileName, @SizeBytes, @Now, @UserId);
    UPDATE sales.Orders SET UpdatedAt = @Now, UpdatedBy = @UserId
    WHERE Id = (SELECT OrderId FROM sales.OrderItems WHERE Id = @OrderItemId);
    COMMIT TRANSACTION;

    SELECT Id FROM sales.Deliveries WHERE OrderItemId = @OrderItemId;
END
GO

/* sales.usp_Orders_SetAccessToken · F3/B3.1 · 2026-12-16
   Reemplaza el hash del token del ticket (3A): el enlace anterior deja de funcionar. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_SetAccessToken
    @OrderId         INT,
    @AccessTokenHash BINARY(32),
    @UserId          INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @AccessTokenHash IS NULL OR DATALENGTH(@AccessTokenHash) <> 32 THROW 50002, N'Token no válido.', 1;
    UPDATE sales.Orders SET AccessTokenHash = @AccessTokenHash, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @OrderId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0 THROW 50001, N'El pedido no existe.', 1;
    SELECT 1;
END
GO


/* ===== sales: carrito (F3/B3.2) ===== */

/* sales.tvf_CartOf · F3/B3.2 · 2026-12-16
   El carrito vigente de un usuario o de un invitado (este, solo si tuvo actividad en los últimos 30 días). */
CREATE OR ALTER FUNCTION sales.tvf_CartOf
(
    @AnonymousId UNIQUEIDENTIFIER,
    @UserId      INT,
    @Now         DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT c.Id, c.UpdatedAt
    FROM sales.Carts c
    WHERE (@UserId IS NOT NULL AND c.UserId = @UserId)
       OR (@UserId IS NULL AND @AnonymousId IS NOT NULL AND c.AnonymousId = @AnonymousId AND c.UserId IS NULL
           AND c.UpdatedAt >= DATEADD(DAY, -30, @Now));
GO

/* sales.tvf_CartLines · F3/B3.2 · 2026-12-16
   Líneas de un carrito con precio vigente y disponibilidad, con las reglas de sales.usp_Orders_Create:
   - elemento: activo, de categoría activa, con precio; precio final = mejor promoción vigente;
   - paquete: activo y vigente, de categoría activa, con exactamente N componentes disponibles y elegibles; precio del paquete;
     NormalPrice = suma de los precios normales de sus componentes (así el subtotal coincide con el del pedido). */
CREATE OR ALTER FUNCTION sales.tvf_CartLines
(
    @CartId INT,
    @Now    DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT ci.Id AS CartItemId, ci.ItemId, CAST(NULL AS INT) AS BundleId, i.Name, i.Slug, c.Slug AS CategorySlug, c.Name AS CategoryName,
           i.ImagePath, CAST(NULL AS INT) AS ItemCount, i.Price AS NormalPrice, COALESCE(pr.PromoPrice, i.Price) AS UnitPrice,
           p.Name AS PromotionName, i.DeliveryType,
           CAST(CASE WHEN i.IsActive = 1 AND c.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsAvailable,
           ci.CreatedAt
    FROM sales.CartItems ci
    JOIN catalog.Items i ON i.Id = ci.ItemId
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    LEFT JOIN catalog.Promotions p ON p.Id = pr.PromotionId
    WHERE ci.CartId = @CartId AND ci.ItemId IS NOT NULL
    UNION ALL
    SELECT ci.Id, NULL, b.Id, b.Name, b.Slug, c.Slug, c.Name,
           NULL, b.ItemCount, comp.NormalPrice, b.Price, NULL, NULL,
           CAST(CASE WHEN b.IsActive = 1 AND c.IsActive = 1
                      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now)
                      AND comp.Total = b.ItemCount AND comp.Eligible = b.ItemCount THEN 1 ELSE 0 END AS BIT),
           ci.CreatedAt
    FROM sales.CartItems ci
    JOIN catalog.Bundles b ON b.Id = ci.BundleId
    JOIN catalog.Categories c ON c.Id = b.CategoryId
    CROSS APPLY (
        SELECT COUNT(*) AS Total, SUM(i.Price) AS NormalPrice,
               SUM(CASE WHEN i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL AND i.CategoryId = bb.CategoryId
                         AND (bb.Scope = N'Category' OR bi.ItemId IS NOT NULL)
                        THEN 1 ELSE 0 END) AS Eligible
        FROM sales.CartItemComponents cc
        JOIN catalog.Bundles bb ON bb.Id = ci.BundleId
        JOIN catalog.Items i ON i.Id = cc.ItemId
        LEFT JOIN catalog.BundleItems bi ON bi.BundleId = bb.Id AND bi.ItemId = i.Id
        WHERE cc.CartItemId = ci.Id
    ) comp
    WHERE ci.CartId = @CartId AND ci.BundleId IS NOT NULL;
GO



/* sales.usp_Cart_Ensure · F3/B3.2 · 2026-12-16
   Uso interno: devuelve el carrito vigente o lo crea. Al crear uno de invitado borra hasta 200 carritos de invitado vencidos (1A). */
CREATE OR ALTER PROCEDURE sales.usp_Cart_Ensure
    @AnonymousId UNIQUEIDENTIFIER,
    @UserId      INT,
    @CartId      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @UserId IS NULL AND @AnonymousId IS NULL THROW 50002, N'No se pudo identificar el carrito.', 1;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();

    SELECT @CartId = Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now);
    IF @CartId IS NOT NULL RETURN;

    IF @UserId IS NULL
    BEGIN
        -- El propio carrito vencido (si lo hay) y otros vencidos: sin tareas programadas en el hosting.
        DELETE TOP (200) FROM sales.Carts WHERE UserId IS NULL AND UpdatedAt < DATEADD(DAY, -30, @Now);
        DELETE FROM sales.Carts WHERE AnonymousId = @AnonymousId AND UserId IS NULL;
    END

    BEGIN TRY
        INSERT INTO sales.Carts (AnonymousId, UserId, CreatedAt, UpdatedAt)
        VALUES (CASE WHEN @UserId IS NULL THEN @AnonymousId END, @UserId, @Now, @Now);
        SET @CartId = SCOPE_IDENTITY();
    END TRY
    BEGIN CATCH
        -- Dos peticiones a la vez: la otra lo creó primero.
        IF ERROR_NUMBER() NOT IN (2601, 2627) THROW;
        SELECT @CartId = Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now);
    END CATCH
END
GO

/* sales.usp_Cart_Get · F3/B3.2 · 2026-12-16
   Carrito completo: (1) líneas con precio vigente y disponibilidad, en el orden en que se agregaron;
   (2) componentes de los paquetes con su precio normal. Sin carrito, dos conjuntos vacíos. Marca la actividad una vez al día. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_Get
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now));

    IF @CartId IS NOT NULL
        UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId AND UpdatedAt < DATEADD(DAY, -1, @Now);

    SELECT CartItemId, ItemId, BundleId, Name, Slug, CategorySlug, CategoryName, ImagePath, ItemCount,
           NormalPrice, UnitPrice, PromotionName, DeliveryType, IsAvailable, CreatedAt
    FROM sales.tvf_CartLines(@CartId, @Now)
    ORDER BY CreatedAt, CartItemId;

    SELECT cc.CartItemId, i.Id AS ItemId, i.Name, i.Slug, i.Price,
           CAST(CASE WHEN i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsAvailable
    FROM sales.CartItems ci
    JOIN sales.CartItemComponents cc ON cc.CartItemId = ci.Id
    JOIN catalog.Items i ON i.Id = cc.ItemId
    WHERE ci.CartId = @CartId
    ORDER BY cc.CartItemId, i.Name, i.Id;
END
GO

/* sales.usp_Cart_GetSummary · F3/B3.2 · 2026-12-16
   Para el indicador de la barra y el botón del detalle: (1) líneas (Id, ItemId, BundleId); (2) elementos dentro de paquetes. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_GetSummary
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, SYSUTCDATETIME()));

    SELECT Id AS CartItemId, ItemId, BundleId FROM sales.CartItems WHERE CartId = @CartId ORDER BY CreatedAt, Id;
    SELECT cc.CartItemId, cc.ItemId
    FROM sales.CartItems ci JOIN sales.CartItemComponents cc ON cc.CartItemId = ci.Id
    WHERE ci.CartId = @CartId;
END
GO

/* sales.usp_Cart_AddItem · F3/B3.2 · 2026-12-16
   Agrega un elemento suelto. Si ya estaba, no hace nada (Added = 0). 50001 no disponible; 50002 «Consultar precio» (B3.1 5A)
   o carrito lleno; 50004 si ya está dentro de un paquete del carrito (4A). */
CREATE OR ALTER PROCEDURE sales.usp_Cart_AddItem
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL,
    @ItemId      INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Name NVARCHAR(200), @OnRequest BIT;
    SELECT @Name = i.Name, @OnRequest = i.IsPriceOnRequest
    FROM catalog.Items i JOIN catalog.Categories c ON c.Id = i.CategoryId
    WHERE i.Id = @ItemId AND i.IsActive = 1 AND c.IsActive = 1;
    IF @Name IS NULL THROW 50001, N'Este servicio ya no está disponible.', 1;
    IF @OnRequest = 1 THROW 50002, N'Este servicio no tiene precio fijo: pregúntanos por él.', 1;

    DECLARE @CartId INT;
    EXEC sales.usp_Cart_Ensure @AnonymousId, @UserId, @CartId OUTPUT;

    DECLARE @CartItemId INT = (SELECT Id FROM sales.CartItems WHERE CartId = @CartId AND ItemId = @ItemId);
    IF @CartItemId IS NOT NULL
    BEGIN
        SELECT @CartItemId AS CartItemId, CAST(0 AS BIT) AS Added;
        RETURN;
    END

    DECLARE @Bundle NVARCHAR(120) = (SELECT TOP (1) b.Name FROM sales.CartItems ci
                                     JOIN sales.CartItemComponents cc ON cc.CartItemId = ci.Id
                                     JOIN catalog.Bundles b ON b.Id = ci.BundleId
                                     WHERE ci.CartId = @CartId AND cc.ItemId = @ItemId);
    IF @Bundle IS NOT NULL
    BEGIN
        DECLARE @InBundle NVARCHAR(400) = CONCAT(N'«', @Name, N'» ya está en tu paquete «', @Bundle, N'».');
        THROW 50004, @InBundle, 1;
    END
    IF (SELECT COUNT(*) FROM sales.CartItems WHERE CartId = @CartId) >= 50
        THROW 50002, N'Tu carrito llegó al máximo de 50 servicios.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    INSERT INTO sales.CartItems (CartId, ItemId, CreatedAt) VALUES (@CartId, @ItemId, @Now);
    SET @CartItemId = SCOPE_IDENTITY();
    UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;
    SELECT @CartItemId AS CartItemId, CAST(1 AS BIT) AS Added;
END
GO

/* sales.usp_Cart_AddBundle · F3/B3.2 · 2026-12-16
   Agrega un paquete con su selección (mismas reglas que catalog.usp_Bundles_Quote y además con ahorro) o, con @ReplaceCartItemId,
   cambia la selección de una línea (7A). Los elementos sueltos que el paquete incluye se quitan (4A).
   Devuelve (1) CartItemId; (2) nombres de los elementos sueltos absorbidos.
   50001 paquete no vigente o línea ajena; 50002 selección no válida o carrito lleno; 50004 un elemento ya está en otro paquete. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_AddBundle
    @AnonymousId       UNIQUEIDENTIFIER = NULL,
    @UserId            INT = NULL,
    @CategoryId        INT,
    @BundleSlug        NVARCHAR(100),
    @ItemSlugs         NVARCHAR(MAX),
    @ReplaceCartItemId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @BundleId INT, @Count INT, @Price DECIMAL(10,2), @Scope NVARCHAR(10);
    SELECT @BundleId = b.Id, @Count = b.ItemCount, @Price = b.Price, @Scope = b.Scope
    FROM catalog.Bundles b JOIN catalog.Categories c ON c.Id = b.CategoryId
    WHERE b.CategoryId = @CategoryId AND b.Slug = @BundleSlug AND b.IsActive = 1 AND c.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now);
    IF @BundleId IS NULL THROW 50001, N'Este paquete ya no está disponible.', 1;
    IF @ItemSlugs IS NULL OR ISJSON(@ItemSlugs) = 0 THROW 50002, N'Selección no válida.', 1;

    DECLARE @Selected TABLE (Slug NVARCHAR(200) NOT NULL PRIMARY KEY);
    INSERT INTO @Selected (Slug) SELECT DISTINCT CAST(value AS NVARCHAR(200)) FROM OPENJSON(@ItemSlugs) WHERE type = 1;
    IF (SELECT COUNT(*) FROM OPENJSON(@ItemSlugs)) <> (SELECT COUNT(*) FROM @Selected)
        THROW 50002, N'Hay elementos repetidos o no válidos.', 1;
    IF (SELECT COUNT(*) FROM @Selected) <> @Count
    BEGIN
        DECLARE @Exactly NVARCHAR(200) = CONCAT(N'Este paquete lleva exactamente ', @Count, N' elementos.');
        THROW 50002, @Exactly, 1;
    END

    DECLARE @Items TABLE (Id INT NOT NULL PRIMARY KEY, Name NVARCHAR(200) NOT NULL, Price DECIMAL(10,2) NOT NULL);
    INSERT INTO @Items (Id, Name, Price)
    SELECT i.Id, i.Name, i.Price
    FROM @Selected s
    JOIN catalog.Items i ON i.CategoryId = @CategoryId AND i.Slug = s.Slug
    WHERE i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL
      AND (@Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = @BundleId AND bi.ItemId = i.Id));
    IF (SELECT COUNT(*) FROM @Items) <> @Count THROW 50002, N'Algún elemento no entra en este paquete.', 1;
    IF (SELECT SUM(Price) FROM @Items) <= @Price
        THROW 50002, N'Con esta selección no ahorras: cambia alguno por uno de mayor precio.', 1;

    DECLARE @CartId INT;
    EXEC sales.usp_Cart_Ensure @AnonymousId, @UserId, @CartId OUTPUT;

    IF @ReplaceCartItemId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sales.CartItems WHERE Id = @ReplaceCartItemId AND CartId = @CartId AND BundleId = @BundleId)
        THROW 50001, N'Ese paquete ya no está en tu carrito.', 1;

    DECLARE @Taken NVARCHAR(200) = (SELECT TOP (1) x.Name FROM @Items x
                                    JOIN sales.CartItemComponents cc ON cc.ItemId = x.Id
                                    JOIN sales.CartItems ci ON ci.Id = cc.CartItemId
                                    WHERE ci.CartId = @CartId AND ci.Id <> ISNULL(@ReplaceCartItemId, 0)
                                    ORDER BY x.Name);
    IF @Taken IS NOT NULL
    BEGIN
        DECLARE @TakenMessage NVARCHAR(400) = CONCAT(N'«', @Taken, N'» ya está en otro paquete de tu carrito.');
        THROW 50004, @TakenMessage, 1;
    END

    DECLARE @Absorbed TABLE (Name NVARCHAR(200) NOT NULL);
    DECLARE @Lines INT = (SELECT COUNT(*) FROM sales.CartItems WHERE CartId = @CartId)
                       - (SELECT COUNT(*) FROM sales.CartItems ci JOIN @Items x ON x.Id = ci.ItemId WHERE ci.CartId = @CartId)
                       + CASE WHEN @ReplaceCartItemId IS NULL THEN 1 ELSE 0 END;
    IF @Lines > 50 THROW 50002, N'Tu carrito llegó al máximo de 50 servicios.', 1;

    BEGIN TRANSACTION;
        DELETE ci OUTPUT x.Name INTO @Absorbed (Name)
        FROM sales.CartItems ci JOIN @Items x ON x.Id = ci.ItemId
        WHERE ci.CartId = @CartId;

        DECLARE @CartItemId INT = @ReplaceCartItemId;
        IF @CartItemId IS NULL
        BEGIN
            INSERT INTO sales.CartItems (CartId, BundleId, CreatedAt) VALUES (@CartId, @BundleId, @Now);
            SET @CartItemId = SCOPE_IDENTITY();
        END
        ELSE
            DELETE FROM sales.CartItemComponents WHERE CartItemId = @CartItemId;

        INSERT INTO sales.CartItemComponents (CartItemId, ItemId) SELECT @CartItemId, Id FROM @Items;
        UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;
    COMMIT TRANSACTION;

    SELECT @CartItemId AS CartItemId;
    SELECT Name FROM @Absorbed ORDER BY Name;
END
GO

/* sales.usp_Cart_RemoveLine · F3/B3.2 · 2026-12-16
   Quita una línea (elemento o paquete con sus componentes). 50001 si no está en este carrito. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_RemoveLine
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL,
    @CartItemId  INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now));

    DELETE FROM sales.CartItems WHERE Id = @CartItemId AND CartId = @CartId;
    IF @@ROWCOUNT = 0 THROW 50001, N'Ese servicio ya no está en tu carrito.', 1;
    UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;
END
GO

/* sales.usp_Cart_Merge · F3/B3.2 · 2026-12-16
   Al iniciar sesión (6A): el carrito de invitado se suma al de la cuenta y se borra.
   - Sin carrito de cuenta, el de invitado pasa a la cuenta.
   - Paquetes del invitado: entran si no comparten elementos con los paquetes de la cuenta; absorben los sueltos de la cuenta.
   - Sueltos del invitado: entran si la cuenta no los tiene (sueltos o en un paquete).
   - Si se pasa de 50 líneas, se descartan las más recientes. Devuelve el número de líneas. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_Merge
    @AnonymousId UNIQUEIDENTIFIER,
    @UserId      INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @Guest INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, NULL, @Now));
    DECLARE @Own INT = (SELECT Id FROM sales.tvf_CartOf(NULL, @UserId, @Now));

    IF @Guest IS NOT NULL AND @Own IS NULL
        UPDATE sales.Carts SET UserId = @UserId, AnonymousId = NULL, UpdatedAt = @Now WHERE Id = @Guest;
    ELSE IF @Guest IS NOT NULL
    BEGIN
        BEGIN TRANSACTION;
            UPDATE ci SET CartId = @Own
            FROM sales.CartItems ci
            WHERE ci.CartId = @Guest AND ci.BundleId IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sales.CartItemComponents g
                              JOIN sales.CartItemComponents o ON o.ItemId = g.ItemId
                              JOIN sales.CartItems oi ON oi.Id = o.CartItemId AND oi.CartId = @Own
                              WHERE g.CartItemId = ci.Id);

            DELETE ci FROM sales.CartItems ci
            WHERE ci.CartId = @Own AND ci.ItemId IN (SELECT cc.ItemId FROM sales.CartItems b
                                                    JOIN sales.CartItemComponents cc ON cc.CartItemId = b.Id
                                                    WHERE b.CartId = @Own);

            UPDATE ci SET CartId = @Own
            FROM sales.CartItems ci
            WHERE ci.CartId = @Guest AND ci.ItemId IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sales.CartItems o WHERE o.CartId = @Own AND o.ItemId = ci.ItemId)
              AND NOT EXISTS (SELECT 1 FROM sales.CartItems b JOIN sales.CartItemComponents cc ON cc.CartItemId = b.Id
                              WHERE b.CartId = @Own AND cc.ItemId = ci.ItemId);

            WITH Ranked AS (SELECT ROW_NUMBER() OVER (ORDER BY CreatedAt, Id) AS N FROM sales.CartItems WHERE CartId = @Own)
            DELETE FROM Ranked WHERE N > 50;
            DELETE FROM sales.Carts WHERE Id = @Guest;
            UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @Own;
        COMMIT TRANSACTION;
    END

    SELECT COUNT(*) AS Lines FROM sales.CartItems ci JOIN sales.Carts c ON c.Id = ci.CartId WHERE c.UserId = @UserId;
END
GO


/* ===== sales: agendar pedido (F3/B3.3) ===== */

/* sales.usp_Cart_RemoveLines · F3/B3.3 · 2026-12-16
   Quita del carrito las líneas indicadas (JSON [1,2,3]) que sigan en él; lo agregado después se conserva. Devuelve las líneas restantes. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_RemoveLines
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL,
    @CartItemIds NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    IF @CartItemIds IS NULL OR ISJSON(@CartItemIds) = 0 THROW 50002, N'Líneas no válidas.', 1;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now));

    DELETE FROM sales.CartItems
    WHERE CartId = @CartId AND Id IN (SELECT TRY_CAST(value AS INT) FROM OPENJSON(@CartItemIds));
    UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;

    SELECT COUNT(*) AS Lines FROM sales.CartItems WHERE CartId = @CartId;
END
GO

/* sales.usp_Orders_GetRecent · F3/B3.3 · 2026-12-16
   Pedidos recordados en un navegador (4A): JSON [{"code":"AV-2612-7K4Q","hash":"<64 hex>"}], hasta 5.
   Solo devuelve los que coinciden en código y hash del token (sin el token no se ve nada). */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetRecent
    @Tickets NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    IF @Tickets IS NULL OR ISJSON(@Tickets) = 0 THROW 50002, N'Tickets no válidos.', 1;

    SELECT o.Code, o.Status, s.Name AS StatusName, o.Total, o.CreatedAt
    FROM (SELECT TOP (5) JSON_VALUE(value, N'$.code') AS Code,
                 TRY_CONVERT(BINARY(32), JSON_VALUE(value, N'$.hash'), 2) AS TokenHash
          FROM OPENJSON(@Tickets)) t
    JOIN sales.Orders o ON o.Code = t.Code AND o.AccessTokenHash = t.TokenHash AND o.IsDeleted = 0
    JOIN sales.OrderStatuses s ON s.Code = o.Status
    ORDER BY o.CreatedAt DESC;
END
GO


/* ===== sales: gestión de pedidos en el admin (F3/B3.4) ===== */

/* sales.usp_Orders_Search · F3/B3.4 · 2026-12-16
   Pestañas (3A): attend = Comprobante recibido + Por realizar (el más antiguo primero); waiting = Pendiente de pago + Rechazada;
   sent = Enviada; closed = Terminada + Cancelada (el más nuevo primero); all = todos (el más nuevo primero).
   @Search busca en código, nombre y (con @PhoneDigits de 4+ dígitos) teléfono. Fechas en UTC: [@FromUtc, @ToUtc).
   Devuelve: 1) la página; 2) el total de la pestaña; 3) el conteo de cada pestaña con los mismos filtros (y los de más de 48 h sin pagar). */
CREATE OR ALTER PROCEDURE sales.usp_Orders_Search
    @Tab         NVARCHAR(10) = N'attend',
    @Search      NVARCHAR(100) = NULL,
    @PhoneDigits NVARCHAR(16) = NULL,
    @Status      NVARCHAR(20) = NULL,
    @Channel     NVARCHAR(10) = NULL,
    @FromUtc     DATETIME2(3) = NULL,
    @ToUtc       DATETIME2(3) = NULL,
    @OverdueUtc  DATETIME2(3) = NULL,
    @Page        INT = 1,
    @PageSize    INT = 25
AS
BEGIN
    SET NOCOUNT ON;
    IF @Tab NOT IN (N'attend', N'waiting', N'sent', N'closed', N'all') THROW 50002, N'Pestaña no válida.', 1;
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    SET @PhoneDigits = CASE WHEN LEN(@PhoneDigits) >= 4 THEN @PhoneDigits END;
    SET @Page = CASE WHEN @Page < 1 THEN 1 ELSE @Page END;
    SET @PageSize = CASE WHEN @PageSize BETWEEN 1 AND 100 THEN @PageSize ELSE 25 END;
    SET @OverdueUtc = ISNULL(@OverdueUtc, DATEADD(HOUR, -48, SYSUTCDATETIME()));
    -- Los comodines de LIKE escritos por la persona se buscan como texto.
    DECLARE @Like NVARCHAR(210) = N'%' + REPLACE(REPLACE(REPLACE(@Search, N'[', N'[[]'), N'%', N'[%]'), N'_', N'[_]') + N'%';

    -- Pedidos que pasan la búsqueda y los filtros (sin la pestaña).
    SELECT o.Id, o.Code, o.CustomerName, o.Phone, o.Status, o.Total, o.Channel, o.CreatedAt, o.StatusChangedAt,
           CASE o.Status WHEN N'ReceiptReceived' THEN N'attend' WHEN N'ToFulfill' THEN N'attend'
                         WHEN N'PendingPayment' THEN N'waiting' WHEN N'Rejected' THEN N'waiting'
                         WHEN N'Sent' THEN N'sent' ELSE N'closed' END AS Tab
    INTO #Found
    FROM sales.Orders o
    WHERE o.IsDeleted = 0
      AND (@Search IS NULL OR o.Code LIKE @Like OR o.CustomerName LIKE @Like OR (@PhoneDigits IS NOT NULL AND o.Phone LIKE N'%' + @PhoneDigits + N'%'))
      AND (@Status IS NULL OR o.Status = @Status)
      AND (@Channel IS NULL OR o.Channel = @Channel)
      AND (@FromUtc IS NULL OR o.CreatedAt >= @FromUtc)
      AND (@ToUtc IS NULL OR o.CreatedAt < @ToUtc);

    SELECT f.Id, f.Code, f.CustomerName, f.Phone, f.Status, s.Name AS StatusName, f.Total, f.Channel, f.CreatedAt, f.StatusChangedAt,
           (SELECT COUNT(*) FROM sales.OrderItems i WHERE i.OrderId = f.Id AND i.ParentOrderItemId IS NULL) AS LineCount,
           CAST(CASE WHEN f.Status = N'PendingPayment' AND f.CreatedAt < @OverdueUtc THEN 1 ELSE 0 END AS BIT) AS IsOverdue
    FROM #Found f JOIN sales.OrderStatuses s ON s.Code = f.Status
    WHERE @Tab = N'all' OR f.Tab = @Tab
    ORDER BY
        CASE WHEN @Tab IN (N'attend', N'sent') THEN f.StatusChangedAt END ASC,
        CASE WHEN @Tab = N'waiting' THEN f.CreatedAt END ASC,
        CASE WHEN @Tab IN (N'closed', N'all') THEN f.CreatedAt END DESC,
        f.Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;

    SELECT COUNT(*) FROM #Found WHERE @Tab = N'all' OR Tab = @Tab;

    SELECT
        SUM(CASE WHEN Tab = N'attend' THEN 1 ELSE 0 END) AS Attend,
        SUM(CASE WHEN Tab = N'waiting' THEN 1 ELSE 0 END) AS Waiting,
        SUM(CASE WHEN Tab = N'sent' THEN 1 ELSE 0 END) AS Sent,
        SUM(CASE WHEN Tab = N'closed' THEN 1 ELSE 0 END) AS Closed,
        COUNT(*) AS [All],
        SUM(CASE WHEN Status = N'PendingPayment' AND CreatedAt < @OverdueUtc THEN 1 ELSE 0 END) AS Overdue
    FROM #Found;
END
GO

/* sales.usp_Orders_FindByCode · F3/B3.4 · 2026-12-16
   Id del pedido con ese código (la dirección del admin es /admin/pedidos/{código}); sin filas si no existe. Solo para el admin. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_FindByCode
    @Code NVARCHAR(12)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id FROM sales.Orders WHERE Code = @Code AND IsDeleted = 0;
END
GO

/* sales.usp_Orders_GetAdminExtras · F3/B3.4 · 2026-12-16
   Datos del detalle que solo ve el admin: 1) teléfono de las personas que aparecen en la línea de tiempo, comprobantes y entregas;
   2) claves reveladas (6A, logs.EventLogs Sales.DeliveryKeyRevealed); 3) otros pedidos con el mismo teléfono. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetAdminExtras
    @OrderId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.Id, u.Phone
    FROM auth.Users u
    WHERE u.Id IN (
        SELECT UserId FROM sales.OrderStatusHistory WHERE OrderId = @OrderId
        UNION SELECT CreatedBy FROM sales.PaymentReceipts WHERE OrderId = @OrderId
        UNION SELECT ReviewedBy FROM sales.PaymentReceipts WHERE OrderId = @OrderId
        UNION SELECT ISNULL(d.UpdatedBy, d.CreatedBy) FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId WHERE i.OrderId = @OrderId
        UNION SELECT UserId FROM logs.EventLogs WHERE EventType = N'Sales.DeliveryKeyRevealed' AND Entity = N'Order' AND EntityId = CAST(@OrderId AS NVARCHAR(100)));

    SELECT e.OccurredAt, e.UserId, TRY_CAST(JSON_VALUE(e.Data, N'$.deliveryId') AS INT) AS DeliveryId
    FROM logs.EventLogs e
    WHERE e.EventType = N'Sales.DeliveryKeyRevealed' AND e.Entity = N'Order' AND e.EntityId = CAST(@OrderId AS NVARCHAR(100))
    ORDER BY e.Id DESC;

    SELECT COUNT(*)
    FROM sales.Orders o
    WHERE o.IsDeleted = 0 AND o.Id <> @OrderId AND o.Phone = (SELECT Phone FROM sales.Orders WHERE Id = @OrderId);
END
GO

/* ===== sales: notificaciones en tiempo real (F3/B3.5) ===== */

/* sales.usp_Orders_GetNotice · F3/B3.5 · 2026-12-16
   Datos para avisar al panel por SignalR. @OrderItemId sirve cuando solo se conoce la línea (una entrega).
   Devuelve: 1) el pedido (vacío si no se indica o no existe); 2) el contador «Por atender» (Comprobante recibido + Por realizar). */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetNotice
    @OrderId     INT = NULL,
    @OrderItemId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @OrderId IS NULL AND @OrderItemId IS NOT NULL
        SELECT @OrderId = OrderId FROM sales.OrderItems WHERE Id = @OrderItemId;

    SELECT o.Id, o.Code, o.CustomerName, o.Total, o.Channel, o.Status, s.Name AS StatusName
    FROM sales.Orders o JOIN sales.OrderStatuses s ON s.Code = o.Status
    WHERE o.Id = @OrderId AND o.IsDeleted = 0;

    SELECT COUNT(*) AS Attend
    FROM sales.Orders
    WHERE IsDeleted = 0 AND Status IN (N'ReceiptReceived', N'ToFulfill');
END
GO

/* ===== sales: entrega al cliente (F3/B3.6) ===== */

/* sales.usp_Deliveries_GetFileCandidates · F3/B3.6 · 2026-12-16
   Archivos subidos que siguen en disco, de pedidos que ya pasaron a «Enviada» o «Cancelada» (BaseAt = la última vez: si se corrige y se reenvía, el plazo empieza de nuevo).
   Con el peso total y la cantidad de archivos del pedido, para que la app decida 30 o 15 días (regla 3C). */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_GetFileCandidates
AS
BEGIN
    SET NOCOUNT ON;
    WITH Base AS (
        SELECT h.OrderId, MAX(h.CreatedAt) AS BaseAt
        FROM sales.OrderStatusHistory h
        WHERE h.ToStatus IN (N'Sent', N'Cancelled')
        GROUP BY h.OrderId
    ), Files AS (
        SELECT i.OrderId, SUM(ISNULL(d.SizeBytes, 0)) AS OrderFileBytes, COUNT(*) AS OrderFileCount
        FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId
        WHERE d.DeliveryType = N'File'
        GROUP BY i.OrderId
    )
    SELECT d.Id AS DeliveryId, d.OrderItemId, i.OrderId, d.Value AS FilePath, d.SizeBytes, b.BaseAt, f.OrderFileBytes, f.OrderFileCount
    FROM sales.Deliveries d
    JOIN sales.OrderItems i ON i.Id = d.OrderItemId
    JOIN sales.Orders o ON o.Id = i.OrderId
    JOIN Base b ON b.OrderId = i.OrderId
    JOIN Files f ON f.OrderId = i.OrderId
    WHERE d.DeliveryType = N'File' AND d.FileExpiredAt IS NULL AND o.Status <> N'ToFulfill'
    ORDER BY b.BaseAt, d.Id;
END
GO

/* sales.usp_Deliveries_MarkFileExpired · F3/B3.6 · 2026-12-16
   Marca el archivo de una entrega como borrado por vencimiento. Devuelve 1 si lo marcó. */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_MarkFileExpired
    @DeliveryId INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE sales.Deliveries SET FileExpiredAt = SYSUTCDATETIME()
    WHERE Id = @DeliveryId AND DeliveryType = N'File' AND FileExpiredAt IS NULL;
    SELECT @@ROWCOUNT;
END
GO

/* sales.usp_Orders_GetCustomerActivity · F3/B3.6 · 2026-12-16
   Lo que pasó con las entregas del lado del cliente (5A): descargas, claves mostradas y archivos vencidos, del más nuevo al más viejo. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetCustomerActivity
    @OrderId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT e.OccurredAt, e.EventType, TRY_CAST(JSON_VALUE(e.Data, N'$.deliveryId') AS INT) AS DeliveryId
    FROM logs.EventLogs e
    WHERE e.Entity = N'Order' AND e.EntityId = CAST(@OrderId AS NVARCHAR(100))
      AND e.EventType IN (N'Sales.DeliveryDownloaded', N'Sales.DeliveryKeyShown', N'Sales.DeliveryFileExpired')
    ORDER BY e.Id DESC;
END
GO

-- Fin del script: apaga la protección de versión y, si se activó, repite el aviso al final (SSMS lo muestra como lo último).
SET NOEXEC OFF;
GO
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions) AND NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_016_F4-B4.1_registro_clientes')
        RAISERROR(N'No se aplicó nada: la base de datos está en una versión anterior. Aplica primero los incrementales que falten de scripts_db/historial/.', 16, 1);
END
GO
