/* 2026-12-16_011_F3-B3.2_carrito.sql · F3/B3.2 · 2026-12-16
   Carrito (decisiones 1A–7A) sobre las tablas de B3.1:
   - el carrito de invitado vence a los 30 días sin actividad; los vencidos se borran al crear uno nuevo (1A);
   - precios y disponibilidad se calculan al leer, con las mismas reglas que sales.usp_Orders_Create;
   - un elemento entra una sola vez: un paquete absorbe al elemento suelto que incluye; un elemento de un paquete no entra suelto (4A);
   - lo que deja de estar disponible queda marcado y no cuenta (5A); al iniciar sesión se combinan los carritos (6A);
   - «Cambiar selección» reemplaza la línea del paquete (7A). Máximo 50 líneas.
   - Carts.UserId pasa a ON DELETE CASCADE: el carrito es desechable y no debe impedir borrar un usuario de prueba.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Tablas ===== */

-- Carrito de un usuario: se borra con el usuario (antes, sin acción).
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Carts_Users' AND delete_referential_action = 0)
BEGIN
    ALTER TABLE sales.Carts DROP CONSTRAINT FK_Carts_Users;
    ALTER TABLE sales.Carts ADD CONSTRAINT FK_Carts_Users FOREIGN KEY (UserId) REFERENCES auth.Users (Id) ON DELETE CASCADE;
END
GO


/* ===== Funciones ===== */

/* sales.tvf_CartOf · F3/B3.2 · 2026-12-16
   El carrito vigente de un usuario o de un invitado (este, solo si tuvo actividad en los últimos 30 días). */
CREATE OR ALTER FUNCTION sales.tvf_CartOf
(
    @AnonymousId UNIQUEIDENTIFIER,
    @UserId      INT,
    @Now         DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT c.Id, c.UpdatedAt
    FROM sales.Carts c
    WHERE (@UserId IS NOT NULL AND c.UserId = @UserId)
       OR (@UserId IS NULL AND @AnonymousId IS NOT NULL AND c.AnonymousId = @AnonymousId AND c.UserId IS NULL
           AND c.UpdatedAt >= DATEADD(DAY, -30, @Now));
GO

/* sales.tvf_CartLines · F3/B3.2 · 2026-12-16
   Líneas de un carrito con precio vigente y disponibilidad, con las reglas de sales.usp_Orders_Create:
   - elemento: activo, de categoría activa, con precio; precio final = mejor promoción vigente;
   - paquete: activo y vigente, de categoría activa, con exactamente N componentes disponibles y elegibles; precio del paquete;
     NormalPrice = suma de los precios normales de sus componentes (así el subtotal coincide con el del pedido). */
CREATE OR ALTER FUNCTION sales.tvf_CartLines
(
    @CartId INT,
    @Now    DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT ci.Id AS CartItemId, ci.ItemId, CAST(NULL AS INT) AS BundleId, i.Name, i.Slug, c.Slug AS CategorySlug, c.Name AS CategoryName,
           i.ImagePath, CAST(NULL AS INT) AS ItemCount, i.Price AS NormalPrice, COALESCE(pr.PromoPrice, i.Price) AS UnitPrice,
           p.Name AS PromotionName, i.DeliveryType,
           CAST(CASE WHEN i.IsActive = 1 AND c.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsAvailable,
           ci.CreatedAt
    FROM sales.CartItems ci
    JOIN catalog.Items i ON i.Id = ci.ItemId
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    LEFT JOIN catalog.Promotions p ON p.Id = pr.PromotionId
    WHERE ci.CartId = @CartId AND ci.ItemId IS NOT NULL
    UNION ALL
    SELECT ci.Id, NULL, b.Id, b.Name, b.Slug, c.Slug, c.Name,
           NULL, b.ItemCount, comp.NormalPrice, b.Price, NULL, NULL,
           CAST(CASE WHEN b.IsActive = 1 AND c.IsActive = 1
                      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now)
                      AND comp.Total = b.ItemCount AND comp.Eligible = b.ItemCount THEN 1 ELSE 0 END AS BIT),
           ci.CreatedAt
    FROM sales.CartItems ci
    JOIN catalog.Bundles b ON b.Id = ci.BundleId
    JOIN catalog.Categories c ON c.Id = b.CategoryId
    CROSS APPLY (
        SELECT COUNT(*) AS Total, SUM(i.Price) AS NormalPrice,
               SUM(CASE WHEN i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL AND i.CategoryId = bb.CategoryId
                         AND (bb.Scope = N'Category' OR bi.ItemId IS NOT NULL)
                        THEN 1 ELSE 0 END) AS Eligible
        FROM sales.CartItemComponents cc
        JOIN catalog.Bundles bb ON bb.Id = ci.BundleId
        JOIN catalog.Items i ON i.Id = cc.ItemId
        LEFT JOIN catalog.BundleItems bi ON bi.BundleId = bb.Id AND bi.ItemId = i.Id
        WHERE cc.CartItemId = ci.Id
    ) comp
    WHERE ci.CartId = @CartId AND ci.BundleId IS NOT NULL;
GO


/* ===== Procedimientos ===== */

/* sales.usp_Cart_Ensure · F3/B3.2 · 2026-12-16
   Uso interno: devuelve el carrito vigente o lo crea. Al crear uno de invitado borra hasta 200 carritos de invitado vencidos (1A). */
CREATE OR ALTER PROCEDURE sales.usp_Cart_Ensure
    @AnonymousId UNIQUEIDENTIFIER,
    @UserId      INT,
    @CartId      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @UserId IS NULL AND @AnonymousId IS NULL THROW 50002, N'No se pudo identificar el carrito.', 1;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();

    SELECT @CartId = Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now);
    IF @CartId IS NOT NULL RETURN;

    IF @UserId IS NULL
    BEGIN
        -- El propio carrito vencido (si lo hay) y otros vencidos: sin tareas programadas en el hosting.
        DELETE TOP (200) FROM sales.Carts WHERE UserId IS NULL AND UpdatedAt < DATEADD(DAY, -30, @Now);
        DELETE FROM sales.Carts WHERE AnonymousId = @AnonymousId AND UserId IS NULL;
    END

    BEGIN TRY
        INSERT INTO sales.Carts (AnonymousId, UserId, CreatedAt, UpdatedAt)
        VALUES (CASE WHEN @UserId IS NULL THEN @AnonymousId END, @UserId, @Now, @Now);
        SET @CartId = SCOPE_IDENTITY();
    END TRY
    BEGIN CATCH
        -- Dos peticiones a la vez: la otra lo creó primero.
        IF ERROR_NUMBER() NOT IN (2601, 2627) THROW;
        SELECT @CartId = Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now);
    END CATCH
