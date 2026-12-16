/* 2026-12-16_007_F2-B2.6_promociones.sql · F2/B2.6 · 2026-12-16
   Promociones y paquetes: tablas catalog.Promotions/PromotionItems/Bundles/BundleItems, funciones del precio vigente,
   lectores (tarjetas, aside, cotización, precios para F3), guardado (B2.7) y columnas de promoción en los SPs de elementos.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== catalog: promociones y paquetes (F2/B2.6) ===== */

-- catalog.Promotions: descuento en porcentaje (redondeado a pesos enteros) o precio final fijo, con vigencia opcional (UTC).
-- Scope: Category (toda la categoría) | Items (los de catalog.PromotionItems). Si un elemento cae en dos, gana el precio más bajo.
-- ThemeKey: enlace preparado a un tema de colores (A-018); aún no se usa.
IF OBJECT_ID(N'catalog.Promotions', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.Promotions
    (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Promotions PRIMARY KEY,
        CategoryId    INT            NOT NULL CONSTRAINT FK_Promotions_Categories REFERENCES catalog.Categories (Id),
        Name          NVARCHAR(120)  NOT NULL,
        Description   NVARCHAR(300)  NULL,
        DiscountType  NVARCHAR(10)   NOT NULL CONSTRAINT CK_Promotions_DiscountType CHECK (DiscountType IN (N'Percent', N'FixedPrice')),
        DiscountValue DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Promotions_DiscountValue CHECK (DiscountValue > 0),
        Scope         NVARCHAR(10)   NOT NULL CONSTRAINT CK_Promotions_Scope CHECK (Scope IN (N'Category', N'Items')),
        StartsAt      DATETIME2(0)   NULL,
        EndsAt        DATETIME2(0)   NULL,
        ThemeKey      NVARCHAR(50)   NULL,
        IsActive      BIT            NOT NULL CONSTRAINT DF_Promotions_IsActive DEFAULT 1,
        CreatedAt     DATETIME2(3)   NOT NULL CONSTRAINT DF_Promotions_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy     INT            NULL,
        UpdatedAt     DATETIME2(3)   NULL,
        UpdatedBy     INT            NULL,
        CONSTRAINT CK_Promotions_Percent CHECK (DiscountType = N'FixedPrice' OR DiscountValue < 100),
        CONSTRAINT CK_Promotions_Dates CHECK (StartsAt IS NULL OR EndsAt IS NULL OR EndsAt > StartsAt)
    );
    CREATE INDEX IX_Promotions_Category ON catalog.Promotions (CategoryId, IsActive);
END
GO

-- catalog.PromotionItems: elementos de una promoción con Scope = Items (de la misma categoría).
IF OBJECT_ID(N'catalog.PromotionItems', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.PromotionItems
    (
        PromotionId INT NOT NULL CONSTRAINT FK_PromotionItems_Promotions REFERENCES catalog.Promotions (Id),
        ItemId      INT NOT NULL CONSTRAINT FK_PromotionItems_Items REFERENCES catalog.Items (Id),
        CONSTRAINT PK_PromotionItems PRIMARY KEY (PromotionId, ItemId)
    );
    CREATE INDEX IX_PromotionItems_Item ON catalog.PromotionItems (ItemId);
END
GO

-- catalog.Bundles: «Elige N de esta categoría por $X». Entran los elementos con precio (todos o los de catalog.BundleItems).
-- El ahorro se calcula sobre los precios normales (sin promociones, decisión B2.6 7A).
IF OBJECT_ID(N'catalog.Bundles', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.Bundles
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Bundles PRIMARY KEY,
        CategoryId  INT            NOT NULL CONSTRAINT FK_Bundles_Categories REFERENCES catalog.Categories (Id),
        Name        NVARCHAR(120)  NOT NULL,
        Slug        NVARCHAR(100)  NOT NULL,
        Description NVARCHAR(300)  NULL,
        ItemCount   INT            NOT NULL CONSTRAINT CK_Bundles_ItemCount CHECK (ItemCount BETWEEN 2 AND 20),
        Price       DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Bundles_Price CHECK (Price > 0),
        Scope       NVARCHAR(10)   NOT NULL CONSTRAINT CK_Bundles_Scope CHECK (Scope IN (N'Category', N'Items')),
        StartsAt    DATETIME2(0)   NULL,
        EndsAt      DATETIME2(0)   NULL,
        SortOrder   INT            NOT NULL CONSTRAINT DF_Bundles_SortOrder DEFAULT 0,
        IsActive    BIT            NOT NULL CONSTRAINT DF_Bundles_IsActive DEFAULT 1,
        CreatedAt   DATETIME2(3)   NOT NULL CONSTRAINT DF_Bundles_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy   INT            NULL,
        UpdatedAt   DATETIME2(3)   NULL,
        UpdatedBy   INT            NULL,
        CONSTRAINT UQ_Bundles_Slug UNIQUE (CategoryId, Slug),
        CONSTRAINT CK_Bundles_Slug CHECK (Slug NOT LIKE N'%[^a-z0-9-]%' AND LEN(Slug) > 0),
        CONSTRAINT CK_Bundles_Dates CHECK (StartsAt IS NULL OR EndsAt IS NULL OR EndsAt > StartsAt)
    );
END
GO

-- catalog.BundleItems: elementos elegibles de un paquete con Scope = Items.
IF OBJECT_ID(N'catalog.BundleItems', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.BundleItems
    (
        BundleId INT NOT NULL CONSTRAINT FK_BundleItems_Bundles REFERENCES catalog.Bundles (Id),
        ItemId   INT NOT NULL CONSTRAINT FK_BundleItems_Items REFERENCES catalog.Items (Id),
        CONSTRAINT PK_BundleItems PRIMARY KEY (BundleId, ItemId)
    );
    CREATE INDEX IX_BundleItems_Item ON catalog.BundleItems (ItemId);
END
GO

/* ===== Funciones y procedimientos ===== */

/* catalog.tvf_PromotionPrice · F2/B2.6 · 2026-12-16
   Precio con una promoción: porcentaje redondeado a pesos enteros (decisión 2A) o precio final fijo. */
CREATE OR ALTER FUNCTION catalog.tvf_PromotionPrice
(
    @DiscountType  NVARCHAR(10),
    @DiscountValue DECIMAL(10,2),
    @Price         DECIMAL(10,2)
)
RETURNS TABLE
AS
RETURN
    SELECT CAST(CASE @DiscountType
                    WHEN N'Percent' THEN ROUND(@Price * (100 - @DiscountValue) / 100, 0)
                    ELSE @DiscountValue
                END AS DECIMAL(10,2)) AS PromoPrice;
GO

/* catalog.tvf_ItemPromotion · F2/B2.6 · 2026-12-16
   La promoción vigente que deja el precio más bajo para un elemento (decisión 3A). Nada si ninguna lo baja. */
CREATE OR ALTER FUNCTION catalog.tvf_ItemPromotion
(
    @ItemId     INT,
    @CategoryId INT,
    @Price      DECIMAL(10,2),
    @Now        DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT TOP (1) p.Id AS PromotionId, x.PromoPrice, p.EndsAt AS PromoEndsAt
    FROM catalog.Promotions p
    CROSS APPLY catalog.tvf_PromotionPrice(p.DiscountType, p.DiscountValue, @Price) x
    WHERE @Price IS NOT NULL
      AND p.CategoryId = @CategoryId
      AND p.IsActive = 1
      AND (p.StartsAt IS NULL OR p.StartsAt <= @Now)
      AND (p.EndsAt IS NULL OR p.EndsAt > @Now)
      AND (p.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id AND pi.ItemId = @ItemId))
      AND x.PromoPrice < @Price
    ORDER BY x.PromoPrice, p.EndsAt, p.Id;
GO

/* catalog.tvf_ActivePromotions · F2/B2.6 · 2026-12-16
   Promociones vigentes (de una categoría o de todas) con los elementos que rebajan y el mayor porcentaje. */
CREATE OR ALTER FUNCTION catalog.tvf_ActivePromotions
(
    @CategoryId INT,
    @Now        DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT p.Id, p.CategoryId, p.Name, p.Description, p.DiscountType, p.DiscountValue, p.Scope,
           p.StartsAt, p.EndsAt, p.ThemeKey, s.ItemCount, s.MaxPercent
    FROM catalog.Promotions p
    CROSS APPLY (SELECT COUNT(*) AS ItemCount,
                        MAX(CAST(ROUND((i.Price - x.PromoPrice) * 100 / i.Price, 0) AS INT)) AS MaxPercent
                 FROM catalog.Items i
                 CROSS APPLY catalog.tvf_PromotionPrice(p.DiscountType, p.DiscountValue, i.Price) x
                 WHERE i.CategoryId = p.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price > 0
                   AND x.PromoPrice < i.Price
                   AND (p.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id AND pi.ItemId = i.Id))) s
    WHERE (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
      AND p.IsActive = 1
      AND (p.StartsAt IS NULL OR p.StartsAt <= @Now)
      AND (p.EndsAt IS NULL OR p.EndsAt > @Now)
      AND s.ItemCount > 0;
GO

/* catalog.tvf_ActiveBundles · F2/B2.6 · 2026-12-16
   Paquetes vigentes de una categoría con sus elementos elegibles y la suma normal de los N más caros (ahorro máximo). */
CREATE OR ALTER FUNCTION catalog.tvf_ActiveBundles
(
    @CategoryId INT,
    @Now        DATETIME2(3)
)
RETURNS TABLE
AS
RETURN
    SELECT b.Id, b.CategoryId, b.Name, b.Slug, b.Description, b.ItemCount, b.Price, b.Scope, b.StartsAt, b.EndsAt, b.SortOrder,
           e.EligibleCount, m.MaxNormalTotal
    FROM catalog.Bundles b
    CROSS APPLY (SELECT COUNT(*) AS EligibleCount
                 FROM catalog.Items i
                 WHERE i.CategoryId = b.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0
                   AND (b.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = i.Id))) e
    CROSS APPLY (SELECT SUM(t.Price) AS MaxNormalTotal
                 FROM (SELECT TOP (b.ItemCount) i.Price
                       FROM catalog.Items i
                       WHERE i.CategoryId = b.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0
                         AND (b.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = i.Id))
                       ORDER BY i.Price DESC) t) m
    WHERE b.CategoryId = @CategoryId
      AND b.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now)
      AND (b.EndsAt IS NULL OR b.EndsAt > @Now)
      AND e.EligibleCount >= b.ItemCount;
GO

/* catalog.usp_Items_GetPaged · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Elementos activos de una categoría, paginados (OFFSET/FETCH) con orden estable.
   - @Search: nombre, descripción corta o cualquier valor de atributo; sin acentos ni mayúsculas (decisión 4).
   - @Filters: JSON [{"key":"genre","values":["Drama","Comedia"]}] → OR dentro de una clave, AND entre claves.
   - @OnlyCollections / @OnlyFeatured: acciones Collections y destacados.
   - @Sort: Name (por defecto) | Newest (por @SortAttributeKey numérico o fecha de alta) | Popular (pedidos, destacados).
   - @OnlyPromotions: solo elementos con una promoción vigente (botón Promociones, B2.6).
   - @BundleSlug: solo los elementos elegibles de un paquete vigente (modo armado, B2.6); si no existe, ninguno.
   Cada fila trae TotalCount (total con los mismos filtros). Con PromoPrice/PromotionId/PromoEndsAt de la mejor promoción. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPaged
    @CategoryId      INT,
    @Search          NVARCHAR(100) = NULL,
    @Filters         NVARCHAR(MAX) = NULL,
    @OnlyCollections BIT = 0,
    @OnlyFeatured    BIT = 0,
    @Sort            NVARCHAR(10) = N'Name',
    @SortAttributeKey NVARCHAR(50) = NULL,
    @OnlyPromotions  BIT = 0,
    @BundleSlug      NVARCHAR(100) = NULL,
    @Page            INT = 1,
    @PageSize        INT = 24
AS
BEGIN
    SET NOCOUNT ON;

    IF @Page < 1 OR @PageSize NOT BETWEEN 1 AND 100 OR @Sort NOT IN (N'Name', N'Newest', N'Popular')
        THROW 50002, N'Parámetros de paginación u orden no válidos.', 1;
    IF @Filters IS NOT NULL AND ISJSON(@Filters) = 0
        THROW 50002, N'Filtros no válidos.', 1;

    -- Texto de búsqueda con comodines escapados ([ % _).
    DECLARE @Pattern NVARCHAR(210) = NULL;
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    IF @Search IS NOT NULL
        SET @Pattern = N'%' + REPLACE(REPLACE(REPLACE(@Search, N'[', N'[[]'), N'%', N'[%]'), N'_', N'[_]') + N'%';

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @BundleId INT = NULL, @BundleScope NVARCHAR(10) = NULL;
    IF @BundleSlug IS NOT NULL
        SELECT @BundleId = b.Id, @BundleScope = b.Scope
        FROM catalog.Bundles b
        WHERE b.CategoryId = @CategoryId AND b.Slug = @BundleSlug AND b.IsActive = 1
          AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now);

    SELECT i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest,
           i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt,
           COUNT(*) OVER () AS TotalCount
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    OUTER APPLY (SELECT MAX(TRY_CAST(v.Value AS INT)) AS SortValue
                 FROM catalog.ItemAttributeValues v
                 JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
                 WHERE @Sort = N'Newest' AND @SortAttributeKey IS NOT NULL
                   AND v.ItemId = i.Id AND a.[Key] = @SortAttributeKey) s
    WHERE i.CategoryId = @CategoryId
      AND i.IsActive = 1
      AND (@OnlyCollections = 0 OR i.IsCollection = 1)
      AND (@OnlyFeatured = 0 OR i.IsFeatured = 1)
      AND (@OnlyPromotions = 0 OR pr.PromotionId IS NOT NULL)
      AND (@BundleSlug IS NULL OR (@BundleId IS NOT NULL AND i.IsPriceOnRequest = 0
           AND (@BundleScope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = @BundleId AND bi.ItemId = i.Id))))
      AND (@Pattern IS NULL
           OR i.Name COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI
           OR i.ShortDescription COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI
           OR EXISTS (SELECT 1 FROM catalog.ItemAttributeValues v
                      WHERE v.ItemId = i.Id
                        AND v.Value COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI))
      -- División relacional: no queda ninguna clave del filtro sin un valor que coincida.
      AND (@Filters IS NULL OR NOT EXISTS (
            SELECT 1
            FROM OPENJSON(@Filters) WITH ([key] NVARCHAR(50) '$.key', [values] NVARCHAR(MAX) '$.values' AS JSON) f
            WHERE NOT EXISTS (
                SELECT 1
                FROM catalog.ItemAttributeValues v
                JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
                WHERE v.ItemId = i.Id
                  AND a.[Key] = f.[key]
                  AND v.Value IN (SELECT j.value FROM OPENJSON(f.[values]) j))))
    ORDER BY
        CASE WHEN @Sort = N'Popular' THEN i.OrderCount END DESC,
        CASE WHEN @Sort = N'Popular' THEN CAST(i.IsFeatured AS INT) END DESC,
        CASE WHEN @Sort = N'Newest' THEN s.SortValue END DESC,
        CASE WHEN @Sort = N'Newest' THEN i.CreatedAt END DESC,
        i.Name, i.Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;
END
GO

/* catalog.usp_Items_GetRecommended · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Elementos destacados al azar de una categoría (acción Recommend). Si no hay destacados, cualquiera activo. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetRecommended
    @CategoryId INT,
    @Count      INT = 3
AS
BEGIN
    SET NOCOUNT ON;
    IF @Count NOT BETWEEN 1 AND 24 THROW 50002, N'Cantidad no válida.', 1;

    SELECT TOP (@Count) i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest,
           i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt, 0 AS TotalCount
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE i.CategoryId = @CategoryId AND i.IsActive = 1
    ORDER BY i.IsFeatured DESC, NEWID();
END
GO

/* catalog.usp_Items_GetBySlug · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Detalle de un elemento activo por categoría y slug (panel de detalle, B2.5). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetBySlug
    @CategorySlug NVARCHAR(100),
    @ItemSlug     NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE c.Slug = @CategorySlug AND i.Slug = @ItemSlug AND i.IsActive = 1 AND c.IsActive = 1;
END
GO

/* catalog.usp_Items_GetById · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Un elemento por Id, activo o no (administración). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE i.Id = @Id;
END
GO

/* catalog.usp_Promotions_GetActiveByCategory · F2/B2.6 · 2026-12-16
   Promociones vigentes de una categoría (tarjeta «Promociones»), las que terminan antes primero. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetActiveByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, Name, Description, DiscountType, DiscountValue, Scope, StartsAt, EndsAt, ThemeKey, ItemCount, MaxPercent
    FROM catalog.tvf_ActivePromotions(@CategoryId, SYSUTCDATETIME())
    ORDER BY CASE WHEN EndsAt IS NULL THEN 1 ELSE 0 END, EndsAt, MaxPercent DESC, Id;
END
GO

/* catalog.usp_Promotions_GetHighlighted · F2/B2.6 · 2026-12-16
   La promoción vigente para el aside del Inicio: de una categoría activa con el botón Promociones encendido;
   primero la que termina antes y, a igualdad, la de mayor descuento. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetHighlighted
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (1) p.Id, p.CategoryId, c.Slug AS CategorySlug, c.Name AS CategoryName, p.Name, p.Description,
           p.DiscountType, p.DiscountValue, p.Scope, p.StartsAt, p.EndsAt, p.ThemeKey, p.ItemCount, p.MaxPercent
    FROM catalog.tvf_ActivePromotions(NULL, SYSUTCDATETIME()) p
    JOIN catalog.Categories c ON c.Id = p.CategoryId AND c.IsActive = 1
    WHERE EXISTS (SELECT 1
                  FROM catalog.CategoryActions a
                  JOIN catalog.ActionTypes t ON t.Id = a.ActionTypeId
                  WHERE a.CategoryId = c.Id AND a.IsEnabled = 1 AND t.Code = N'Promotions')
    ORDER BY CASE WHEN p.EndsAt IS NULL THEN 1 ELSE 0 END, p.EndsAt, p.MaxPercent DESC, p.Id;
END
GO

/* catalog.usp_Bundles_GetActiveByCategory · F2/B2.6 · 2026-12-16
   Paquetes vigentes con suficientes elementos elegibles, en su orden. MaxNormalTotal − Price = ahorro máximo. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_GetActiveByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, Name, Slug, Description, ItemCount, Price, Scope, StartsAt, EndsAt, SortOrder, EligibleCount, MaxNormalTotal
    FROM catalog.tvf_ActiveBundles(@CategoryId, SYSUTCDATETIME())
    ORDER BY SortOrder, Name, Id;
END
GO

/* catalog.usp_Bundles_Quote · F2/B2.6 · 2026-12-16
   Cotiza un paquete vigente con los slugs elegidos (JSON ["a","b"]): exactamente N, sin repetidos y todos elegibles.
   No existe o no está vigente → 50001; selección no válida → 50002. Devuelve la suma normal y el ahorro (puede ser ≤ 0). */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_Quote
    @CategoryId INT,
    @BundleSlug NVARCHAR(100),
    @ItemSlugs  NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @BundleId INT, @Count INT, @Price DECIMAL(10,2), @Scope NVARCHAR(10), @Name NVARCHAR(120);
    SELECT @BundleId = b.Id, @Count = b.ItemCount, @Price = b.Price, @Scope = b.Scope, @Name = b.Name
    FROM catalog.Bundles b
    WHERE b.CategoryId = @CategoryId AND b.Slug = @BundleSlug AND b.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now);
    IF @BundleId IS NULL THROW 50001, N'El paquete no existe o ya no está vigente.', 1;
    IF @ItemSlugs IS NULL OR ISJSON(@ItemSlugs) = 0 THROW 50002, N'Selección no válida.', 1;

    DECLARE @Selected TABLE (Slug NVARCHAR(200) NOT NULL PRIMARY KEY);
    INSERT INTO @Selected (Slug) SELECT DISTINCT CAST(value AS NVARCHAR(200)) FROM OPENJSON(@ItemSlugs) WHERE type = 1;
    IF (SELECT COUNT(*) FROM OPENJSON(@ItemSlugs)) <> (SELECT COUNT(*) FROM @Selected)
        THROW 50002, N'Hay elementos repetidos o no válidos.', 1;
    IF (SELECT COUNT(*) FROM @Selected) <> @Count
    BEGIN
        DECLARE @Message NVARCHAR(200) = CONCAT(N'Este paquete lleva exactamente ', @Count, N' elementos.');
        THROW 50002, @Message, 1;
    END

    DECLARE @Items TABLE (Id INT NOT NULL, Price DECIMAL(10,2) NOT NULL);
    INSERT INTO @Items (Id, Price)
    SELECT i.Id, i.Price
    FROM @Selected s
    JOIN catalog.Items i ON i.CategoryId = @CategoryId AND i.Slug = s.Slug
    WHERE i.IsActive = 1 AND i.IsPriceOnRequest = 0
      AND (@Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = @BundleId AND bi.ItemId = i.Id));
    IF (SELECT COUNT(*) FROM @Items) <> @Count THROW 50002, N'Algún elemento no entra en este paquete.', 1;

    SELECT @BundleId AS BundleId, @Name AS Name, @Count AS ItemCount, @Price AS Price,
           SUM(Price) AS NormalTotal, SUM(Price) - @Price AS Savings
    FROM @Items;
