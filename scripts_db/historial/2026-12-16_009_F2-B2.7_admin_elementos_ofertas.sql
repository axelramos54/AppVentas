/* 2026-12-16_009_F2-B2.7_admin_elementos_ofertas.sql · F2/B2.7 · 2026-12-16
   Administración del catálogo, entrega 2 (elementos, promociones y paquetes):
   - lista de elementos del admin (activos o no) con búsqueda, estado, filtro rápido y paginación (decisión 6A);
   - sugerencias de valores de atributo para autocompletar (5A) y lista de elementos para los selectores (10A);
   - promociones y paquetes del admin (todos, con su ahorro) y uno por Id con sus elementos;
   - guardar elementos, promociones y paquetes con @RowVersion (otro guardó antes → 50004, decisión 4A);
   - activar/desactivar promociones y paquetes, y mover paquetes.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Elementos ===== */

/* catalog.usp_Items_GetAdminPaged · F2/B2.7 · 2026-12-16
   Elementos de una categoría para el admin (activos o no), por nombre.
   @Status: All | Active | Inactive. @Filter: NoImage | OnRequest | Featured | Collection | Promotion (NULL = ninguno).
   @Search: nombre, slug o valor de atributo, sin acentos ni mayúsculas. Cada fila trae TotalCount. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetAdminPaged
    @CategoryId INT,
    @Search     NVARCHAR(100) = NULL,
    @Status     NVARCHAR(10) = N'All',
    @Filter     NVARCHAR(12) = NULL,
    @Page       INT = 1,
    @PageSize   INT = 25
AS
BEGIN
    SET NOCOUNT ON;
    IF @Page < 1 OR @PageSize NOT BETWEEN 1 AND 100 OR @Status NOT IN (N'All', N'Active', N'Inactive')
       OR (@Filter IS NOT NULL AND @Filter NOT IN (N'NoImage', N'OnRequest', N'Featured', N'Collection', N'Promotion'))
        THROW 50002, N'Parámetros de la lista no válidos.', 1;

    DECLARE @Pattern NVARCHAR(210) = NULL;
    SET @Search = NULLIF(LTRIM(RTRIM(@Search)), N'');
    IF @Search IS NOT NULL
        SET @Pattern = N'%' + REPLACE(REPLACE(REPLACE(@Search, N'[', N'[[]'), N'%', N'[%]'), N'_', N'[_]') + N'%';
    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();

    SELECT i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest, i.DeliveryType,
           i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt, ISNULL(i.UpdatedAt, i.CreatedAt) AS UpdatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt,
           COUNT(*) OVER () AS TotalCount
    FROM catalog.Items i
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    WHERE i.CategoryId = @CategoryId
      AND (@Status = N'All' OR i.IsActive = CASE @Status WHEN N'Active' THEN 1 ELSE 0 END)
      AND (@Filter IS NULL
           OR (@Filter = N'NoImage' AND i.ImagePath IS NULL)
           OR (@Filter = N'OnRequest' AND i.IsPriceOnRequest = 1)
           OR (@Filter = N'Featured' AND i.IsFeatured = 1)
           OR (@Filter = N'Collection' AND i.IsCollection = 1)
           OR (@Filter = N'Promotion' AND pr.PromotionId IS NOT NULL))
      AND (@Pattern IS NULL
           OR i.Name COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI
           OR i.Slug LIKE @Pattern
           OR EXISTS (SELECT 1 FROM catalog.ItemAttributeValues v
                      WHERE v.ItemId = i.Id
                        AND v.Value COLLATE Latin1_General_100_CI_AI LIKE @Pattern COLLATE Latin1_General_100_CI_AI))
    ORDER BY i.Name, i.Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY;
END
GO

/* catalog.usp_Items_GetById · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Un elemento por Id, activo o no (administración), con su versión de fila. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt,
           pr.PromoPrice, pr.PromotionId, pr.PromoEndsAt, i.RowVer
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, SYSUTCDATETIME()) pr
    WHERE i.Id = @Id;
END
GO

/* catalog.usp_Items_GetPickList · F2/B2.7 · 2026-12-16
   Todos los elementos de una categoría con su precio, para los selectores de promociones y paquetes. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPickList
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Name, Slug, ImagePath, Price, IsPriceOnRequest, IsActive
    FROM catalog.Items
    WHERE CategoryId = @CategoryId
    ORDER BY Name, Id;
END
GO

/* catalog.usp_ItemAttributeValues_GetSuggestions · F2/B2.7 · 2026-12-16
   Valores ya usados en los atributos de una categoría (los 200 más usados por atributo), para autocompletar. */