END
GO

/* sales.usp_Cart_Get · F3/B3.2 · 2026-12-16
   Carrito completo: (1) líneas con precio vigente y disponibilidad, en el orden en que se agregaron;
   (2) componentes de los paquetes con su precio normal. Sin carrito, dos conjuntos vacíos. Marca la actividad una vez al día. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_Get
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now));

    IF @CartId IS NOT NULL
        UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId AND UpdatedAt < DATEADD(DAY, -1, @Now);

    SELECT CartItemId, ItemId, BundleId, Name, Slug, CategorySlug, CategoryName, ImagePath, ItemCount,
           NormalPrice, UnitPrice, PromotionName, DeliveryType, IsAvailable, CreatedAt
    FROM sales.tvf_CartLines(@CartId, @Now)
    ORDER BY CreatedAt, CartItemId;

    SELECT cc.CartItemId, i.Id AS ItemId, i.Name, i.Slug, i.Price,
           CAST(CASE WHEN i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS IsAvailable
    FROM sales.CartItems ci
    JOIN sales.CartItemComponents cc ON cc.CartItemId = ci.Id
    JOIN catalog.Items i ON i.Id = cc.ItemId
    WHERE ci.CartId = @CartId
    ORDER BY cc.CartItemId, i.Name, i.Id;
END
GO

/* sales.usp_Cart_GetSummary · F3/B3.2 · 2026-12-16
   Para el indicador de la barra y el botón del detalle: (1) líneas (Id, ItemId, BundleId); (2) elementos dentro de paquetes. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_GetSummary
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, SYSUTCDATETIME()));

    SELECT Id AS CartItemId, ItemId, BundleId FROM sales.CartItems WHERE CartId = @CartId ORDER BY CreatedAt, Id;
    SELECT cc.CartItemId, cc.ItemId
    FROM sales.CartItems ci JOIN sales.CartItemComponents cc ON cc.CartItemId = ci.Id
    WHERE ci.CartId = @CartId;
END
GO

/* sales.usp_Cart_AddItem · F3/B3.2 · 2026-12-16
   Agrega un elemento suelto. Si ya estaba, no hace nada (Added = 0). 50001 no disponible; 50002 «Consultar precio» (B3.1 5A)
   o carrito lleno; 50004 si ya está dentro de un paquete del carrito (4A). */
