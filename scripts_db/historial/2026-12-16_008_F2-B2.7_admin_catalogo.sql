/* 2026-12-16_008_F2-B2.7_admin_catalogo.sql · F2/B2.7 · 2026-12-16
   Administración del catálogo, entrega 1 (categorías, atributos y botones):
   - versión de fila (RowVer ROWVERSION) en Categories, CategoryAttributes, CategoryActions, Items, Promotions y Bundles (decisión 4A);
   - los SPs de guardar de categorías, atributos y botones reciben @RowVersion: si otro guardó antes → 50004;
     @SortOrder NULL = conservar el orden (o, al crear, ponerlo al final);
   - lectores con RowVer (y TotalItemCount en categorías);
   - mover (subir/bajar) y activar/desactivar sin abrir el formulario.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Versión de fila (control de concurrencia) ===== */

IF COL_LENGTH(N'catalog.Categories', N'RowVer') IS NULL         ALTER TABLE catalog.Categories ADD RowVer ROWVERSION NOT NULL;
IF COL_LENGTH(N'catalog.CategoryAttributes', N'RowVer') IS NULL ALTER TABLE catalog.CategoryAttributes ADD RowVer ROWVERSION NOT NULL;
IF COL_LENGTH(N'catalog.CategoryActions', N'RowVer') IS NULL    ALTER TABLE catalog.CategoryActions ADD RowVer ROWVERSION NOT NULL;
IF COL_LENGTH(N'catalog.Items', N'RowVer') IS NULL              ALTER TABLE catalog.Items ADD RowVer ROWVERSION NOT NULL;
IF COL_LENGTH(N'catalog.Promotions', N'RowVer') IS NULL         ALTER TABLE catalog.Promotions ADD RowVer ROWVERSION NOT NULL;
IF COL_LENGTH(N'catalog.Bundles', N'RowVer') IS NULL            ALTER TABLE catalog.Bundles ADD RowVer ROWVERSION NOT NULL;
GO


/* ===== Lectores ===== */

/* catalog.usp_Categories_GetAll · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Categorías en su orden, con el número de elementos activos y el total. @IncludeInactive = 1 para el admin. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_GetAll
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.Id, c.Name, c.Slug, c.Description, c.ImagePath, c.SortOrder, c.GridSize, c.IsActive,
           (SELECT COUNT(*) FROM catalog.Items i WHERE i.CategoryId = c.Id AND i.IsActive = 1) AS ItemCount,
           (SELECT COUNT(*) FROM catalog.Items i WHERE i.CategoryId = c.Id) AS TotalItemCount,
           c.RowVer
    FROM catalog.Categories c
    WHERE c.IsActive = 1 OR @IncludeInactive = 1
    ORDER BY c.SortOrder, c.Name, c.Id;
END
GO

/* catalog.usp_CategoryAttributes_GetByCategory · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Atributos de una categoría en su orden. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_GetByCategory
    @CategoryId      INT,
    @IncludeInactive BIT = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CategoryId, [Key], Label, DataType, IsFilterable, IsMultiValue, SortOrder, IsActive, RowVer
    FROM catalog.CategoryAttributes
    WHERE CategoryId = @CategoryId AND (IsActive = 1 OR @IncludeInactive = 1)
    ORDER BY SortOrder, Id;
END
GO

/* catalog.usp_CategoryActions_GetByCategory · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Botones de una categoría con su tipo, en su orden. @OnlyEnabled = 1 para el sitio público. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_GetByCategory
    @CategoryId  INT,
    @OnlyEnabled BIT = 1
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ca.Id, ca.CategoryId, ca.ActionTypeId, t.Code AS ActionTypeCode, t.Design,
           ca.Label, ca.Icon, ca.IsEnabled, ca.SortOrder, ca.Config, ca.RowVer
    FROM catalog.CategoryActions ca
    JOIN catalog.ActionTypes t ON t.Id = ca.ActionTypeId
    WHERE ca.CategoryId = @CategoryId AND (ca.IsEnabled = 1 OR @OnlyEnabled = 0)
    ORDER BY ca.SortOrder, ca.Id;
END
GO


/* ===== Guardar (con versión de fila) ===== */

