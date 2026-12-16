/* 2026-12-16_012_F3-B3.3_agendar.sql · F3/B3.3 · 2026-12-16
   Agendar pedido y ticket (decisiones 1A–7A):
   - sales.usp_Cart_RemoveLines: al crear el pedido se quitan del carrito las líneas pedidas (2A);
   - sales.usp_Orders_GetRecent: estado de los tickets recordados en el navegador, por código + hash del token (4A);
   - ajustes Payment.ReceiptInstructions (5A) y Legal.PrivacyNotice (7A, A-009), vacíos: los captura el usuario en el servidor.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Procedimientos ===== */

/* sales.usp_Cart_RemoveLines · F3/B3.3 · 2026-12-16
   Quita del carrito las líneas indicadas (JSON [1,2,3]) que sigan en él; lo agregado después se conserva. Devuelve las líneas restantes. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_RemoveLines
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL,
    @CartItemIds NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    IF @CartItemIds IS NULL OR ISJSON(@CartItemIds) = 0 THROW 50002, N'Líneas no válidas.', 1;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now));

    DELETE FROM sales.CartItems
    WHERE CartId = @CartId AND Id IN (SELECT TRY_CAST(value AS INT) FROM OPENJSON(@CartItemIds));
    UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;

    SELECT COUNT(*) AS Lines FROM sales.CartItems WHERE CartId = @CartId;
END
GO

/* sales.usp_Orders_GetRecent · F3/B3.3 · 2026-12-16
   Pedidos recordados en un navegador (4A): JSON [{"code":"AV-2612-7K4Q","hash":"<64 hex>"}], hasta 5.
   Solo devuelve los que coinciden en código y hash del token (sin el token no se ve nada). */
CREATE OR ALTER PROCEDURE sales.usp_Orders_GetRecent
    @Tickets NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    IF @Tickets IS NULL OR ISJSON(@Tickets) = 0 THROW 50002, N'Tickets no válidos.', 1;

    SELECT o.Code, o.Status, s.Name AS StatusName, o.Total, o.CreatedAt
    FROM (SELECT TOP (5) JSON_VALUE(value, N'$.code') AS Code,
                 TRY_CONVERT(BINARY(32), JSON_VALUE(value, N'$.hash'), 2) AS TokenHash
          FROM OPENJSON(@Tickets)) t
    JOIN sales.Orders o ON o.Code = t.Code AND o.AccessTokenHash = t.TokenHash AND o.IsDeleted = 0
    JOIN sales.OrderStatuses s ON s.Code = o.Status
    ORDER BY o.CreatedAt DESC;
END
GO


/* ===== Datos ===== */

-- 5A: cómo enviar el comprobante mientras no hay bots. 7A: aviso de privacidad (texto del usuario, A-009). Vacíos.
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Payment.ReceiptInstructions', N'', N'Text', N'Pagos', N'Envío del comprobante', N'Cómo enviar el comprobante (p. ej., «Envíalo al WhatsApp 55… con tu código»). Vacío = texto general.', 6),
    (N'Legal.PrivacyNotice',         N'', N'Text', N'Legal', N'Aviso de privacidad', N'Texto de /privacidad (un párrafo por línea). Vacío = «Aviso de privacidad en preparación».', 1)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO


/* ===== Registro ===== */
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_012_F3-B3.3_agendar')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_012_F3-B3.3_agendar', N'B3.3', N'Agendar pedido: vaciar lo pedido del carrito, pedidos recientes, comprobante y aviso de privacidad.');
GO