CREATE OR ALTER PROCEDURE catalog.usp_ItemAttributeValues_GetSuggestions
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AttributeId, Value, ItemCount
    FROM (SELECT v.AttributeId, v.Value, COUNT(*) AS ItemCount,
                 ROW_NUMBER() OVER (PARTITION BY v.AttributeId ORDER BY COUNT(*) DESC, v.Value) AS Rn
          FROM catalog.ItemAttributeValues v
          JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
          WHERE a.CategoryId = @CategoryId
          GROUP BY v.AttributeId, v.Value) s
    WHERE Rn <= 200
    ORDER BY AttributeId, Value;
END
GO

/* catalog.usp_Items_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea o actualiza un elemento con sus valores de atributo (JSON [{"key":"genre","values":["Drama"]}]).
   Slug repetido → 50004; @RowVersion distinta (otro guardó antes) → 50004; no existe → 50001. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_Save
    @Id               INT = NULL,
    @CategoryId       INT,
    @Name             NVARCHAR(200),
    @Slug             NVARCHAR(200),
    @ShortDescription NVARCHAR(300) = NULL,
    @Description      NVARCHAR(4000) = NULL,
    @Price            DECIMAL(10,2) = NULL,
    @IsPriceOnRequest BIT = 0,
    @DeliveryType     NVARCHAR(10),
    @IsCollection     BIT = 0,
    @IsFeatured       BIT = 0,
    @IsActive         BIT = 1,
    @AttributeValues  NVARCHAR(MAX) = NULL,
    @RowVersion       BINARY(8) = NULL,
    @UserId           INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@Name)), N'') IS NULL THROW 50002, N'El nombre es obligatorio.', 1;
    IF (@IsPriceOnRequest = 0 AND @Price IS NULL) OR (@IsPriceOnRequest = 1 AND @Price IS NOT NULL)
        THROW 50002, N'Indica un precio o marca «Consultar precio».', 1;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF EXISTS (SELECT 1 FROM catalog.Items WHERE CategoryId = @CategoryId AND Slug = @Slug AND Id <> ISNULL(@Id, 0))
        THROW 50004, N'Ya existe un elemento con ese slug en la categoría.', 1;
    IF @AttributeValues IS NOT NULL AND ISJSON(@AttributeValues) = 0 THROW 50002, N'Atributos no válidos.', 1;

    DECLARE @Values TABLE (AttributeId INT NULL, [Key] NVARCHAR(50), Value NVARCHAR(200), SortOrder INT);
    INSERT INTO @Values (AttributeId, [Key], Value, SortOrder)
    SELECT a.Id, f.[key], LTRIM(RTRIM(j.value)), CAST(j.[key] AS INT)
    FROM OPENJSON(@AttributeValues) WITH ([key] NVARCHAR(50) '$.key', [values] NVARCHAR(MAX) '$.values' AS JSON) f
    CROSS APPLY OPENJSON(f.[values]) j
    LEFT JOIN catalog.CategoryAttributes a ON a.CategoryId = @CategoryId AND a.[Key] = f.[key]
    WHERE NULLIF(LTRIM(RTRIM(j.value)), N'') IS NOT NULL;

    IF EXISTS (SELECT 1 FROM @Values WHERE AttributeId IS NULL)
        THROW 50002, N'Hay atributos que no pertenecen a la categoría.', 1;
    IF EXISTS (SELECT 1 FROM @Values v JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
               WHERE a.IsMultiValue = 0 GROUP BY v.AttributeId HAVING COUNT(*) > 1)
        THROW 50002, N'Un atributo de un solo valor recibió varios.', 1;

    BEGIN TRANSACTION;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Items (CategoryId, Name, Slug, ShortDescription, Description, Price, IsPriceOnRequest, DeliveryType,
                                   IsCollection, IsFeatured, IsActive, CreatedBy)
        VALUES (@CategoryId, @Name, @Slug, @ShortDescription, @Description, @Price, @IsPriceOnRequest, @DeliveryType,
                @IsCollection, @IsFeatured, @IsActive, @UserId);
        SET @Id = CAST(SCOPE_IDENTITY() AS INT);
    END
    ELSE
    BEGIN
        UPDATE catalog.Items
        SET Name = @Name, Slug = @Slug, ShortDescription = @ShortDescription, Description = @Description, Price = @Price,
            IsPriceOnRequest = @IsPriceOnRequest, DeliveryType = @DeliveryType, IsCollection = @IsCollection,
            IsFeatured = @IsFeatured, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id AND CategoryId = @CategoryId AND (@RowVersion IS NULL OR RowVer = @RowVersion);
        IF @@ROWCOUNT = 0
        BEGIN
            IF EXISTS (SELECT 1 FROM catalog.Items WHERE Id = @Id AND CategoryId = @CategoryId)
                THROW 50004, N'Otra persona guardó cambios en este elemento mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
            THROW 50001, N'El elemento no existe en esa categoría.', 1;
        END

        DELETE FROM catalog.ItemAttributeValues WHERE ItemId = @Id;
    END

    INSERT INTO catalog.ItemAttributeValues (ItemId, AttributeId, Value, SortOrder)
    SELECT DISTINCT @Id, AttributeId, Value, MIN(SortOrder) OVER (PARTITION BY AttributeId, Value)
    FROM @Values;

    COMMIT TRANSACTION;
    SELECT @Id;
END
GO


/* ===== Promociones ===== */