/* catalog.usp_Categories_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea (@Id NULL) o actualiza una categoría. Slug duplicado → 50004; no existe → 50001;
   @RowVersion distinta (otro guardó antes) → 50004. @SortOrder NULL: al final al crear, sin cambio al actualizar. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_Save
    @Id          INT = NULL,
    @Name        NVARCHAR(100),
    @Slug        NVARCHAR(100),
    @Description NVARCHAR(500) = NULL,
    @SortOrder   INT = NULL,
    @GridSize    CHAR(1) = 'M',
    @IsActive    BIT = 1,
    @RowVersion  BINARY(8) = NULL,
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
        VALUES (@Name, @Slug, @Description,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.Categories)),
                @GridSize, @IsActive, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.Categories
    SET Name = @Name, Slug = @Slug, Description = @Description, SortOrder = ISNULL(@SortOrder, SortOrder), GridSize = @GridSize,
        IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND (@RowVersion IS NULL OR RowVer = @RowVersion);
    IF @@ROWCOUNT = 0
    BEGIN
        IF EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @Id)
            THROW 50004, N'Otra persona guardó cambios en esta categoría mientras la editabas. Actualiza la página e intenta de nuevo.', 1;
        THROW 50001, N'La categoría no existe.', 1;
    END
    SELECT @Id;
END
GO

/* catalog.usp_CategoryAttributes_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea o actualiza un atributo. La clave es única por categoría (50004) y no cambia de categoría.
   @RowVersion distinta → 50004. @SortOrder NULL: al final al crear, sin cambio al actualizar. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_Save
    @Id           INT = NULL,
    @CategoryId   INT,
    @Key          NVARCHAR(50),
    @Label        NVARCHAR(100),
    @DataType     NVARCHAR(10) = N'Text',
    @IsFilterable BIT = 0,
    @IsMultiValue BIT = 0,
    @SortOrder    INT = NULL,
    @IsActive     BIT = 1,
    @RowVersion   BINARY(8) = NULL,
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
        VALUES (@CategoryId, @Key, @Label, @DataType, @IsFilterable, @IsMultiValue,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId)),
                @IsActive, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.CategoryAttributes
    SET [Key] = @Key, Label = @Label, DataType = @DataType, IsFilterable = @IsFilterable, IsMultiValue = @IsMultiValue,
        SortOrder = ISNULL(@SortOrder, SortOrder), IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND CategoryId = @CategoryId AND (@RowVersion IS NULL OR RowVer = @RowVersion);
    IF @@ROWCOUNT = 0
    BEGIN
        IF EXISTS (SELECT 1 FROM catalog.CategoryAttributes WHERE Id = @Id AND CategoryId = @CategoryId)
            THROW 50004, N'Otra persona guardó cambios en este atributo mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
        THROW 50001, N'El atributo no existe en esa categoría.', 1;
    END
    SELECT @Id;
END
GO

/* catalog.usp_CategoryActions_Save · F2/B2.1 · actualizado F2/B2.7 · 2026-12-16
   Crea o actualiza un botón de una categoría. Config: JSON validado antes por el servicio.
   @RowVersion distinta → 50004. @SortOrder NULL: al final al crear, sin cambio al actualizar. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_Save
    @Id           INT = NULL,
    @CategoryId   INT,
    @ActionTypeId INT,
    @Label        NVARCHAR(60),
    @Icon         NVARCHAR(60),
    @IsEnabled    BIT = 1,
    @SortOrder    INT = NULL,
    @Config       NVARCHAR(1000) = NULL,
    @RowVersion   BINARY(8) = NULL,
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
        VALUES (@CategoryId, @ActionTypeId, @Label, @Icon, @IsEnabled,
                ISNULL(@SortOrder, (SELECT ISNULL(MAX(SortOrder), 0) + 10 FROM catalog.CategoryActions WHERE CategoryId = @CategoryId)),
                @Config, @UserId);
        SELECT CAST(SCOPE_IDENTITY() AS INT);
        RETURN;
    END

    UPDATE catalog.CategoryActions
    SET ActionTypeId = @ActionTypeId, Label = @Label, Icon = @Icon, IsEnabled = @IsEnabled, SortOrder = ISNULL(@SortOrder, SortOrder),
        Config = @Config, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @Id AND CategoryId = @CategoryId AND (@RowVersion IS NULL OR RowVer = @RowVersion);
    IF @@ROWCOUNT = 0
    BEGIN
        IF EXISTS (SELECT 1 FROM catalog.CategoryActions WHERE Id = @Id AND CategoryId = @CategoryId)
            THROW 50004, N'Otra persona guardó cambios en este botón mientras lo editabas. Actualiza la página e intenta de nuevo.', 1;
        THROW 50001, N'El botón no existe en esa categoría.', 1;
    END
    SELECT @Id;
END
GO


/* ===== Mover (subir / bajar) ===== */

