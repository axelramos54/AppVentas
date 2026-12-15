/* 03_datos_iniciales.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.5 · 2026-12-09
   Datos iniciales: roles, permisos, tipos de acción y configuración.
   Se ejecuta también en producción. Re-ejecutable (MERGE / IF NOT EXISTS).
   Al final registra en dbo.SchemaVersions los incrementales que ya incluyen los consolidados 01–03. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ===== Datos iniciales ===== */
-- Permisos base, roles y sus permisos (F1/B1.5). Catálogo y configuración llegan en F2.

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


/* ===== Registro de incrementales incluidos en los consolidados 01–03 (decisión B1.1) =====
   Agrega una fila por cada script de scripts_db/historial/ que estos consolidados ya reflejan. */
MERGE dbo.SchemaVersions AS t
USING (VALUES
    (N'2026-12-06_001_F1-B1.1_base_inicial', N'B1.1', N'Esquemas, SchemaVersions y SPs de sistema (ping y versiones).'),
    (N'2026-12-06_002_F1-B1.3_logs', N'B1.3', N'Tablas logs.ErrorLogs, logs.EventLogs y logs.AnalyticsEvents con sus SPs.'),
    (N'2026-12-09_003_F1-B1.5_auth', N'B1.5', N'Esquema auth (usuarios, roles, permisos), SPs de sesión y datos base.')
) AS s (Id, Block, Description)
ON t.Id = s.Id
WHEN NOT MATCHED THEN
    INSERT (Id, Block, Description) VALUES (s.Id, s.Block, s.Description);
GO