/* catalog.usp_Promotions_GetAdminByCategory · F2/B2.7 · 2026-12-16
   Todas las promociones de una categoría (vigentes, programadas, vencidas o inactivas), las más nuevas primero.
   ItemCount y MaxPercent: elementos activos con precio que rebajaría (sin mirar fechas). */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetAdminByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.Id, p.CategoryId, p.Name, p.Description, p.DiscountType, p.DiscountValue, p.Scope, p.StartsAt, p.EndsAt, p.ThemeKey,
           p.IsActive, ISNULL(s.ItemCount, 0) AS ItemCount, ISNULL(s.MaxPercent, 0) AS MaxPercent, p.RowVer
    FROM catalog.Promotions p
    OUTER APPLY (SELECT COUNT(*) AS ItemCount,
                        MAX(CAST(ROUND((i.Price - x.PromoPrice) * 100 / i.Price, 0) AS INT)) AS MaxPercent
                 FROM catalog.Items i
                 CROSS APPLY catalog.tvf_PromotionPrice(p.DiscountType, p.DiscountValue, i.Price) x
                 WHERE i.CategoryId = p.CategoryId AND i.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price > 0
                   AND x.PromoPrice < i.Price
                   AND (p.Scope = N'Category' OR EXISTS (SELECT 1 FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id AND pi.ItemId = i.Id))) s
    WHERE p.CategoryId = @CategoryId
    ORDER BY p.Id DESC;
END
GO

