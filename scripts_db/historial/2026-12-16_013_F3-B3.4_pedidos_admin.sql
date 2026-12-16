/* 2026-12-16_013_F3-B3.4_pedidos_admin.sql · F3/B3.4 · 2026-12-16
   Gestión de pedidos en el admin (decisiones 1A–7A):
   - sales.usp_Orders_Search: listado por pestaña (3A) con búsqueda, filtros, paginación y el conteo de cada pestaña;
   - sales.usp_Orders_FindByCode: el Id a partir del código (dirección del admin);
   - sales.usp_Orders_GetAdminExtras: quién hizo cada cambio, quién reveló una clave (6A) y otros pedidos del mismo teléfono;
   - confirmar el pago sin comprobante («Pendiente de pago → Por realizar») pide una nota (4A).
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Procedimientos ===== */

/* sales.usp_Orders_Search · F3/B3.4 · 2026-12-16
   Pestañas (3A): attend = Comprobante recibido + Por realizar (el más antiguo primero); waiting = Pendiente de pago + Rechazada;
   sent = Enviada; closed = Terminada + Cancelada (el más nuevo primero); all = todos (el más nuevo primero).
   @Search busca en código, nombre y (con @PhoneDigits de 4+ dígitos) teléfono. Fechas en UTC: [@FromUtc, @ToUtc).
   Devuelve: 1) la página; 2) el total de la pestaña; 3) el conteo de cada pestaña con los mismos filtros (y los de más de 48 h sin pagar). */
CREATE OR ALTER PROCEDURE sales.usp_Orders_Search
    @Tab         NVARCHAR(10) = N'attend',
    @Search      NVARCHAR(100) = NULL,
    @PhoneDigits NVARCHAR(16) = NULL,
    @Status      NVARCHAR(20) = NULL,
    @Channel     NVARCHAR(10) = NULL,
    @FromUtc     DATETIME2(3) = NULL,
    @ToUtc       DATETIME2(3) = NULL,
    @OverdueUtc  DATETIME2(3) = NULL,
    @Page        INT = 1,
    @PageSize    INT = 25
AS
BEGIN
    SET NOCOUNT ON;
    IF @Tab NOT IN (N'attend', N'waiting', N'sent', N'closed', N'all') THROW 50002, N'Pestaña no válida.', 1;
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    SET @PhoneDigits = CASE WHEN LEN(@PhoneDigits) >= 4 THEN @PhoneDigits END;
    SET @Page = CASE WHEN @Page < 1 THEN 1 ELSE @Page END;
    SET @PageSize = CASE WHEN @PageSize BETWEEN 1 AND 100 THEN @PageSize ELSE 25 END;
    SET @OverdueUtc = ISNULL(@OverdueUtc, DATEADD(HOUR, -48, SYSUTCDATETIME()));
    -- Los comodines de LIKE escritos por la persona se buscan como texto.
    DECLARE @Like NVARCHAR(210) = N'%' + REPLACE(REPLACE(REPLACE(@Search, N'[', N'[[]'), N'%', N'[%]'), N'_', N'[_]') + N'%';

    -- Pedidos que pasan la búsqueda y los filtros (sin la pestaña).
    SELECT o.Id, o.Code, o.CustomerName, o.Phone, o.Status, o.Total, o.Channel, o.CreatedAt, o.StatusChangedAt,
           CASE o.Status WHEN N'ReceiptReceived' THEN N'attend' WHEN N'ToFulfill' THEN N'attend'
                         WHEN N'PendingPayment' THEN N'waiting' WHEN N'Rejected' THEN N'waiting'
                         WHEN N'Sent' THEN N'sent' ELSE N'closed' END AS Tab
    INTO #Found
    FROM sales.Orders o
    WHERE o.IsDeleted = 0
      AND (@Search IS NULL OR o.Code LIKE @Like OR o.CustomerName LIKE @Like OR (@PhoneDigits IS NOT NULL AND o.Phone LIKE N'%' + @PhoneDigits + N'%'))
      AND (@Status IS NULL OR o.Status = @Status)
      AND (@Channel IS NULL OR o.Channel = @Channel)
      AND (@FromUtc IS NULL OR o.CreatedAt >= @FromUtc)
      AND (@ToUtc IS NULL OR o.CreatedAt < @ToUtc);

    SELECT f.Id, f.Code, f.CustomerName, f.Phone, f.Status, s.Name AS StatusName, f.Total, f.Channel, f.CreatedAt, f.StatusChangedAt,
           (SELECT COUNT(*) FROM sales.OrderItems i WHERE i.OrderId = f.Id AND i.ParentOrderItemId IS NULL) AS LineCount,
           CAST(CASE WHEN f.Status = N'PendingPayment' AND f.CreatedAt < @OverdueUtc THEN 1 ELSE 0 END AS BIT) AS IsOverdue
    FROM #Found f JOIN sales.OrderStatuses s ON s.Code = f.Status
    WHERE @Tab = N'all' OR f.Tab = @Tab
    ORDER BY
        CASE WHEN @Tab IN (N'attend', N'sent') THEN f.StatusChangedAt END ASC,
        CASE WHEN @Tab = N'waiting' THEN f.CreatedAt END ASC,
        CASE WHEN @Tab IN (N'closed', N'all') THEN f.CreatedAt END DESC,
        f.Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;

    SELECT COUNT(*) FROM #Found WHERE @Tab = N'all' OR Tab = @Tab;

    SELECT
        SUM(CASE WHEN Tab = N'attend' THEN 1 ELSE 0 END) AS Attend,
        SUM(CASE WHEN Tab = N'waiting' THEN 1 ELSE 0 END) AS Waiting,
        SUM(CASE WHEN Tab = N'sent' THEN 1 ELSE 0 END) AS Sent,
        SUM(CASE WHEN Tab = N'closed' THEN 1 ELSE 0 END) AS Closed,
        COUNT(*) AS [All],
        SUM(CASE WHEN Status = N'PendingPayment' AND CreatedAt < @OverdueUtc THEN 1 ELSE 0 END) AS Overdue
    FROM #Found;
