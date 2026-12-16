/* 2026-12-15_005_F2-B2.2_configuracion.sql · F2/B2.2 · 2026-12-15
   dbo.SiteSettings: configuración del sitio (clave/valor tipado). SPs de lectura y escritura.
   Semilla de los textos del Inicio y del aside. El editor se construye en B5.3.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- dbo.SiteSettings: una fila por ajuste. DataType: Text | Int | Bool | Json. GroupName agrupa el editor de B5.3.
IF OBJECT_ID(N'dbo.SiteSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SiteSettings
    (
        [Key]       NVARCHAR(100)  NOT NULL CONSTRAINT PK_SiteSettings PRIMARY KEY,
        Value       NVARCHAR(4000) NULL,
        DataType    NVARCHAR(10)   NOT NULL CONSTRAINT CK_SiteSettings_DataType CHECK (DataType IN (N'Text', N'Int', N'Bool', N'Json')),
        GroupName   NVARCHAR(50)   NOT NULL,
        Label       NVARCHAR(100)  NOT NULL,
        Description NVARCHAR(300)  NULL,
        SortOrder   INT            NOT NULL CONSTRAINT DF_SiteSettings_SortOrder DEFAULT 0,
        UpdatedAt   DATETIME2(3)   NULL,
        UpdatedBy   INT            NULL,
        CONSTRAINT CK_SiteSettings_Json CHECK (DataType <> N'Json' OR Value IS NULL OR ISJSON(Value) = 1)
    );
END
GO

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

/* ===== Semilla: Inicio y aside =====
   Inserta los ajustes que falten y actualiza solo sus metadatos (nunca el valor, que se edita en B5.3). */
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Home.HeroEyebrow',     N'Servicios digitales', N'Text', N'Inicio', N'Antetítulo', N'Texto pequeño sobre el título principal.', 1),
    (N'Home.HeroTitle',       N'Encuentra lo que necesitas, listo para usar.', N'Text', N'Inicio', N'Título principal', NULL, 2),
    (N'Home.HeroDescription', N'Películas, música, programas y aplicaciones organizados por categorías. Recibe tus archivos, claves o enlaces al confirmar tu pago.', N'Text', N'Inicio', N'Descripción', N'Una o dos líneas.', 3),
    (N'Home.HeroButton',      N'Ver servicios', N'Text', N'Inicio', N'Texto del botón', N'Lleva a /servicios.', 4),
    (N'Home.ShelfMaxItems',   N'10', N'Int', N'Inicio', N'Elementos por estante', N'Máximo de destacados por categoría (1–24).', 5),
    (N'Aside.StepsTitle',     N'Cómo comprar en 3 pasos', N'Text', N'Aside', N'Título de los pasos', NULL, 1),
    (N'Aside.Steps',          N'[{"strong":"Elige","text":"tus servicios y agrégalos al carrito."},{"strong":"Agenda tu pedido","text":"y recibe tu ticket."},{"strong":"Transfiere","text":"y recibe tus archivos, claves o enlaces."}]', N'Json', N'Aside', N'Pasos', N'Lista JSON de pasos: [{"strong":"…","text":"…"}].', 2),
    (N'Aside.SupportHours',   N'', N'Text', N'Aside', N'Horario de atención', N'Vacío = no se muestra.', 3)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-15_005_F2-B2.2_configuracion')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-15_005_F2-B2.2_configuracion', N'B2.2', N'dbo.SiteSettings con sus SPs y la semilla del Inicio y el aside.');
GO