/* catalog.usp_Promotions_GetById · F2/B2.7 · 2026-12-16
   Una promoción con sus elementos (ItemIdList: "1,2,3") y su versión de fila. */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.Id, p.CategoryId, p.Name, p.Description, p.DiscountType, p.DiscountValue, p.Scope, p.StartsAt, p.EndsAt, p.ThemeKey,
           p.IsActive, p.RowVer,
           (SELECT STRING_AGG(CAST(pi.ItemId AS NVARCHAR(MAX)), N',') FROM catalog.PromotionItems pi WHERE pi.PromotionId = p.Id) AS ItemIdList
    FROM catalog.Promotions p
    WHERE p.Id = @Id;
END
GO

/* catalog.usp_Promotions_Save · F2/B2.6 · actualizado F2/B2.7 · 2026-12-16
   Crea (@Id NULL) o actualiza una promoción. @ItemIds: JSON [1,2] con Scope = Items (elementos con precio de la categoría).
   No existe → 50001; datos no válidos → 50002; @RowVersion distinta → 50004. Devuelve el Id. */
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
    @RowVersion    BINARY(8) = NULL,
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
    BEGIN
        UPDATE catalog.Promotions
        SET Name = LTRIM(RTRIM(@Name)), Description = @Description, DiscountType = @DiscountType, DiscountValue = @DiscountValue,
            Scope = @Scope, StartsAt = @StartsAt, EndsAt = @EndsAt, ThemeKey = @ThemeKey, IsActive = @IsActive,
            UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id AND (@RowVersion IS NULL OR RowVer = @RowVersion);
        IF @@ROWCOUNT = 0
            THROW 50004, N'Otra persona guardó cambios en esta promoción mientras la editabas. Actualiza la página e intenta de nuevo.', 1;
    END

    DELETE FROM catalog.PromotionItems WHERE PromotionId = @Id;
    INSERT INTO catalog.PromotionItems (PromotionId, ItemId) SELECT @Id, ItemId FROM @Items;
    COMMIT TRANSACTION;

    SELECT @Id AS Id;
END
GO

/* catalog.usp_Promotions_SetActive · F2/B2.7 · 2026-12-16
   Activa o desactiva una promoción (nunca se borra, decisión 2A). */
CREATE OR ALTER PROCEDURE catalog.usp_Promotions_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Promotions SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La promoción no existe.', 1;
    SELECT 1;
END
GO


/* ===== Paquetes ===== */

/* catalog.usp_Bundles_GetAdminByCategory · F2/B2.7 · 2026-12-16
   Todos los paquetes de una categoría en su orden, con elementos elegibles y la suma normal de los N más caros (sin mirar fechas). */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_GetAdminByCategory
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT b.Id, b.CategoryId, b.Name, b.Slug, b.Description, b.ItemCount, b.Price, b.Scope, b.StartsAt, b.EndsAt, b.SortOrder,
           b.IsActive, e.EligibleCount, ISNULL(m.MaxNormalTotal, 0) AS MaxNormalTotal, b.RowVer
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
    ORDER BY b.SortOrder, b.Id;
END
GO

