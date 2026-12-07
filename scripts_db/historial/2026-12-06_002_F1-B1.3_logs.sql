/* 2026-12-06_002_F1-B1.3_logs.sql · F1/B1.3 · 2026-12-06
   Tablas de logs (errores, eventos y analítica) y sus SPs de escritura, lectura y limpieza de datos __dev__.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- sqlcmd lo deja en OFF; los índices filtrados y los SPs que escriben en sus tablas lo requieren (B1.3)
GO

/* ===== Tablas ===== */

-- logs.ErrorLogs: errores de la aplicación (B1.3)
IF OBJECT_ID(N'logs.ErrorLogs', N'U') IS NULL
BEGIN
    CREATE TABLE logs.ErrorLogs
    (
        Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ErrorLogs PRIMARY KEY,
        OccurredAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_ErrorLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
        Level       NVARCHAR(20)   NOT NULL CONSTRAINT CK_ErrorLogs_Level CHECK (Level IN (N'Warning', N'Error', N'Critical')),
        Source      NVARCHAR(256)  NOT NULL,
        Message     NVARCHAR(2000) NOT NULL,
        StackTrace  NVARCHAR(MAX)  NULL,
        Path        NVARCHAR(512)  NULL,
        UserId      INT            NULL,   -- sin FK: los logs sobreviven a los usuarios (decisión B1.3)
        RequestId   NVARCHAR(128)  NULL,
        Block       NVARCHAR(10)   NULL
    );
    CREATE INDEX IX_ErrorLogs_OccurredAt ON logs.ErrorLogs (OccurredAt DESC);
    CREATE INDEX IX_ErrorLogs_RequestId  ON logs.ErrorLogs (RequestId) WHERE RequestId IS NOT NULL;
    CREATE INDEX IX_ErrorLogs_Block      ON logs.ErrorLogs (Block, OccurredAt DESC) WHERE Block IS NOT NULL;
END
GO

-- logs.EventLogs: hechos importantes del sitio (B1.3)
IF OBJECT_ID(N'logs.EventLogs', N'U') IS NULL
BEGIN
    CREATE TABLE logs.EventLogs
    (
        Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EventLogs PRIMARY KEY,
        OccurredAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_EventLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
        EventType   NVARCHAR(100)  NOT NULL,
        Entity      NVARCHAR(100)  NULL,
        EntityId    NVARCHAR(100)  NULL,
        UserId      INT            NULL,
        Description NVARCHAR(1000) NULL,
        Data        NVARCHAR(MAX)  NULL CONSTRAINT CK_EventLogs_Data CHECK (Data IS NULL OR ISJSON(Data) = 1)
    );
    CREATE INDEX IX_EventLogs_OccurredAt ON logs.EventLogs (OccurredAt DESC);
    CREATE INDEX IX_EventLogs_EventType  ON logs.EventLogs (EventType, OccurredAt DESC);
    CREATE INDEX IX_EventLogs_Entity     ON logs.EventLogs (Entity, EntityId) WHERE Entity IS NOT NULL;
END
GO

-- logs.AnalyticsEvents: analítica del sitio y los bots, sin IP (B1.3)
IF OBJECT_ID(N'logs.AnalyticsEvents', N'U') IS NULL
BEGIN
    CREATE TABLE logs.AnalyticsEvents
    (
        Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AnalyticsEvents PRIMARY KEY,
        OccurredAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_AnalyticsEvents_OccurredAt DEFAULT SYSUTCDATETIME(),
        EventType   NVARCHAR(50)   NOT NULL,
        Channel     NVARCHAR(20)   NOT NULL CONSTRAINT CK_AnalyticsEvents_Channel CHECK (Channel IN (N'Web', N'Telegram', N'WhatsApp')),
        SessionId   NVARCHAR(64)   NULL,
        UserId      INT            NULL,
        Data        NVARCHAR(MAX)  NULL CONSTRAINT CK_AnalyticsEvents_Data CHECK (Data IS NULL OR ISJSON(Data) = 1)
    );
    CREATE INDEX IX_AnalyticsEvents_OccurredAt ON logs.AnalyticsEvents (OccurredAt DESC);
    CREATE INDEX IX_AnalyticsEvents_EventType  ON logs.AnalyticsEvents (EventType, OccurredAt DESC) INCLUDE (Channel);
END
GO

/* ===== Procedimientos ===== */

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

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-06_002_F1-B1.3_logs')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-06_002_F1-B1.3_logs', N'B1.3', N'Tablas logs.ErrorLogs, logs.EventLogs y logs.AnalyticsEvents con sus SPs.');
GO