CREATE OR ALTER PROCEDURE sales.usp_Cart_AddItem
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL,
    @ItemId      INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Name NVARCHAR(200), @OnRequest BIT;
    SELECT @Name = i.Name, @OnRequest = i.IsPriceOnRequest
    FROM catalog.Items i JOIN catalog.Categories c ON c.Id = i.CategoryId
    WHERE i.Id = @ItemId AND i.IsActive = 1 AND c.IsActive = 1;
    IF @Name IS NULL THROW 50001, N'Este servicio ya no está disponible.', 1;
    IF @OnRequest = 1 THROW 50002, N'Este servicio no tiene precio fijo: pregúntanos por él.', 1;

    DECLARE @CartId INT;
    EXEC sales.usp_Cart_Ensure @AnonymousId, @UserId, @CartId OUTPUT;

    DECLARE @CartItemId INT = (SELECT Id FROM sales.CartItems WHERE CartId = @CartId AND ItemId = @ItemId);
    IF @CartItemId IS NOT NULL
    BEGIN
        SELECT @CartItemId AS CartItemId, CAST(0 AS BIT) AS Added;
        RETURN;
    END

    DECLARE @Bundle NVARCHAR(120) = (SELECT TOP (1) b.Name FROM sales.CartItems ci
                                     JOIN sales.CartItemComponents cc ON cc.CartItemId = ci.Id
                                     JOIN catalog.Bundles b ON b.Id = ci.BundleId
                                     WHERE ci.CartId = @CartId AND cc.ItemId = @ItemId);
    IF @Bundle IS NOT NULL
    BEGIN
        DECLARE @InBundle NVARCHAR(400) = CONCAT(N'«', @Name, N'» ya está en tu paquete «', @Bundle, N'».');
        THROW 50004, @InBundle, 1;
    END
    IF (SELECT COUNT(*) FROM sales.CartItems WHERE CartId = @CartId) >= 50
        THROW 50002, N'Tu carrito llegó al máximo de 50 servicios.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    INSERT INTO sales.CartItems (CartId, ItemId, CreatedAt) VALUES (@CartId, @ItemId, @Now);
    SET @CartItemId = SCOPE_IDENTITY();
    UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;
    SELECT @CartItemId AS CartItemId, CAST(1 AS BIT) AS Added;
END
GO