END
GO

/* sales.usp_Orders_FindByCode · F3/B3.4 · 2026-12-16
   Id del pedido con ese código (la dirección del admin es /admin/pedidos/{código}); sin filas si no existe. Solo para el admin. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_FindByCode
    @Code NVARCHAR(12)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id FROM sales.Orders WHERE Code = @Code AND IsDeleted = 0;
END
GO

/* sales.usp_Orders_GetAdminExtras · F3/B3.4 · 2026-12-16
   Datos del detalle que solo ve el admin: 1) teléfono de las personas que aparecen en la línea de tiempo, comprobantes y entregas;
   2) claves reveladas (6A, logs.EventLogs Sales.DeliveryKeyRevealed); 3) otros pedidos con el mismo teléfono. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetAdminExtras
    @OrderId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.Id, u.Phone
    FROM auth.Users u
    WHERE u.Id IN (
        SELECT UserId FROM sales.OrderStatusHistory WHERE OrderId = @OrderId
        UNION SELECT CreatedBy FROM sales.PaymentReceipts WHERE OrderId = @OrderId
        UNION SELECT ReviewedBy FROM sales.PaymentReceipts WHERE OrderId = @OrderId
        UNION SELECT ISNULL(d.UpdatedBy, d.CreatedBy) FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId WHERE i.OrderId = @OrderId
        UNION SELECT UserId FROM logs.EventLogs WHERE EventType = N'Sales.DeliveryKeyRevealed' AND Entity = N'Order' AND EntityId = CAST(@OrderId AS NVARCHAR(100)));

    SELECT e.OccurredAt, e.UserId, TRY_CAST(JSON_VALUE(e.Data, N'$.deliveryId') AS INT) AS DeliveryId
    FROM logs.EventLogs e
    WHERE e.EventType = N'Sales.DeliveryKeyRevealed' AND e.Entity = N'Order' AND e.EntityId = CAST(@OrderId AS NVARCHAR(100))
    ORDER BY e.Id DESC;

    SELECT COUNT(*)
    FROM sales.Orders o
    WHERE o.IsDeleted = 0 AND o.Id <> @OrderId AND o.Phone = (SELECT Phone FROM sales.Orders WHERE Id = @OrderId);
END
GO


/* ===== Datos ===== */

-- 4A: confirmar el pago sin comprobante registrado pide una nota (por ejemplo, «Verificado en el banco, ref. 123»).
UPDATE sales.OrderStatusTransitions SET RequiresComment = 1
WHERE FromStatus = N'PendingPayment' AND ToStatus = N'ToFulfill' AND RequiresComment = 0;
GO


/* ===== Versión ===== */

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_013_F3-B3.4_pedidos_admin')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_013_F3-B3.4_pedidos_admin', N'B3.4', N'Gestión de pedidos (admin): listado por pestañas, datos del detalle y nota al confirmar sin comprobante.');
GO
