/* 02_procedimientos.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.1 · 2026-12-06
   Estado consolidado más reciente de todos los procedimientos almacenados.
   Re-ejecutable: CREATE OR ALTER PROCEDURE. */

SET NOCOUNT ON;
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