END
GO

/* catalog.usp_Items_GetPrices · F2/B2.6 · 2026-12-16
   Precio normal y vigente de varios elementos (JSON [1,2,3]); F3 lo usa para congelar el precio del pedido. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPrices
    @ItemIds NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;
    IF @ItemIds IS NULL OR ISJSON(@ItemIds) = 0 THROW 50002, N'Lista de elementos no válida.', 1;
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    SELECT i.Id, i.CategoryId, i.Price, i.IsPriceOnRequest, i.IsActive, pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    WHERE i.Id IN (SELECT TRY_CAST(value AS INT) FROM OPENJSON(@ItemIds))
    ORDER BY i.Id;
END
GO

/* catalog.usp_Promotions_Save · F2/B2.6 · 2026-12-16
   Crea (@Id NULL) o actualiza una promoción. @ItemIds: JSON [1,2] con Scope = Items (elementos con precio de la categoría).
   No existe → 50001; datos no válidos → 50002. Devuelve el Id. B2.7 pondrá la pantalla. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_Save
    @Id            INT = NULL,
    @CategoryId    INT,
    @Name          NVARCHAR(120),
    @Description   NVARCHAR(300) = NULL,
    @DiscountType  NVARCHAR(10),
    @DiscountValue DECIMAL(10,2),
    @Scope         NVARCHAR(10),
    @StartsAt      DATETIME2(0) = NULL,
    @EndsAt        DATETIME2(0) = NULL,
    @ThemeKey      NVARCHAR(50) = NULL,
    @IsActive      BIT = 1,
    @ItemIds       NVARCHAR(MAX) = NULL,
    @UserId        INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF @Id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Promotions WHERE Id = @Id AND CategoryId = @CategoryId)
        THROW 50001, N'La promoción no existe.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Name, N'')))) = 0 THROW 50002, N'La promoción necesita un nombre.', 1;
    IF @DiscountType NOT IN (N'Percent', N'FixedPrice') OR @Scope NOT IN (N'Category', N'Items')
       OR @DiscountValue IS NULL OR @DiscountValue <= 0 OR (@DiscountType = N'Percent' AND @DiscountValue >= 100)
        THROW 50002, N'Descuento o alcance no válido.', 1;
    IF @StartsAt IS NOT NULL AND @EndsAt IS NOT NULL AND @EndsAt <= @StartsAt THROW 50002, N'La vigencia termina antes de empezar.', 1;

    DECLARE @Items TABLE (ItemId INT NOT NULL PRIMARY KEY);
    IF @Scope = N'Items'
    BEGIN
        IF @ItemIds IS NULL OR ISJSON(@ItemIds) = 0 THROW 50002, N'Elige los elementos de la promoción.', 1;
        INSERT INTO @Items (ItemId) SELECT DISTINCT TRY_CAST(value AS INT) FROM OPENJSON(@ItemIds) WHERE TRY_CAST(value AS INT) IS NOT NULL;
        IF NOT EXISTS (SELECT 1 FROM @Items) THROW 50002, N'Elige los elementos de la promoción.', 1;
        IF EXISTS (SELECT 1 FROM @Items s LEFT JOIN catalog.Items i ON i.Id = s.ItemId AND i.CategoryId = @CategoryId AND i.IsPriceOnRequest = 0
                   WHERE i.Id IS NULL)
            THROW 50002, N'Algún elemento no es de la categoría o no tiene precio.', 1;
    END

    BEGIN TRANSACTION;
    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope, StartsAt, EndsAt, ThemeKey, IsActive, CreatedBy)
        VALUES (@CategoryId, LTRIM(RTRIM(@Name)), @Description, @DiscountType, @DiscountValue, @Scope, @StartsAt, @EndsAt, @ThemeKey, @IsActive, @UserId);
        SET @Id = SCOPE_IDENTITY();
    END
    ELSE
        UPDATE catalog.Promotions
        SET Name = LTRIM(RTRIM(@Name)), Description = @Description, DiscountType = @DiscountType, DiscountValue = @DiscountValue,
            Scope = @Scope, StartsAt = @StartsAt, EndsAt = @EndsAt, ThemeKey = @ThemeKey, IsActive = @IsActive,
            UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id;

    DELETE FROM catalog.PromotionItems WHERE PromotionId = @Id;
    INSERT INTO catalog.PromotionItems (PromotionId, ItemId) SELECT @Id, ItemId FROM @Items;
    COMMIT TRANSACTION;

    SELECT @Id AS Id;
END
GO

/* catalog.usp_Bundles_Save · F2/B2.6 · 2026-12-16
   Crea (@Id NULL) o actualiza un paquete. @ItemIds: JSON [1,2] con Scope = Items (al menos N elementos con precio).
   No existe → 50001; datos no válidos → 50002; slug repetido → 50004. Devuelve el Id. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_Save
    @Id          INT = NULL,
    @CategoryId  INT,
    @Name        NVARCHAR(120),
    @Slug        NVARCHAR(100),
    @Description NVARCHAR(300) = NULL,
    @ItemCount   INT,
    @Price       DECIMAL(10,2),
    @Scope       NVARCHAR(10),
    @StartsAt    DATETIME2(0) = NULL,
    @EndsAt      DATETIME2(0) = NULL,
    @SortOrder   INT = 0,
    @IsActive    BIT = 1,
    @ItemIds     NVARCHAR(MAX) = NULL,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF @Id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Bundles WHERE Id = @Id AND CategoryId = @CategoryId)
        THROW 50001, N'El paquete no existe.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Name, N'')))) = 0 OR @Slug IS NULL OR LEN(@Slug) = 0 OR @Slug LIKE N'%[^a-z0-9-]%'
        THROW 50002, N'Nombre o slug no válido.', 1;
    IF @ItemCount IS NULL OR @ItemCount NOT BETWEEN 2 AND 20 OR @Price IS NULL OR @Price <= 0 OR @Scope NOT IN (N'Category', N'Items')
        THROW 50002, N'Cantidad, precio o alcance no válido.', 1;
    IF @StartsAt IS NOT NULL AND @EndsAt IS NOT NULL AND @EndsAt <= @StartsAt THROW 50002, N'La vigencia termina antes de empezar.', 1;
    IF EXISTS (SELECT 1 FROM catalog.Bundles WHERE CategoryId = @CategoryId AND Slug = @Slug AND (@Id IS NULL OR Id <> @Id))
        THROW 50004, N'Ya existe un paquete con ese slug en la categoría.', 1;

    DECLARE @Items TABLE (ItemId INT NOT NULL PRIMARY KEY);
    IF @Scope = N'Items'
    BEGIN
        IF @ItemIds IS NULL OR ISJSON(@ItemIds) = 0 THROW 50002, N'Elige los elementos del paquete.', 1;
        INSERT INTO @Items (ItemId) SELECT DISTINCT TRY_CAST(value AS INT) FROM OPENJSON(@ItemIds) WHERE TRY_CAST(value AS INT) IS NOT NULL;
        IF (SELECT COUNT(*) FROM @Items) < @ItemCount THROW 50002, N'El paquete necesita al menos tantos elementos como los que se eligen.', 1;
        IF EXISTS (SELECT 1 FROM @Items s LEFT JOIN catalog.Items i ON i.Id = s.ItemId AND i.CategoryId = @CategoryId AND i.IsPriceOnRequest = 0
                   WHERE i.Id IS NULL)
            THROW 50002, N'Algún elemento no es de la categoría o no tiene precio.', 1;
    END

    BEGIN TRANSACTION;
    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Bundles (CategoryId, Name, Slug, Description, ItemCount, Price, Scope, StartsAt, EndsAt, SortOrder, IsActive, CreatedBy)
        VALUES (@CategoryId, LTRIM(RTRIM(@Name)), @Slug, @Description, @ItemCount, @Price, @Scope, @StartsAt, @EndsAt, @SortOrder, @IsActive, @UserId);
        SET @Id = SCOPE_IDENTITY();
    END
    ELSE
        UPDATE catalog.Bundles
        SET Name = LTRIM(RTRIM(@Name)), Slug = @Slug, Description = @Description, ItemCount = @ItemCount, Price = @Price, Scope = @Scope,
            StartsAt = @StartsAt, EndsAt = @EndsAt, SortOrder = @SortOrder, IsActive = @IsActive,
            UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id;

    DELETE FROM catalog.BundleItems WHERE BundleId = @Id;
    INSERT INTO catalog.BundleItems (BundleId, ItemId) SELECT @Id, ItemId FROM @Items;
    COMMIT TRANSACTION;

    SELECT @Id AS Id;
END
GO

/* catalog.usp_Catalog_DeleteDev · F2/B2.1 · 2026-12-15 · actualizado F2/B2.6 · 2026-12-16
   Borra físicamente una categoría __dev__ (creada por checks o pruebas) con todo su contenido.
   Solo actúa si el slug empieza con "dev-" (equivalente a __dev__ en slugs). */
