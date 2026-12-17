/* 03_datos_iniciales.sql · F0/B0.3 · 2026-12-06 · actualizado F4/B4.1 · 2026-12-16
   Datos iniciales: roles, permisos, tipos de acción y configuración.
   Se ejecuta también en producción. Re-ejecutable (MERGE / IF NOT EXISTS).
   Al final registra en dbo.SchemaVersions los incrementales que ya incluyen los consolidados 01–03. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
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

/* ===== Datos iniciales ===== */
-- Permisos base, roles y sus permisos (F1/B1.5). Tipos de acción del catálogo (F2/B2.1); la configuración llega en B5.3.

MERGE auth.Permissions AS t
USING (VALUES
    (N'Dev.Access',      N'Entrar al hub de desarrollador /dev.',            N'Dev'),
    (N'Admin.Access',    N'Entrar al área de administración.',               N'Admin'),
    (N'Catalog.View',    N'Ver el catálogo en la administración.',           N'Catalog'),
    (N'Catalog.Edit',    N'Crear y editar categorías y elementos.',          N'Catalog'),
    (N'Orders.View',     N'Ver pedidos.',                                    N'Orders'),
    (N'Orders.Confirm',  N'Confirmar pagos de pedidos.',                     N'Orders'),
    (N'Orders.Deliver',  N'Enviar entregables y terminar pedidos.',          N'Orders'),
    (N'Orders.Cancel',   N'Cancelar pedidos.',                               N'Orders'),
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
    (N'Customer',      N'Cliente',       N'Cuenta de cliente: se crea al registrarse en el sitio (B4.1).')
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


-- Los 9 tipos de acción del catálogo (F2/B2.1).

MERGE catalog.ActionTypes AS t
USING (VALUES
    (1, N'Creator',     N'Creador',       N'Chip',         N'Filtra por un atributo de persona (director, artista, desarrollador).', N'Creador',            N'bi-person',          1),
    (2, N'Genre',       N'Género',        N'ChipMenu',     N'Filtra por un atributo de clasificación (género, categoría).',           N'Género',             N'bi-tags',            2),
    (3, N'Collections', N'Colecciones',   N'Chip',         N'Muestra conjuntos completos (series, discografías, suites, packs).',     N'Colecciones',        N'bi-collection',      3),
    (4, N'New',         N'Novedades',     N'Chip',         N'Ordena por lo más reciente (año o versión, o fecha de alta).',           N'Novedades',          N'bi-stars',           4),
    (5, N'Format',      N'Formato',       N'Segmented',    N'Filtra por un atributo de formato (calidad, plataforma).',              N'Formato',            N'bi-sliders',         5),
    (6, N'Popular',     N'Populares',     N'Chip',         N'Ordena por número de pedidos.',                                         N'Más pedidos',        N'bi-graph-up-arrow',  6),
    (7, N'Promotions',  N'Promociones',   N'FeaturedCard', N'Muestra los elementos en promoción (B2.6).',                            N'Promociones',        N'bi-percent',         7),
    (8, N'Bundle',      N'Arma tu paquete', N'FeaturedCard', N'Abre el armador de paquetes (B2.6).',                                 N'Arma tu paquete',    N'bi-box-seam',        8),
    (9, N'Recommend',   N'Recomiéndame',  N'IconButton',   N'Sugiere elementos destacados al azar.',                                  N'Recomiéndame algo',  N'bi-magic',           9)
) AS s (Id, Code, Name, Design, Description, DefaultLabel, DefaultIcon, SortOrder)
ON t.Id = s.Id
WHEN MATCHED THEN UPDATE SET Code = s.Code, Name = s.Name, Design = s.Design, Description = s.Description,
                             DefaultLabel = s.DefaultLabel, DefaultIcon = s.DefaultIcon, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT (Id, Code, Name, Design, Description, DefaultLabel, DefaultIcon, SortOrder)
                      VALUES (s.Id, s.Code, s.Name, s.Design, s.Description, s.DefaultLabel, s.DefaultIcon, s.SortOrder);
GO

-- Configuración del sitio: Inicio y aside (F2/B2.2). Solo inserta lo que falte; nunca pisa valores editados.
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Home.HeroEyebrow',     N'Servicios digitales', N'Text', N'Inicio', N'Antetítulo', N'Texto pequeño sobre el título principal.', 1),
    (N'Home.HeroTitle',       N'Encuentra lo que necesitas, listo para usar.', N'Text', N'Inicio', N'Título principal', NULL, 2),
    (N'Home.HeroDescription', N'Películas, música, programas y aplicaciones organizados por categorías. Recibe tus archivos, claves o enlaces al confirmar tu pago.', N'Text', N'Inicio', N'Descripción', N'Una o dos líneas.', 3),
    (N'Home.HeroButton',      N'Ver servicios', N'Text', N'Inicio', N'Texto del botón', N'Lleva a /servicios.', 4),
    (N'Home.ShelfMaxItems',   N'10', N'Int', N'Inicio', N'Elementos por estante', N'Máximo de destacados por categoría (1–24).', 5),
    (N'Aside.StepsTitle',     N'Cómo comprar en 3 pasos', N'Text', N'Aside', N'Título de los pasos', NULL, 1),
    (N'Aside.Steps',          N'[{"strong":"Elige","text":"tus servicios y agrégalos al carrito."},{"strong":"Agenda tu pedido","text":"y recibe tu ticket."},{"strong":"Transfiere","text":"y recibe tus archivos, claves o enlaces."}]', N'Json', N'Aside', N'Pasos', N'Lista JSON de pasos: [{"strong":"…","text":"…"}].', 2),
    (N'Aside.SupportHours',   N'', N'Text', N'Aside', N'Horario de atención', N'Vacío = no se muestra.', 3),
    (N'Services.Title',       N'Servicios', N'Text', N'Servicios', N'Título', N'Encabezado de /servicios.', 1),
    (N'Services.Description', N'Elige una categoría para explorar todo lo que tenemos.', N'Text', N'Servicios', N'Introducción', N'Una línea bajo el título.', 2),
    -- Datos para transferir (F3/B3.1, decisión 8A): marcadores; los reales se capturan en el servidor.
    (N'Payment.TransferBank',         N'', N'Text', N'Pagos', N'Banco', N'Banco de la cuenta que recibe las transferencias.', 1),
    (N'Payment.TransferBeneficiary',  N'', N'Text', N'Pagos', N'Titular', N'Nombre del titular de la cuenta.', 2),
    (N'Payment.TransferClabe',        N'', N'Text', N'Pagos', N'CLABE', N'18 dígitos.', 3),
    (N'Payment.TransferCard',         N'', N'Text', N'Pagos', N'Tarjeta (opcional)', N'Para depósitos en OXXO o transferencia a tarjeta. Vacío = no se muestra.', 4),
    (N'Payment.TransferInstructions', N'Usa tu código de pedido como concepto o referencia de la transferencia.', N'Text', N'Pagos', N'Instrucciones', N'Se muestran en el ticket bajo los datos.', 5)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO

-- Estados del pedido y transiciones permitidas (F3/B3.1, decisión 1A).
MERGE sales.OrderStatuses AS t
USING (VALUES
    (N'PendingPayment',  N'Pendiente de pago',    1, 0),
    (N'ReceiptReceived', N'Comprobante recibido', 2, 0),
    (N'Rejected',        N'Rechazada',            3, 0),
    (N'ToFulfill',       N'Por realizar',         4, 0),
    (N'Sent',            N'Enviada',              5, 0),
    (N'Completed',       N'Terminada',            6, 1),
    (N'Cancelled',       N'Cancelada',            7, 1)
) AS s (Code, Name, SortOrder, IsFinal)
ON t.Code = s.Code
WHEN MATCHED THEN UPDATE SET Name = s.Name, SortOrder = s.SortOrder, IsFinal = s.IsFinal
WHEN NOT MATCHED THEN INSERT (Code, Name, SortOrder, IsFinal) VALUES (s.Code, s.Name, s.SortOrder, s.IsFinal);
GO

-- Transiciones (decisión 1A). A «Comprobante recibido» solo se llega registrando un comprobante (usp_PaymentReceipts_Add).
MERGE sales.OrderStatusTransitions AS t
USING (VALUES
    (N'PendingPayment',  N'ReceiptReceived', N'Orders.Confirm', 1, 0, N'Registrar comprobante'),
    (N'PendingPayment',  N'ToFulfill',       N'Orders.Confirm', 1, 1, N'Confirmar pago'),   -- B3.4 (4A): sin comprobante, con nota
    (N'PendingPayment',  N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'ReceiptReceived', N'ToFulfill',       N'Orders.Confirm', 1, 0, N'Confirmar pago'),
    (N'ReceiptReceived', N'Rejected',        N'Orders.Confirm', 0, 1, N'Rechazar comprobante'),
    (N'ReceiptReceived', N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'Rejected',        N'ReceiptReceived', N'Orders.Confirm', 1, 0, N'Registrar comprobante'),
    (N'Rejected',        N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'ToFulfill',       N'Sent',            N'Orders.Deliver', 0, 0, N'Marcar como enviada'),
    (N'ToFulfill',       N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'Sent',            N'Completed',       N'Orders.Deliver', 0, 0, N'Marcar como terminada'),
    (N'Sent',            N'ToFulfill',       N'Orders.Deliver', 0, 1, N'Corregir entrega')
) AS s (FromStatus, ToStatus, Permission, AllowSystem, RequiresComment, ActionLabel)
ON t.FromStatus = s.FromStatus AND t.ToStatus = s.ToStatus
WHEN MATCHED THEN UPDATE SET Permission = s.Permission, AllowSystem = s.AllowSystem, RequiresComment = s.RequiresComment, ActionLabel = s.ActionLabel
WHEN NOT MATCHED THEN INSERT (FromStatus, ToStatus, Permission, AllowSystem, RequiresComment, ActionLabel)
                      VALUES (s.FromStatus, s.ToStatus, s.Permission, s.AllowSystem, s.RequiresComment, s.ActionLabel)
WHEN NOT MATCHED BY SOURCE THEN DELETE;
GO


-- 5A: cómo enviar el comprobante mientras no hay bots. 7A: aviso de privacidad (texto del usuario, A-009). Vacíos.
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Payment.ReceiptInstructions', N'', N'Text', N'Pagos', N'Envío del comprobante', N'Cómo enviar el comprobante (p. ej., «Envíalo al WhatsApp 55… con tu código»). Vacío = texto general.', 6),
    (N'Legal.PrivacyNotice',         N'', N'Text', N'Legal', N'Aviso de privacidad', N'Texto de /privacidad: un párrafo por línea; una línea que empieza con «## » es un subtítulo. Vacío = «Aviso de privacidad en preparación».', 1),
    (N'Support.WhatsApp',            N'', N'Text', N'Soporte', N'WhatsApp de soporte', N'Número de WhatsApp (10 dígitos) para «¿Algo no funciona?» en el ticket. Vacío = no se muestra.', 1)   -- B3.6 (6A)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO


/* ===== Registro de incrementales incluidos en los consolidados 01–03 (decisión B1.1) =====
   Agrega una fila por cada script de scripts_db/historial/ que estos consolidados ya reflejan. */
MERGE dbo.SchemaVersions AS t
USING (VALUES
    (N'2026-12-06_001_F1-B1.1_base_inicial', N'B1.1', N'Esquemas, SchemaVersions y SPs de sistema (ping y versiones).'),
    (N'2026-12-06_002_F1-B1.3_logs', N'B1.3', N'Tablas logs.ErrorLogs, logs.EventLogs y logs.AnalyticsEvents con sus SPs.'),
    (N'2026-12-09_003_F1-B1.5_auth', N'B1.5', N'Esquema auth (usuarios, roles, permisos), SPs de sesión y datos base.'),
    (N'2026-12-15_004_F2-B2.1_catalogo', N'B2.1', N'Esquema catalog (categorías, atributos, elementos, acciones), SPs y los 9 tipos de acción.'),
    (N'2026-12-15_005_F2-B2.2_configuracion', N'B2.2', N'dbo.SiteSettings con sus SPs y la semilla del Inicio y el aside.'),
    (N'2026-12-15_006_F2-B2.3_servicios', N'B2.3', N'Semilla de los textos de la página Servicios.'),
    (N'2026-12-16_007_F2-B2.6_promociones', N'B2.6', N'Promociones y paquetes (tablas, precio vigente y SPs).'),
    (N'2026-12-16_008_F2-B2.7_admin_catalogo', N'B2.7', N'Administración del catálogo (1): versión de fila, mover y activar.'),
    (N'2026-12-16_009_F2-B2.7_admin_elementos_ofertas', N'B2.7', N'Administración del catálogo (2): elementos, promociones y paquetes.'),
    (N'2026-12-16_010_F3-B3.1_ventas', N'B3.1', N'Modelo de ventas: carritos, pedidos, estados, comprobantes, entregas y pagos.'),
    (N'2026-12-16_011_F3-B3.2_carrito', N'B3.2', N'Carrito: precios vigentes, paquetes, combinación al iniciar sesión y limpieza de vencidos.'),
    (N'2026-12-16_012_F3-B3.3_agendar', N'B3.3', N'Agendar pedido: vaciar lo pedido del carrito, pedidos recientes, comprobante y aviso de privacidad.'),
    (N'2026-12-16_013_F3-B3.4_pedidos_admin', N'B3.4', N'Gestión de pedidos (admin): listado por pestañas, datos del detalle y nota al confirmar sin comprobante.'),
    (N'2026-12-16_014_F3-B3.5_avisos_tiempo_real', N'B3.5', N'Notificaciones en tiempo real: datos del aviso y contador «Por atender».'),
    (N'2026-12-16_015_F3-B3.6_entrega_cliente', N'B3.6', N'Entrega al cliente: peso y vencimiento de archivos, actividad del cliente y WhatsApp de soporte.'),
    (N'2026-12-16_016_F4-B4.1_registro_clientes', N'B4.1', N'Registro de clientes: nombre, aceptación del aviso de privacidad y alta con el rol Cliente.')
) AS s (Id, Block, Description)
ON t.Id = s.Id
WHEN NOT MATCHED THEN
    INSERT (Id, Block, Description) VALUES (s.Id, s.Block, s.Description);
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
