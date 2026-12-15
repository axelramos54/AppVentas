/* 01_base_de_datos.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.5 · 2026-12-09
   Estado consolidado más reciente de esquemas, tablas e índices.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). No menciona el nombre de la BD.
   Re-ejecutable: IF OBJECT_ID(...) IS NULL / IF NOT EXISTS. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- sqlcmd lo deja en OFF; los índices filtrados y los SPs que escriben en sus tablas lo requieren (B1.3)
GO

/* ===== Esquemas (B1.1) ===== */
IF SCHEMA_ID(N'auth')    IS NULL EXEC (N'CREATE SCHEMA auth');
IF SCHEMA_ID(N'catalog') IS NULL EXEC (N'CREATE SCHEMA catalog');
IF SCHEMA_ID(N'sales')   IS NULL EXEC (N'CREATE SCHEMA sales');
IF SCHEMA_ID(N'bot')     IS NULL EXEC (N'CREATE SCHEMA bot');
IF SCHEMA_ID(N'logs')    IS NULL EXEC (N'CREATE SCHEMA logs');
GO

/* ===== dbo ===== */

-- dbo.SchemaVersions: scripts incrementales aplicados a esta BD (B1.1)
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SchemaVersions
    (
        Id          NVARCHAR(200) NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
        AppliedAt   DATETIME2(3)  NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT SYSUTCDATETIME(),
        Block       NVARCHAR(10)  NOT NULL,
        Description NVARCHAR(400) NOT NULL
    );
    CREATE INDEX IX_SchemaVersions_AppliedAt ON dbo.SchemaVersions (AppliedAt DESC);
END
GO

/* ===== logs ===== */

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


/* ===== auth (F1/B1.5) ===== */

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

