/* 2026-12-15_006_F2-B2.3_servicios.sql · F2/B2.3 · 2026-12-15
   Semilla de los textos de la página Servicios en dbo.SiteSettings (creada en 005).
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- Inserta las claves que falten; en las existentes solo actualiza metadatos (nunca el valor editado).
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Services.Title',       N'Servicios', N'Text', N'Servicios', N'Título', N'Encabezado de /servicios.', 1),
    (N'Services.Description', N'Elige una categoría para explorar todo lo que tenemos.', N'Text', N'Servicios', N'Introducción', N'Una línea bajo el título.', 2)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-15_006_F2-B2.3_servicios')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-15_006_F2-B2.3_servicios', N'B2.3', N'Semilla de los textos de la página Servicios.');
GO