/* sales.usp_Cart_AddBundle · F3/B3.2 · 2026-12-16
   Agrega un paquete con su selección (mismas reglas que catalog.usp_Bundles_Quote y además con ahorro) o, con @ReplaceCartItemId,
   cambia la selección de una línea (7A). Los elementos sueltos que el paquete incluye se quitan (4A).
   Devuelve (1) CartItemId; (2) nombres de los elementos sueltos absorbidos.
   50001 paquete no vigente o línea ajena; 50002 selección no válida o carrito lleno; 50004 un elemento ya está en otro paquete. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_AddBundle
    @AnonymousId       UNIQUEIDENTIFIER = NULL,
    @UserId            INT = NULL,
    @CategoryId        INT,
    @BundleSlug        NVARCHAR(100),
    @ItemSlugs         NVARCHAR(MAX),
    @ReplaceCartItemId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @BundleId INT, @Count INT, @Price DECIMAL(10,2), @Scope NVARCHAR(10);
    SELECT @BundleId = b.Id, @Count = b.ItemCount, @Price = b.Price, @Scope = b.Scope
    FROM catalog.Bundles b JOIN catalog.Categories c ON c.Id = b.CategoryId
    WHERE b.CategoryId = @CategoryId AND b.Slug = @BundleSlug AND b.IsActive = 1 AND c.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now);
    IF @BundleId IS NULL THROW 50001, N'Este paquete ya no está disponible.', 1;
    IF @ItemSlugs IS NULL OR ISJSON(@ItemSlugs) = 0 THROW 50002, N'Selección no válida.', 1;

    DECLARE @Selected TABLE (Slug NVARCHAR(200) NOT NULL PRIMARY KEY);
    INSERT INTO @Selected (Slug) SELECT DISTINCT CAST(value AS NVARCHAR(200)) FROM OPENJSON(@ItemSlugs) WHERE type = 1;
    IF (SELECT COUNT(*) FROM OPENJSON(@ItemSlugs)) <> (SELECT COUNT(*) FROM @Selected)
        THROW 50002, N'Hay elementos repetidos o no válidos.', 1;
    IF (SELECT COUNT(*) FROM @Selected) <> @Count
    BEGIN
        DECLARE @Exactly NVARCHAR(200) = CONCAT(N'Este paquete lleva exactamente ', @Count, N' elementos.');
        THROW 50002, @Exactly, 1;
    END

    DECLARE @Items TABLE (Id INT NOT NULL PRIMARY KEY, Name NVARCHAR(200) NOT NULL, Price DECIMAL(10,2) NOT NULL);
    INSERT INTO @Items (Id, Name, Price)
    SELECT i.Id, i.Name, i.Price
    FROM @Selected s
    JOIN catalog.Items i ON i.CategoryId = @CategoryId AND i.Slug = s.Slug
    WHERE i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL
      AND (@Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = @BundleId AND bi.ItemId = i.Id));
    IF (SELECT COUNT(*) FROM @Items) <> @Count THROW 50002, N'Algún elemento no entra en este paquete.', 1;
    IF (SELECT SUM(Price) FROM @Items) <= @Price
        THROW 50002, N'Con esta selección no ahorras: cambia alguno por uno de mayor precio.', 1;

    DECLARE @CartId INT;
    EXEC sales.usp_Cart_Ensure @AnonymousId, @UserId, @CartId OUTPUT;

    IF @ReplaceCartItemId IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sales.CartItems WHERE Id = @ReplaceCartItemId AND CartId = @CartId AND BundleId = @BundleId)
        THROW 50001, N'Ese paquete ya no está en tu carrito.', 1;

    DECLARE @Taken NVARCHAR(200) = (SELECT TOP (1) x.Name FROM @Items x
                                    JOIN sales.CartItemComponents cc ON cc.ItemId = x.Id
                                    JOIN sales.CartItems ci ON ci.Id = cc.CartItemId
                                    WHERE ci.CartId = @CartId AND ci.Id <> ISNULL(@ReplaceCartItemId, 0)
                                    ORDER BY x.Name);
    IF @Taken IS NOT NULL
    BEGIN
        DECLARE @TakenMessage NVARCHAR(400) = CONCAT(N'«', @Taken, N'» ya está en otro paquete de tu carrito.');
        THROW 50004, @TakenMessage, 1;
    END

    DECLARE @Absorbed TABLE (Name NVARCHAR(200) NOT NULL);
    DECLARE @Lines INT = (SELECT COUNT(*) FROM sales.CartItems WHERE CartId = @CartId)
                       - (SELECT COUNT(*) FROM sales.CartItems ci JOIN @Items x ON x.Id = ci.ItemId WHERE ci.CartId = @CartId)
                       + CASE WHEN @ReplaceCartItemId IS NULL THEN 1 ELSE 0 END;
    IF @Lines > 50 THROW 50002, N'Tu carrito llegó al máximo de 50 servicios.', 1;

    BEGIN TRANSACTION;
        DELETE ci OUTPUT x.Name INTO @Absorbed (Name)
        FROM sales.CartItems ci JOIN @Items x ON x.Id = ci.ItemId
        WHERE ci.CartId = @CartId;

        DECLARE @CartItemId INT = @ReplaceCartItemId;
        IF @CartItemId IS NULL
        BEGIN
            INSERT INTO sales.CartItems (CartId, BundleId, CreatedAt) VALUES (@CartId, @BundleId, @Now);
            SET @CartItemId = SCOPE_IDENTITY();
        END
        ELSE
            DELETE FROM sales.CartItemComponents WHERE CartItemId = @CartItemId;

        INSERT INTO sales.CartItemComponents (CartItemId, ItemId) SELECT @CartItemId, Id FROM @Items;
        UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;
    COMMIT TRANSACTION;

    SELECT @CartItemId AS CartItemId;
    SELECT Name FROM @Absorbed ORDER BY Name;
END
GO

/* sales.usp_Cart_RemoveLine · F3/B3.2 · 2026-12-16
   Quita una línea (elemento o paquete con sus componentes). 50001 si no está en este carrito. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_RemoveLine
    @AnonymousId UNIQUEIDENTIFIER = NULL,
    @UserId      INT = NULL,
    @CartItemId  INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @CartId INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, @UserId, @Now));

    DELETE FROM sales.CartItems WHERE Id = @CartItemId AND CartId = @CartId;
    IF @@ROWCOUNT = 0 THROW 50001, N'Ese servicio ya no está en tu carrito.', 1;
    UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @CartId;
END
GO

/* sales.usp_Cart_Merge · F3/B3.2 · 2026-12-16
   Al iniciar sesión (6A): el carrito de invitado se suma al de la cuenta y se borra.
   - Sin carrito de cuenta, el de invitado pasa a la cuenta.
   - Paquetes del invitado: entran si no comparten elementos con los paquetes de la cuenta; absorben los sueltos de la cuenta.
   - Sueltos del invitado: entran si la cuenta no los tiene (sueltos o en un paquete).
   - Si se pasa de 50 líneas, se descartan las más recientes. Devuelve el número de líneas. */
