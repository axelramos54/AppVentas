/* 03_datos_iniciales.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.3 · 2026-12-06
   Datos iniciales: roles, permisos, tipos de acción y configuración.
   Se ejecuta también en producción. Re-ejecutable (MERGE / IF NOT EXISTS).
   Al final registra en dbo.SchemaVersions los incrementales que ya incluyen los consolidados 01–03. */

SET NOCOUNT ON;
GO

/* ===== Datos iniciales ===== */
-- (Sin datos todavía: llegan en B1.5 y F2.)

/* ===== Registro de incrementales incluidos en los consolidados 01–03 (decisión B1.1) =====
   Agrega una fila por cada script de scripts_db/historial/ que estos consolidados ya reflejan. */
MERGE dbo.SchemaVersions AS t
USING (VALUES
    (N'2026-12-06_001_F1-B1.1_base_inicial', N'B1.1', N'Esquemas, SchemaVersions y SPs de sistema (ping y versiones).'),
    (N'2026-12-06_002_F1-B1.3_logs', N'B1.3', N'Tablas logs.ErrorLogs, logs.EventLogs y logs.AnalyticsEvents con sus SPs.')
) AS s (Id, Block, Description)
ON t.Id = s.Id
WHEN NOT MATCHED THEN
    INSERT (Id, Block, Description) VALUES (s.Id, s.Block, s.Description);
GO