/* catalog.usp_Categories_Move · F2/B2.7 · 2026-12-16
   Intercambia la categoría con su vecina (@Direction -1 sube, 1 baja). Antes normaliza el orden a 10, 20, 30…
   tocando solo las filas que no lo tienen. Devuelve 1 si se movió, 0 si ya estaba en el extremo. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;

    BEGIN TRANSACTION;
    WITH ordered AS
    (
        SELECT SortOrder, ROW_NUMBER() OVER (ORDER BY SortOrder, Name, Id) * 10 AS NewOrder
        FROM catalog.Categories WITH (UPDLOCK, HOLDLOCK)
    )
    UPDATE ordered SET SortOrder = NewOrder WHERE SortOrder <> NewOrder;

    DECLARE @Position INT = (SELECT SortOrder FROM catalog.Categories WHERE Id = @Id);
    IF @Position IS NULL THROW 50001, N'La categoría no existe.', 1;
    DECLARE @Other INT = (SELECT Id FROM catalog.Categories WHERE SortOrder = @Position + 10 * @Direction);
    IF @Other IS NOT NULL
    BEGIN
        UPDATE catalog.Categories SET SortOrder = @Position + 10 * @Direction, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
        UPDATE catalog.Categories SET SortOrder = @Position, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Other;
    END
    COMMIT TRANSACTION;
    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO

/* catalog.usp_CategoryAttributes_Move · F2/B2.7 · 2026-12-16
   Igual que usp_Categories_Move, dentro de la categoría del atributo. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;
    DECLARE @CategoryId INT = (SELECT CategoryId FROM catalog.CategoryAttributes WHERE Id = @Id);
    IF @CategoryId IS NULL THROW 50001, N'El atributo no existe.', 1;

    BEGIN TRANSACTION;
    WITH ordered AS
    (
        SELECT SortOrder, ROW_NUMBER() OVER (ORDER BY SortOrder, Id) * 10 AS NewOrder
        FROM catalog.CategoryAttributes WITH (UPDLOCK, HOLDLOCK)
        WHERE CategoryId = @CategoryId
    )
    UPDATE ordered SET SortOrder = NewOrder WHERE SortOrder <> NewOrder;

    DECLARE @Position INT = (SELECT SortOrder FROM catalog.CategoryAttributes WHERE Id = @Id);
    DECLARE @Other INT = (SELECT Id FROM catalog.CategoryAttributes WHERE CategoryId = @CategoryId AND SortOrder = @Position + 10 * @Direction);
    IF @Other IS NOT NULL
    BEGIN
        UPDATE catalog.CategoryAttributes SET SortOrder = @Position + 10 * @Direction, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
        UPDATE catalog.CategoryAttributes SET SortOrder = @Position, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Other;
    END
    COMMIT TRANSACTION;
    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO

/* catalog.usp_CategoryActions_Move · F2/B2.7 · 2026-12-16
   Igual que usp_Categories_Move, dentro de la categoría del botón. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_Move
    @Id        INT,
    @Direction SMALLINT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Direction NOT IN (-1, 1) THROW 50002, N'Dirección no válida.', 1;
    DECLARE @CategoryId INT = (SELECT CategoryId FROM catalog.CategoryActions WHERE Id = @Id);
    IF @CategoryId IS NULL THROW 50001, N'El botón no existe.', 1;

    BEGIN TRANSACTION;
    WITH ordered AS
    (
        SELECT SortOrder, ROW_NUMBER() OVER (ORDER BY SortOrder, Id) * 10 AS NewOrder
        FROM catalog.CategoryActions WITH (UPDLOCK, HOLDLOCK)
        WHERE CategoryId = @CategoryId
    )
    UPDATE ordered SET SortOrder = NewOrder WHERE SortOrder <> NewOrder;

    DECLARE @Position INT = (SELECT SortOrder FROM catalog.CategoryActions WHERE Id = @Id);
    DECLARE @Other INT = (SELECT Id FROM catalog.CategoryActions WHERE CategoryId = @CategoryId AND SortOrder = @Position + 10 * @Direction);
    IF @Other IS NOT NULL
    BEGIN
        UPDATE catalog.CategoryActions SET SortOrder = @Position + 10 * @Direction, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
        UPDATE catalog.CategoryActions SET SortOrder = @Position, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Other;
    END
    COMMIT TRANSACTION;
    SELECT CAST(CASE WHEN @Other IS NULL THEN 0 ELSE 1 END AS BIT);
END
GO


/* ===== Activar / desactivar sin abrir el formulario ===== */

/* catalog.usp_Categories_SetActive · F2/B2.7 · 2026-12-16
   Nunca se borra (decisión 2A): desactivar la saca del sitio y conserva todo. */
CREATE OR ALTER PROCEDURE catalog.usp_Categories_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.Categories SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'La categoría no existe.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_CategoryAttributes_SetActive · F2/B2.7 · 2026-12-16
   Los valores guardados se conservan; el servicio impide desactivar un atributo que usa un botón activo. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryAttributes_SetActive
    @Id       INT,
    @IsActive BIT,
    @UserId   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.CategoryAttributes SET IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El atributo no existe.', 1;
    SELECT @Id;
END
GO

/* catalog.usp_CategoryActions_SetEnabled · F2/B2.7 · 2026-12-16
   Interruptor de la tabla de botones. */
CREATE OR ALTER PROCEDURE catalog.usp_CategoryActions_SetEnabled
    @Id        INT,
    @IsEnabled BIT,
    @UserId    INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE catalog.CategoryActions SET IsEnabled = @IsEnabled, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId WHERE Id = @Id;
    IF @@ROWCOUNT = 0 THROW 50001, N'El botón no existe.', 1;
    SELECT @Id;
END
GO

-- Registro de este script
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_008_F2-B2.7_admin_catalogo')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_008_F2-B2.7_admin_catalogo', N'B2.7', N'Administración del catálogo (1): versión de fila, mover y activar.');
GO
