/* 2026-12-15_004_F2-B2.1_catalogo.sql · F2/B2.1 · 2026-12-15
   Esquema catalog: categorías, atributos por categoría, elementos y sus valores, tipos de acción
   y acciones por categoría; SPs de lectura (paginado por nombre, búsqueda, filtros) y de escritura;
   los 9 tipos de acción como datos iniciales. Los datos demo van solo en 04_datos_demo.sql (A-011).
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF SCHEMA_ID(N'catalog') IS NULL EXEC (N'CREATE SCHEMA catalog');
GO

/* ===== Tablas ===== */

-- catalog.Categories: tipos de servicio. GridSize: S/M/L (tamaño mínimo de tarjeta en el grid, B2.4).
IF OBJECT_ID(N'catalog.Categories', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.Categories
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
        Name        NVARCHAR(100)  NOT NULL,
        Slug        NVARCHAR(100)  NOT NULL CONSTRAINT UQ_Categories_Slug UNIQUE,
        Description NVARCHAR(500)  NULL,
        ImagePath   NVARCHAR(260)  NULL,
        SortOrder   INT            NOT NULL CONSTRAINT DF_Categories_SortOrder DEFAULT 0,
        GridSize    CHAR(1)        NOT NULL CONSTRAINT DF_Categories_GridSize DEFAULT 'M'
                                   CONSTRAINT CK_Categories_GridSize CHECK (GridSize IN ('S', 'M', 'L')),
        IsActive    BIT            NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT 1,
        CreatedAt   DATETIME2(3)   NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy   INT            NULL,
        UpdatedAt   DATETIME2(3)   NULL,
        UpdatedBy   INT            NULL,
        CONSTRAINT CK_Categories_Slug CHECK (Slug NOT LIKE N'%[^a-z0-9-]%' AND LEN(Slug) > 0)
    );
END
GO