CREATE OR ALTER PROCEDURE catalog.usp_Catalog_DeleteDev
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId AND Slug LIKE N'dev-%')
        THROW 50005, N'Solo se pueden borrar categorías de prueba (dev-).', 1;

    BEGIN TRANSACTION;
    DELETE pi FROM catalog.PromotionItems pi JOIN catalog.Promotions p ON p.Id = pi.PromotionId WHERE p.CategoryId = @CategoryId;
    DELETE FROM catalog.Promotions WHERE CategoryId = @CategoryId;
    DELETE bi FROM catalog.BundleItems bi JOIN catalog.Bundles b ON b.Id = bi.BundleId WHERE b.CategoryId = @CategoryId;
    DELETE FROM catalog.Bundles WHERE CategoryId = @CategoryId;
    DELETE v FROM catalog.ItemAttributeValues v JOIN catalog.Items i ON i.Id = v.ItemId WHERE i.CategoryId = @CategoryId;
    DELETE FROM catalog.Items WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.CategoryActions WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.Categories WHERE Id = @CategoryId;
    COMMIT TRANSACTION;
END
GO

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_007_F2-B2.6_promociones')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_007_F2-B2.6_promociones', N'B2.6', N'Promociones y paquetes (tablas, precio vigente y SPs).');
GO
