/* 2026-12-16_015_F3-B3.6_entrega_cliente.sql · F3/B3.6 · 2026-12-16
   Entrega al cliente (decisiones 1A–7A, regla de retención 3C aprobada):
   - sales.Deliveries: SizeBytes (peso del archivo subido) y FileExpiredAt (cuándo se borró por vencimiento);
   - sales.usp_Deliveries_Save: guarda el peso y, al volver a subir, quita la marca de vencido;
   - sales.usp_Orders_GetDetail: devuelve también SizeBytes y FileExpiredAt de cada entrega;
   - sales.usp_Deliveries_GetFileCandidates: archivos aún en disco de pedidos ya enviados o cancelados, con el peso y la cantidad del pedido;
   - sales.usp_Deliveries_MarkFileExpired: marca un archivo como borrado;
   - sales.usp_Orders_GetCustomerActivity: descargas, claves mostradas y archivos vencidos de un pedido (5A);
   - ajuste Support.WhatsApp (6A), vacío: lo captura el usuario en el servidor.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Tablas ===== */

IF COL_LENGTH(N'sales.Deliveries', N'SizeBytes') IS NULL
    ALTER TABLE sales.Deliveries ADD SizeBytes BIGINT NULL;
GO
IF COL_LENGTH(N'sales.Deliveries', N'FileExpiredAt') IS NULL
    ALTER TABLE sales.Deliveries ADD FileExpiredAt DATETIME2(3) NULL;
GO


/* ===== Procedimientos ===== */

/* sales.usp_Deliveries_Save · F3/B3.1 · actualizado F3/B3.6 · 2026-12-16
   Registra o reemplaza la entrega de una línea (solo con el pedido «Por realizar»). @SizeBytes = peso del archivo subido;
   al guardar se quita la marca de vencido (B3.6: el administrador vuelve a subir un archivo que ya se borró). */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_Save
    @OrderItemId  INT,
    @DeliveryType NVARCHAR(10),
    @Value        NVARCHAR(2000),
    @IsProtected  BIT,
    @FileName     NVARCHAR(200) = NULL,
    @UserId       INT = NULL,
    @SizeBytes    BIGINT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @DeliveryType NOT IN (N'File', N'Key', N'Link') OR NULLIF(LTRIM(RTRIM(@Value)), N'') IS NULL THROW 50002, N'Entrega no válida.', 1;
    IF @DeliveryType = N'Key' AND @IsProtected = 0 THROW 50002, N'Una clave no se guarda sin cifrar.', 1;
    IF @DeliveryType = N'Link' AND @Value NOT LIKE N'https://%' AND @Value NOT LIKE N'http://%' THROW 50002, N'El enlace debe empezar con https://.', 1;
    SET @SizeBytes = CASE WHEN @DeliveryType = N'File' AND @SizeBytes >= 0 THEN @SizeBytes END;

    BEGIN TRANSACTION;
    DECLARE @Status NVARCHAR(20), @IsItem BIT;
    SELECT @Status = o.Status, @IsItem = CASE WHEN i.ItemId IS NULL THEN 0 ELSE 1 END
    FROM sales.OrderItems i JOIN sales.Orders o WITH (UPDLOCK, HOLDLOCK) ON o.Id = i.OrderId
    WHERE i.Id = @OrderItemId AND o.IsDeleted = 0;
    IF @Status IS NULL THROW 50001, N'La línea del pedido no existe.', 1;
    IF @IsItem = 0 THROW 50002, N'Un paquete se entrega elemento por elemento.', 1;
    IF @Status <> N'ToFulfill' THROW 50003, N'Las entregas se registran con el pedido «Por realizar».', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    UPDATE sales.Deliveries
    SET DeliveryType = @DeliveryType, Value = @Value, IsProtected = @IsProtected, FileName = @FileName,
        SizeBytes = @SizeBytes, FileExpiredAt = NULL, UpdatedAt = @Now, UpdatedBy = @UserId
    WHERE OrderItemId = @OrderItemId;
    IF @@ROWCOUNT = 0
        INSERT INTO sales.Deliveries (OrderItemId, DeliveryType, Value, IsProtected, FileName, SizeBytes, CreatedAt, CreatedBy)
        VALUES (@OrderItemId, @DeliveryType, @Value, @IsProtected, @FileName, @SizeBytes, @Now, @UserId);
    UPDATE sales.Orders SET UpdatedAt = @Now, UpdatedBy = @UserId
    WHERE Id = (SELECT OrderId FROM sales.OrderItems WHERE Id = @OrderItemId);
    COMMIT TRANSACTION;

    SELECT Id FROM sales.Deliveries WHERE OrderItemId = @OrderItemId;
END
GO