CREATE OR ALTER PROCEDURE sales.usp_Cart_Merge
    @AnonymousId UNIQUEIDENTIFIER,
    @UserId      INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @Guest INT = (SELECT Id FROM sales.tvf_CartOf(@AnonymousId, NULL, @Now));
    DECLARE @Own INT = (SELECT Id FROM sales.tvf_CartOf(NULL, @UserId, @Now));

    IF @Guest IS NOT NULL AND @Own IS NULL
        UPDATE sales.Carts SET UserId = @UserId, AnonymousId = NULL, UpdatedAt = @Now WHERE Id = @Guest;
    ELSE IF @Guest IS NOT NULL
    BEGIN
        BEGIN TRANSACTION;
            UPDATE ci SET CartId = @Own
            FROM sales.CartItems ci
            WHERE ci.CartId = @Guest AND ci.BundleId IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sales.CartItemComponents g
                              JOIN sales.CartItemComponents o ON o.ItemId = g.ItemId
                              JOIN sales.CartItems oi ON oi.Id = o.CartItemId AND oi.CartId = @Own
                              WHERE g.CartItemId = ci.Id);

            DELETE ci FROM sales.CartItems ci
            WHERE ci.CartId = @Own AND ci.ItemId IN (SELECT cc.ItemId FROM sales.CartItems b
                                                    JOIN sales.CartItemComponents cc ON cc.CartItemId = b.Id
                                                    WHERE b.CartId = @Own);

            UPDATE ci SET CartId = @Own
            FROM sales.CartItems ci
            WHERE ci.CartId = @Guest AND ci.ItemId IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM sales.CartItems o WHERE o.CartId = @Own AND o.ItemId = ci.ItemId)
              AND NOT EXISTS (SELECT 1 FROM sales.CartItems b JOIN sales.CartItemComponents cc ON cc.CartItemId = b.Id
                              WHERE b.CartId = @Own AND cc.ItemId = ci.ItemId);

            WITH Ranked AS (SELECT ROW_NUMBER() OVER (ORDER BY CreatedAt, Id) AS N FROM sales.CartItems WHERE CartId = @Own)
            DELETE FROM Ranked WHERE N > 50;
            DELETE FROM sales.Carts WHERE Id = @Guest;
            UPDATE sales.Carts SET UpdatedAt = @Now WHERE Id = @Own;
        COMMIT TRANSACTION;
    END

    SELECT COUNT(*) AS Lines FROM sales.CartItems ci JOIN sales.Carts c ON c.Id = ci.CartId WHERE c.UserId = @UserId;
END
GO


/* ===== Registro ===== */
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_011_F3-B3.2_carrito')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_011_F3-B3.2_carrito', N'B3.2', N'Carrito: precios vigentes, paquetes, combinación al iniciar sesión y limpieza de vencidos.');
GO
