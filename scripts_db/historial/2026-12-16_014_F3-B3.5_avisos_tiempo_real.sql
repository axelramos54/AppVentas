/* 2026-12-16_014_F3-B3.5_avisos_tiempo_real.sql · F3/B3.5 · 2026-12-16
   Notificaciones en tiempo real del panel (decisiones 1A–7A):
   - sales.usp_Orders_GetNotice: los datos del aviso de un pedido (por pedido o por línea) y el contador «Por atender» (1A).
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Procedimientos ===== */

/* sales.usp_Orders_GetNotice · F3/B3.5 · 2026-12-16
   Datos para avisar al panel por SignalR. @OrderItemId sirve cuando solo se conoce la línea (una entrega).
   Devuelve: 1) el pedido (vacío si no se indica o no existe); 2) el contador «Por atender» (Comprobante recibido + Por realizar). */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetNotice
    @OrderId     INT = NULL,
    @OrderItemId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @OrderId IS NULL AND @OrderItemId IS NOT NULL
        SELECT @OrderId = OrderId FROM sales.OrderItems WHERE Id = @OrderItemId;

    SELECT o.Id, o.Code, o.CustomerName, o.Total, o.Channel, o.Status, s.Name AS StatusName
    FROM sales.Orders o JOIN sales.OrderStatuses s ON s.Code = o.Status
    WHERE o.Id = @OrderId AND o.IsDeleted = 0;

    SELECT COUNT(*) AS Attend
    FROM sales.Orders
    WHERE IsDeleted = 0 AND Status IN (N'ReceiptReceived', N'ToFulfill');
END
GO


/* ===== Versión ===== */

IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_014_F3-B3.5_avisos_tiempo_real')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_014_F3-B3.5_avisos_tiempo_real', N'B3.5', N'Notificaciones en tiempo real: datos del aviso y contador «Por atender».');
GO