/* catalog.usp_Bundles_GetById · F2/B2.7 · 2026-12-16
   Un paquete con sus elementos (ItemIdList: "1,2,3") y su versión de fila. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT b.Id, b.CategoryId, b.Name, b.Slug, b.Description, b.ItemCount, b.Price, b.Scope, b.StartsAt, b.EndsAt, b.SortOrder,
           b.IsActive, b.RowVer,
           (SELECT STRING_AGG(CAST(bi.ItemId AS NVARCHAR(MAX)), N',') FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id) AS ItemIdList
    FROM catalog.Bundles b
    WHERE b.Id = @Id;
END
GO

/* catalog.usp_Bundles_Save · F2/B2.6 · actualizado F2/B2.7 · 2026-12-16
   Crea (@Id NULL) o actualiza un paquete. @ItemIds: JSON [1,2] con Scope = Items (al menos N elementos con precio).
   @SortOrder NULL: al final al crear, sin cambio al actualizar.
   No existe → 50001; datos no válidos → 50002; slug repetido o @RowVersion distinta → 50004. Devuelve el Id. */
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
    @SortOrder   INT = NULL,
    @IsActive    BIT = 1,
    @ItemIds     NVARCHAR(MAX) = NULL,
    @RowVersion  BINARY(8) = NULL,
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
        VALUES (@CategoryId, LTRIM(RTRIM(@Name)), @Slug, @Description, @ItemCount, @Price, @Scope, @StartsAt, @EndsAt,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.Bundles WHERE CategoryId = @CategoryId)),
                @IsActive, @UserId);
        SET @Id = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE catalog.Bundles
        SET Name = LTRIM(RTRIM(@Name)), Slug = @Slug, Description = @Description, ItemCount = @ItemCount, Price = @Price, Scope = @Scope,
            StartsAt = @StartsAt, EndsAt = @EndsAt, SortOrder = ISNULL(@SortOrder, SortOrder), IsActive = @IsActive,
            UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
        WHERE Id = @Id AND (@RowVersion IS NULL OR RowVer = @RowVersion);
        IF @@ROWCOUNT = 0
            THROW 50004, N'Otra persona guardó cambios en este paquete mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
    END

    DELETE FROM catalog.BundleItems WHERE BundleId = @Id;
    INSERT INTO catalog.BundleItems (BundleId, ItemId) SELECT @Id, ItemId FROM @Items;
    COMMIT TRANSACTION;

    SELECT @Id AS Id;
END
GO

/* catalog.usp_Bundles_SetActive · F2/B2.7 · 2026-12-16
   Activa o desactiva un paquete (nunca se borra, decisión 2A). */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Bundles SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El paquete no existe.', 1;
    SELECT 1;
END
GO

/* catalog.usp_Bundles_Move · F2/B2.7 · 2026-12-16
   Sube (@Direction -1) o baja (+1) un paquete dentro de su categoría. Normaliza el orden a 10, 20, 30…
   Devuelve 1 si se movió, 0 si ya estaba en el extremo. */
CREATE OR ALTER PROCEDURE catalog.usp_Bundles_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @CategoryId INT = (SELECT CategoryId FROM catalog.Bundles WHERE Id = @Id);
    IF @CategoryId IS NULL THROW 50001, N'El paquete no existe.', 1;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;

    BEGIN TRANSACTION;
    DECLARE @Order TABLE (Id INT PRIMARY KEY, Pos INT NOT NULL);
    INSERT INTO @Order (Id, Pos)
    SELECT Id, ROW_NUMBER() OVER (ORDER BY SortOrder, Id) FROM catalog.Bundles WITH (UPDLOCK, HOLDLOCK) WHERE CategoryId = @CategoryId;

    DECLARE @Pos INT = (SELECT Pos FROM @Order WHERE Id = @Id);
    DECLARE @Other INT = (SELECT Id FROM @Order WHERE Pos = @Pos + @Direction);
    IF @Other IS NOT NULL
        UPDATE @Order SET Pos = CASE WHEN Id = @Id THEN @Pos + @Direction ELSE @Pos END WHERE Id IN (@Id, @Other);

    UPDATE b SET SortOrder = o.Pos * 10, UpdatedAt = CASE WHEN b.Id IN (@Id, @Other) THEN SYSUTCDATETIME() ELSE b.UpdatedAt END,
                 UpdatedBy = CASE WHEN b.Id IN (@Id, @Other) THEN @UserId ELSE b.UpdatedBy END
    FROM catalog.Bundles b JOIN @Order o ON o.Id = b.Id
    WHERE b.SortOrder <> o.Pos * 10 OR b.Id IN (@Id, @Other);
    COMMIT TRANSACTION;

    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO


/* ===== Registro ===== */
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_009_F2-B2.7_admin_elementos_ofertas')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_009_F2-B2.7_admin_elementos_ofertas', N'B2.7', N'Administración del catálogo (2): elementos, promociones y paquetes.');
GO