-- catalog.CategoryAttributes: datos propios de cada categoría (director, artista, calidad…).
-- DataType: Text | Number | Year. IsMultiValue: admite varios valores (una fila por valor, decisión 1A).
IF OBJECT_ID(N'catalog.CategoryAttributes', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.CategoryAttributes
    (
        Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CategoryAttributes PRIMARY KEY,
        CategoryId   INT            NOT NULL CONSTRAINT FK_CategoryAttributes_Categories REFERENCES catalog.Categories (Id),
        [Key]        NVARCHAR(50)   NOT NULL,
        Label        NVARCHAR(100)  NOT NULL,
        DataType     NVARCHAR(10)   NOT NULL CONSTRAINT DF_CategoryAttributes_DataType DEFAULT N'Text'
                                    CONSTRAINT CK_CategoryAttributes_DataType CHECK (DataType IN (N'Text', N'Number', N'Year')),
        IsFilterable BIT            NOT NULL CONSTRAINT DF_CategoryAttributes_IsFilterable DEFAULT 0,
        IsMultiValue BIT            NOT NULL CONSTRAINT DF_CategoryAttributes_IsMultiValue DEFAULT 0,
        SortOrder    INT            NOT NULL CONSTRAINT DF_CategoryAttributes_SortOrder DEFAULT 0,
        IsActive     BIT            NOT NULL CONSTRAINT DF_CategoryAttributes_IsActive DEFAULT 1,
        CreatedAt    DATETIME2(3)   NOT NULL CONSTRAINT DF_CategoryAttributes_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy    INT            NULL,
        UpdatedAt    DATETIME2(3)   NULL,
        UpdatedBy    INT            NULL,
        CONSTRAINT UQ_CategoryAttributes_Key UNIQUE (CategoryId, [Key]),
        CONSTRAINT CK_CategoryAttributes_Key CHECK ([Key] NOT LIKE N'%[^a-z0-9_]%' AND LEN([Key]) > 0)
    );
END
GO

-- catalog.Items: cada servicio. Precio en MXN; sin precio solo con IsPriceOnRequest = 1 («Consultar precio», decisión 7).
-- DeliveryType: File | Key | Link. IsCollection: conjunto completo (decisión 2A). OrderCount: lo incrementa F3 (decisión 3A).
IF OBJECT_ID(N'catalog.Items', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.Items
    (
        Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Items PRIMARY KEY,
        CategoryId       INT            NOT NULL CONSTRAINT FK_Items_Categories REFERENCES catalog.Categories (Id),
        Name             NVARCHAR(200)  NOT NULL,
        Slug             NVARCHAR(200)  NOT NULL,
        ShortDescription NVARCHAR(300)  NULL,
        Description      NVARCHAR(4000) NULL,
        ImagePath        NVARCHAR(260)  NULL,
        Price            DECIMAL(10,2)  NULL CONSTRAINT CK_Items_Price CHECK (Price >= 0),
        IsPriceOnRequest BIT            NOT NULL CONSTRAINT DF_Items_IsPriceOnRequest DEFAULT 0,
        DeliveryType     NVARCHAR(10)   NOT NULL CONSTRAINT CK_Items_DeliveryType CHECK (DeliveryType IN (N'File', N'Key', N'Link')),
        IsCollection     BIT            NOT NULL CONSTRAINT DF_Items_IsCollection DEFAULT 0,
        IsFeatured       BIT            NOT NULL CONSTRAINT DF_Items_IsFeatured DEFAULT 0,
        OrderCount       INT            NOT NULL CONSTRAINT DF_Items_OrderCount DEFAULT 0,
        IsActive         BIT            NOT NULL CONSTRAINT DF_Items_IsActive DEFAULT 1,
        CreatedAt        DATETIME2(3)   NOT NULL CONSTRAINT DF_Items_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy        INT            NULL,
        UpdatedAt        DATETIME2(3)   NULL,
        UpdatedBy        INT            NULL,
        CONSTRAINT UQ_Items_Slug UNIQUE (CategoryId, Slug),
        CONSTRAINT CK_Items_Slug CHECK (Slug NOT LIKE N'%[^a-z0-9-]%' AND LEN(Slug) > 0),
        CONSTRAINT CK_Items_PriceMode CHECK ((IsPriceOnRequest = 1 AND Price IS NULL) OR (IsPriceOnRequest = 0 AND Price IS NOT NULL))
    );
    -- Listado paginado por nombre (orden estable Name + Id) y destacados.
    CREATE INDEX IX_Items_Category_Name ON catalog.Items (CategoryId, IsActive, Name, Id)
        INCLUDE (Slug, ShortDescription, ImagePath, Price, IsPriceOnRequest, DeliveryType, IsCollection, IsFeatured, OrderCount, CreatedAt);
    CREATE INDEX IX_Items_Category_Featured ON catalog.Items (CategoryId, IsActive, IsFeatured);
END
GO

-- catalog.ItemAttributeValues: valor de un atributo para un elemento; varias filas si el atributo es multivalor.
IF OBJECT_ID(N'catalog.ItemAttributeValues', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.ItemAttributeValues
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ItemAttributeValues PRIMARY KEY,
        ItemId      INT            NOT NULL CONSTRAINT FK_ItemAttributeValues_Items REFERENCES catalog.Items (Id),
        AttributeId INT            NOT NULL CONSTRAINT FK_ItemAttributeValues_Attributes REFERENCES catalog.CategoryAttributes (Id),
        Value       NVARCHAR(200)  NOT NULL,
        SortOrder   INT            NOT NULL CONSTRAINT DF_ItemAttributeValues_SortOrder DEFAULT 0,
        CONSTRAINT UQ_ItemAttributeValues UNIQUE (ItemId, AttributeId, Value)
    );
    -- Filtros por atributo (valor → elementos).
    CREATE INDEX IX_ItemAttributeValues_Attribute_Value ON catalog.ItemAttributeValues (AttributeId, Value) INCLUDE (ItemId);
END
GO

-- catalog.ActionTypes: los 9 tipos de botón (datos iniciales). Design: cómo se dibuja; Code: comportamiento.
IF OBJECT_ID(N'catalog.ActionTypes', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.ActionTypes
    (
        Id           INT            NOT NULL CONSTRAINT PK_ActionTypes PRIMARY KEY,
        Code         NVARCHAR(30)   NOT NULL CONSTRAINT UQ_ActionTypes_Code UNIQUE,
        Name         NVARCHAR(100)  NOT NULL,
        Design       NVARCHAR(20)   NOT NULL CONSTRAINT CK_ActionTypes_Design
                                    CHECK (Design IN (N'Chip', N'ChipMenu', N'Segmented', N'FeaturedCard', N'IconButton')),
        Description  NVARCHAR(300)  NOT NULL,
        DefaultLabel NVARCHAR(60)   NOT NULL,
        DefaultIcon  NVARCHAR(60)   NOT NULL,
        SortOrder    INT            NOT NULL
    );
END
GO

-- catalog.CategoryActions: botones de cada categoría (puede repetirse un tipo, p. ej., Creador: Director y Reparto).
-- Config: JSON según el tipo (p. ej., {"attribute":"director"}); lo valida el servicio.
IF OBJECT_ID(N'catalog.CategoryActions', N'U') IS NULL
BEGIN
    CREATE TABLE catalog.CategoryActions
    (
        Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CategoryActions PRIMARY KEY,
        CategoryId   INT            NOT NULL CONSTRAINT FK_CategoryActions_Categories REFERENCES catalog.Categories (Id),
        ActionTypeId INT            NOT NULL CONSTRAINT FK_CategoryActions_ActionTypes REFERENCES catalog.ActionTypes (Id),
        Label        NVARCHAR(60)   NOT NULL,
        Icon         NVARCHAR(60)   NOT NULL,
        IsEnabled    BIT            NOT NULL CONSTRAINT DF_CategoryActions_IsEnabled DEFAULT 1,
        SortOrder    INT            NOT NULL CONSTRAINT DF_CategoryActions_SortOrder DEFAULT 0,
        Config       NVARCHAR(1000) NULL CONSTRAINT CK_CategoryActions_Config CHECK (Config IS NULL OR ISJSON(Config) = 1),
        CreatedAt    DATETIME2(3)   NOT NULL CONSTRAINT DF_CategoryActions_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy    INT            NULL,
        UpdatedAt    DATETIME2(3)   NULL,
        UpdatedBy    INT            NULL
    );
    CREATE INDEX IX_CategoryActions_Category ON catalog.CategoryActions (CategoryId, SortOrder);
END
GO

/* ===== Procedimientos: lectura ===== */

/* catalog.usp_ActionTypes_GetAll · F2/B2.1 · 2026-12-15
   Los 9 tipos de acción en su orden. */
CREATE OR ALTER PROCEDURE catalog.usp_ActionTypes_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, Code, Name, Design, Description, DefaultLabel, DefaultIcon, SortOrder
    FROM catalog.ActionTypes
    ORDER BY SortOrder, Id;
END
GO

/* catalog.usp_Categories_GetAll · F2/B2.1 · 2026-12-15
   Categorías en su orden, con el número de elementos activos. @IncludeInactive = 1 para el admin. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_GetAll
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.Id, c.Name, c.Slug, c.Description, c.ImagePath, c.SortOrder, c.GridSize, c.IsActive,
           (SELECT COUNT(*) FROM catalog.Items i WHERE i.CategoryId = c.Id AND i.IsActive = 1) AS ItemCount
    FROM catalog.Categories c
    WHERE c.IsActive = 1 OR @IncludeInactive = 1
    ORDER BY c.SortOrder, c.Name, c.Id;
END
GO

/* catalog.usp_CategoryAttributes_GetByCategory · F2/B2.1 · 2026-12-15
   Atributos de una categoría en su orden. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_GetByCategory
    @CategoryId      INT,
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, [Key], Label, DataType, IsFilterable, IsMultiValue, SortOrder, IsActive
    FROM catalog.CategoryAttributes
    WHERE CategoryId = @CategoryId AND (IsActive = 1 OR @IncludeInactive = 1)
    ORDER BY SortOrder, Id;
END
GO

/* catalog.usp_CategoryAttributes_GetValues · F2/B2.1 · 2026-12-15
   Valores distintos de un atributo en los elementos activos de la categoría, con su conteo (menús de filtro). */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_GetValues
    @CategoryId   INT,
    @AttributeKey NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT v.Value, COUNT(DISTINCT v.ItemId) AS ItemCount
    FROM catalog.CategoryAttributes a
    JOIN catalog.ItemAttributeValues v ON v.AttributeId = a.Id
    JOIN catalog.Items i ON i.Id = v.ItemId AND i.IsActive = 1
    WHERE a.CategoryId = @CategoryId AND a.[Key] = @AttributeKey AND a.IsActive = 1
    GROUP BY v.Value
    ORDER BY v.Value;
END
GO

/* catalog.usp_CategoryActions_GetByCategory · F2/B2.1 · 2026-12-15
   Botones de una categoría con su tipo, en su orden. @OnlyEnabled = 1 para el sitio público. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_GetByCategory
    @CategoryId  INT,
    @OnlyEnabled BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ca.Id, ca.CategoryId, ca.ActionTypeId, t.Code AS ActionTypeCode, t.Design,
           ca.Label, ca.Icon, ca.IsEnabled, ca.SortOrder, ca.Config
    FROM catalog.CategoryActions ca
    JOIN catalog.ActionTypes t ON t.Id = ca.ActionTypeId
    WHERE ca.CategoryId = @CategoryId AND (ca.IsEnabled = 1 OR @OnlyEnabled = 0)
    ORDER BY ca.SortOrder, ca.Id;
END
GO

/* catalog.usp_Items_GetPaged · F2/B2.1 · 2026-12-15
   Elementos activos de una categoría, paginados (OFFSET/FETCH) con orden estable.
   - @Search: nombre, descripción corta o cualquier valor de atributo; sin acentos ni mayúsculas (decisión 4).
   - @Filters: JSON [{"key":"genre","values":["Drama","Comedia"]}] → OR dentro de una clave, AND entre claves.
   - @OnlyCollections / @OnlyFeatured: acciones Collections y destacados.
   - @Sort: Name (por defecto) | Newest (por @SortAttributeKey numérico o fecha de alta) | Popular (pedidos, destacados).
   Cada fila trae TotalCount (total con los mismos filtros). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetPaged
    @CategoryId      INT,
    @Search          NVARCHAR(100) = NULL,
    @Filters         NVARCHAR(MAX) = NULL,
    @OnlyCollections BIT = 0,
    @OnlyFeatured    BIT = 0,
    @Sort            NVARCHAR(10) = N'Name',
    @SortAttributeKey NVARCHAR(50) = NULL,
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

    SELECT i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest,
           i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.CreatedAt,
           COUNT(*) OVER () AS TotalCount
    FROM catalog.Items i
    OUTER APPLY (SELECT MAX(TRY_CAST(v.Value AS INT)) AS SortValue
                 FROM catalog.ItemAttributeValues v
                 JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
                 WHERE @Sort = N'Newest' AND @SortAttributeKey IS NOT NULL
                   AND v.ItemId = i.Id AND a.[Key] = @SortAttributeKey) s
    WHERE i.CategoryId = @CategoryId
      AND i.IsActive = 1
      AND (@OnlyCollections = 0 OR i.IsCollection = 1)
      AND (@OnlyFeatured = 0 OR i.IsFeatured = 1)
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

/* catalog.usp_Items_GetRecommended · F2/B2.1 · 2026-12-15
   Elementos destacados al azar de una categoría (acción Recommend). Si no hay destacados, cualquiera activo. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetRecommended
    @CategoryId INT,
    @Count      INT = 3
AS
BEGIN
    SET NOCOUNT ON;
    IF @Count NOT BETWEEN 1 AND 24 THROW 50002, N'Cantidad no válida.', 1;

    SELECT TOP (@Count) i.Id, i.CategoryId, i.Name, i.Slug, i.ShortDescription, i.ImagePath, i.Price, i.IsPriceOnRequest,
           i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.CreatedAt, 0 AS TotalCount
    FROM catalog.Items i
    WHERE i.CategoryId = @CategoryId AND i.IsActive = 1
    ORDER BY i.IsFeatured DESC, NEWID();
END
GO

/* catalog.usp_Items_GetBySlug · F2/B2.1 · 2026-12-15
   Detalle de un elemento activo por categoría y slug (panel de detalle, B2.5). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetBySlug
    @CategorySlug NVARCHAR(100),
    @ItemSlug     NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    WHERE c.Slug = @CategorySlug AND i.Slug = @ItemSlug AND i.IsActive = 1 AND c.IsActive = 1;
END
GO

/* catalog.usp_Items_GetById · F2/B2.1 · 2026-12-15
   Un elemento por Id, activo o no (administración). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_GetById
    @Id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT i.Id, i.CategoryId, c.Slug AS CategorySlug, i.Name, i.Slug, i.ShortDescription, i.Description, i.ImagePath,
           i.Price, i.IsPriceOnRequest, i.DeliveryType, i.IsCollection, i.IsFeatured, i.OrderCount, i.IsActive, i.CreatedAt
    FROM catalog.Items i
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    WHERE i.Id = @Id;
END
GO

/* catalog.usp_ItemAttributeValues_GetByItem · F2/B2.1 · 2026-12-15
   Valores de atributos de un elemento, en el orden del atributo y del valor. */
CREATE OR ALTER PROCEDURE catalog.usp_ItemAttributeValues_GetByItem
    @ItemId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.Id AS AttributeId, a.[Key], a.Label, a.DataType, v.Value
    FROM catalog.ItemAttributeValues v
    JOIN catalog.CategoryAttributes a ON a.Id = v.AttributeId
    WHERE v.ItemId = @ItemId AND a.IsActive = 1
    ORDER BY a.SortOrder, a.Id, v.SortOrder, v.Value;
END
GO

/* ===== Procedimientos: escritura (administración, B2.7) ===== */

/* catalog.usp_Categories_Save · F2/B2.1 · 2026-12-15
   Crea (@Id NULL) o actualiza una categoría. Slug duplicado → 50004; no existe → 50001. Devuelve el Id. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_Save
    @Id          INT = NULL,
    @Name        NVARCHAR(100),
    @Slug        NVARCHAR(100),
    @Description NVARCHAR(500) = NULL,
    @SortOrder   INT = 0,
    @GridSize    CHAR(1) = 'M',
    @IsActive    BIT = 1,
    @UserId      INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@Name)), N'') IS NULL THROW 50002, N'El nombre es obligatorio.', 1;
    IF EXISTS (SELECT 1 FROM catalog.Categories WHERE Slug = @Slug AND Id <> ISNULL(@Id, 0))
        THROW 50004, N'Ya existe una categoría con ese slug.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.Categories (Name, Slug, Description, SortOrder, GridSize, IsActive, CreatedBy)
        VALUES (@Name, @Slug, @Description, @SortOrder, @GridSize, @IsActive, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.Categories
    SET Name = @Name, Slug = @Slug, Description = @Description, SortOrder = @SortOrder, GridSize = @GridSize,
        IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La categoría no existe.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_Categories_SetImage · F2/B2.1 · 2026-12-15
   Asigna (o quita con NULL) la imagen de una categoría. Devuelve la ruta anterior para borrar sus archivos. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_SetImage
    @Id        INT,
    @ImagePath NVARCHAR(260) = NULL,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Old TABLE (ImagePath NVARCHAR(260) NULL);
    UPDATE catalog.Categories
    SET ImagePath = @ImagePath, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    OUTPUT deleted.ImagePath INTO @Old
    WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La categoría no existe.', 1;
    SELECT ImagePath FROM @Old;
END
GO

/* catalog.usp_CategoryAttributes_Save · F2/B2.1 · 2026-12-15
   Crea o actualiza un atributo. La clave es única por categoría (50004) y no cambia de categoría. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_Save
    @Id           INT = NULL,
    @CategoryId   INT,
    @Key          NVARCHAR(50),
    @Label        NVARCHAR(100),
    @DataType     NVARCHAR(10) = N'Text',
    @IsFilterable BIT = 0,
    @IsMultiValue BIT = 0,
    @SortOrder    INT = 0,
    @IsActive     BIT = 1,
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF EXISTS (SELECT 1 FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId AND [Key] = @Key AND Id <> ISNULL(@Id, 0))
        THROW 50004, N'Ya existe un atributo con esa clave en la categoría.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.CategoryAttributes (CategoryId, [Key], Label, DataType, IsFilterable, IsMultiValue, SortOrder, IsActive, CreatedBy)
        VALUES (@CategoryId, @Key, @Label, @DataType, @IsFilterable, @IsMultiValue, @SortOrder, @IsActive, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.CategoryAttributes
    SET [Key] = @Key, Label = @Label, DataType = @DataType, IsFilterable = @IsFilterable, IsMultiValue = @IsMultiValue,
        SortOrder = @SortOrder, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND CategoryId = @CategoryId;
    IF @@ROWCOUNT = 0 THROW 50001, N'El atributo no existe en esa categoría.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_CategoryActions_Save · F2/B2.1 · 2026-12-15
   Crea o actualiza un botón de una categoría. Config: JSON validado antes por el servicio. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_Save
    @Id           INT = NULL,
    @CategoryId   INT,
    @ActionTypeId INT,
    @Label        NVARCHAR(60),
    @Icon         NVARCHAR(60),
    @IsEnabled    BIT = 1,
    @SortOrder    INT = 0,
    @Config       NVARCHAR(1000) = NULL,
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId) THROW 50001, N'La categoría no existe.', 1;
    IF NOT EXISTS (SELECT 1 FROM catalog.ActionTypes WHERE Id = @ActionTypeId) THROW 50002, N'Tipo de acción no válido.', 1;
    IF @Config IS NOT NULL AND ISJSON(@Config) = 0 THROW 50002, N'La configuración no es JSON válido.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO catalog.CategoryActions (CategoryId, ActionTypeId, Label, Icon, IsEnabled, SortOrder, Config, CreatedBy)
        VALUES (@CategoryId, @ActionTypeId, @Label, @Icon, @IsEnabled, @SortOrder, @Config, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.CategoryActions
    SET ActionTypeId = @ActionTypeId, Label = @Label, Icon = @Icon, IsEnabled = @IsEnabled, SortOrder = @SortOrder,
        Config = @Config, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND CategoryId = @CategoryId;
    IF @@ROWCOUNT = 0 THROW 50001, N'El botón no existe en esa categoría.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_Items_Save · F2/B2.1 · 2026-12-15
   Crea o actualiza un elemento y reemplaza sus valores de atributo en una transacción.
   @AttributeValues: JSON [{"key":"director","values":["Ana Ríos"]}]; las claves deben ser de la categoría (50002).
   Slug duplicado en la categoría → 50004. Devuelve el Id. */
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
        WHERE Id = @Id AND CategoryId = @CategoryId;
        IF @@ROWCOUNT = 0 THROW 50001, N'El elemento no existe en esa categoría.', 1;

        DELETE FROM catalog.ItemAttributeValues WHERE ItemId = @Id;
    END

    INSERT INTO catalog.ItemAttributeValues (ItemId, AttributeId, Value, SortOrder)
    SELECT DISTINCT @Id, AttributeId, Value, MIN(SortOrder) OVER (PARTITION BY AttributeId, Value)
    FROM @Values;

    COMMIT TRANSACTION;
    SELECT @Id;
END
GO

/* catalog.usp_Items_SetImage · F2/B2.1 · 2026-12-15
   Asigna (o quita con NULL) la imagen de un elemento. Devuelve la ruta anterior para borrar sus archivos. */
CREATE OR ALTER PROCEDURE catalog.usp_Items_SetImage
    @Id        INT,
    @ImagePath NVARCHAR(260) = NULL,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Old TABLE (ImagePath NVARCHAR(260) NULL);
    UPDATE catalog.Items
    SET ImagePath = @ImagePath, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    OUTPUT deleted.ImagePath INTO @Old
    WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El elemento no existe.', 1;
    SELECT ImagePath FROM @Old;
END
GO

/* catalog.usp_Items_SetActive · F2/B2.1 · 2026-12-15
   Activa o desactiva un elemento (borrado lógico). */
CREATE OR ALTER PROCEDURE catalog.usp_Items_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Items SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El elemento no existe.', 1;
END
GO

/* catalog.usp_Catalog_DeleteDev · F2/B2.1 · 2026-12-15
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
    DELETE v FROM catalog.ItemAttributeValues v JOIN catalog.Items i ON i.Id = v.ItemId WHERE i.CategoryId = @CategoryId;
    DELETE FROM catalog.Items WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.CategoryActions WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId;
    DELETE FROM catalog.Categories WHERE Id = @CategoryId;
    COMMIT TRANSACTION;
END
GO

/* ===== Datos iniciales: los 9 tipos de acción ===== */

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

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-15_004_F2-B2.1_catalogo')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-15_004_F2-B2.1_catalogo', N'B2.1', N'Esquema catalog (categorías, atributos, elementos, acciones), SPs y los 9 tipos de acción.');
GO
