/* 2026-12-06_001_F1-B1.1_base_inicial.sql · F1/B1.1 · 2026-12-06
   Esquemas del proyecto, tabla dbo.SchemaVersions y SPs de sistema (ping y versiones).
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
GO

-- Esquemas (B1.1)
IF SCHEMA_ID(N'auth')    IS NULL EXEC (N'CREATE SCHEMA auth');
IF SCHEMA_ID(N'catalog') IS NULL EXEC (N'CREATE SCHEMA catalog');
IF SCHEMA_ID(N'sales')   IS NULL EXEC (N'CREATE SCHEMA sales');
IF SCHEMA_ID(N'bot')     IS NULL EXEC (N'CREATE SCHEMA bot');
IF SCHEMA_ID(N'logs')    IS NULL EXEC (N'CREATE SCHEMA logs');
GO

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

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-06_001_F1-B1.1_base_inicial')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-06_001_F1-B1.1_base_inicial', N'B1.1', N'Esquemas, SchemaVersions y SPs de sistema (ping y versiones).');
GO
