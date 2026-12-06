/* 01_base_de_datos.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.1 · 2026-12-06
   Estado consolidado más reciente de esquemas, tablas e índices.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). No menciona el nombre de la BD.
   Re-ejecutable: IF OBJECT_ID(...) IS NULL / IF NOT EXISTS. */

SET NOCOUNT ON;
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