/* sales.usp_Orders_GetDetail · F3/B3.1 · actualizado F3/B3.6 · 2026-12-16
   Un pedido con todo lo suyo (cinco resultados: pedido, líneas, línea de tiempo, comprobantes y entregas).
   Por @Id (admin) o por @Code + @AccessTokenHash (ticket del cliente). Si no coincide no devuelve filas: la app responde 404.
   B3.6: las entregas traen el peso del archivo y cuándo se borró por vencimiento. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetDetail
    @Id              INT = NULL,
    @Code            NVARCHAR(12) = NULL,
    @AccessTokenHash BINARY(32) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @OrderId INT =
        CASE WHEN @Id IS NOT NULL THEN (SELECT Id FROM sales.Orders WHERE Id = @Id AND IsDeleted = 0)
             ELSE (SELECT Id FROM sales.Orders WHERE Code = @Code AND AccessTokenHash = @AccessTokenHash AND IsDeleted = 0 AND @AccessTokenHash IS NOT NULL)
        END;

    SELECT o.Id, o.Code, o.UserId, o.CustomerName, o.Phone, o.Email, o.Notes, o.Status, s.Name AS StatusName, s.IsFinal,
           o.Subtotal, o.Discount, o.Total, o.PaymentMethod, o.Channel, o.StatusChangedAt, o.CreatedAt, o.RowVer
    FROM sales.Orders o JOIN sales.OrderStatuses s ON s.Code = o.Status
    WHERE o.Id = @OrderId;

    SELECT Id, ParentOrderItemId, ItemId, BundleId, Name, CategoryName, NormalPrice, UnitPrice, PromotionId, PromotionName, DeliveryType, SortOrder
    FROM sales.OrderItems WHERE OrderId = @OrderId ORDER BY SortOrder, Id;

    SELECT h.Id, h.FromStatus, h.ToStatus, s.Name AS ToStatusName, h.Comment, h.Source, h.UserId, h.CreatedAt
    FROM sales.OrderStatusHistory h JOIN sales.OrderStatuses s ON s.Code = h.ToStatus
    WHERE h.OrderId = @OrderId ORDER BY h.Id;

    SELECT Id, FilePath, OriginalName, ContentType, SizeBytes, Source, Status, ReviewComment, CreatedAt, CreatedBy, ReviewedAt, ReviewedBy
    FROM sales.PaymentReceipts WHERE OrderId = @OrderId ORDER BY Id;

    SELECT d.Id, d.OrderItemId, d.DeliveryType, d.Value, d.IsProtected, d.FileName, d.SizeBytes, d.FileExpiredAt, d.CreatedAt, d.UpdatedAt
    FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId
    WHERE i.OrderId = @OrderId ORDER BY i.SortOrder, d.Id;
END
GO

/* sales.usp_Deliveries_GetFileCandidates · F3/B3.6 · 2026-12-16
   Archivos subidos que siguen en disco, de pedidos que ya pasaron a «Enviada» o «Cancelada» (BaseAt = la última vez: si se corrige y se reenvía, el plazo empieza de nuevo).
   Con el peso total y la cantidad de archivos del pedido, para que la app decida 30 o 15 días (regla 3C). */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_GetFileCandidates
AS
BEGIN
    SET NOCOUNT ON;
    WITH Base AS (
        SELECT h.OrderId, MAX(h.CreatedAt) AS BaseAt
        FROM sales.OrderStatusHistory h
        WHERE h.ToStatus IN (N'Sent', N'Cancelled')
        GROUP BY h.OrderId
    ), Files AS (
        SELECT i.OrderId, SUM(ISNULL(d.SizeBytes, 0)) AS OrderFileBytes, COUNT(*) AS OrderFileCount
        FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId
        WHERE d.DeliveryType = N'File'
        GROUP BY i.OrderId
    )
    SELECT d.Id AS DeliveryId, d.OrderItemId, i.OrderId, d.Value AS FilePath, d.SizeBytes, b.BaseAt, f.OrderFileBytes, f.OrderFileCount
    FROM sales.Deliveries d
    JOIN sales.OrderItems i ON i.Id = d.OrderItemId
    JOIN sales.Orders o ON o.Id = i.OrderId
    JOIN Base b ON b.OrderId = i.OrderId
    JOIN Files f ON f.OrderId = i.OrderId
    WHERE d.DeliveryType = N'File' AND d.FileExpiredAt IS NULL AND o.Status <> N'ToFulfill'
    ORDER BY b.BaseAt, d.Id;
END
GO

/* sales.usp_Deliveries_MarkFileExpired · F3/B3.6 · 2026-12-16
   Marca el archivo de una entrega como borrado por vencimiento. Devuelve 1 si lo marcó. */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_MarkFileExpired
    @DeliveryId INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE sales.Deliveries SET FileExpiredAt = SYSUTCDATETIME()
    WHERE Id = @DeliveryId AND DeliveryType = N'File' AND FileExpiredAt IS NULL;
    SELECT @@ROWCOUNT;
END
GO

/* sales.usp_Orders_GetCustomerActivity · F3/B3.6 · 2026-12-16
   Lo que pasó con las entregas del lado del cliente (5A): descargas, claves mostradas y archivos vencidos, del más nuevo al más viejo. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetCustomerActivity
    @OrderId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT e.OccurredAt, e.EventType, TRY_CAST(JSON_VALUE(e.Data, N'$.deliveryId') AS INT) AS DeliveryId
    FROM logs.EventLogs e
    WHERE e.Entity = N'Order' AND e.EntityId = CAST(@OrderId AS NVARCHAR(100))
      AND e.EventType IN (N'Sales.DeliveryDownloaded', N'Sales.DeliveryKeyShown', N'Sales.DeliveryFileExpired')
    ORDER BY e.Id DESC;
END
GO


/* ===== Datos ===== */

-- 6A: WhatsApp de soporte para «¿Algo no funciona?» en el ticket. Vacío = no se muestra.
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Support.WhatsApp', N'', N'Text', N'Soporte', N'WhatsApp de soporte', N'Número de WhatsApp (10 dígitos) para «¿Algo no funciona?» en el ticket. Vacío = no se muestra.', 1)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO


/* ===== Versión ===== */

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_015_F3-B3.6_entrega_cliente')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_015_F3-B3.6_entrega_cliente', N'B3.6', N'Entrega al cliente: peso y vencimiento de archivos, actividad del cliente y WhatsApp de soporte.');
GO
