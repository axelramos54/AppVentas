/* 01_base_de_datos.sql · F0/B0.3 · 2026-12-06 · actualizado F4/B4.1 · 2026-12-16
   Estado consolidado más reciente de esquemas, tablas e índices.
   Se ejecuta conectado a la BD de destino (sqlcmd -d). No menciona el nombre de la BD.
   Re-ejecutable: IF OBJECT_ID(...) IS NULL / IF NOT EXISTS. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- sqlcmd lo deja en OFF; los índices filtrados y los SPs que escriben en sus tablas lo requieren (B1.3)
GO

/* ===== Protección de versión (F3/B3.3) =====
   Los consolidados crean una BD desde cero (o vuelven a aplicarse sobre una que ya está al día). Sobre una BD que
   ya existe en una versión anterior NO la actualizan (no agregan columnas a tablas existentes) y dejarían errores a medias.
   Si dbo.SchemaVersions ya tiene registros pero le falta el último incremental, avisa y no ejecuta nada más del script:
   SET NOEXEC ON compila sin ejecutar los lotes siguientes (funciona igual en SSMS y en sqlcmd); al final se apaga.
   Al agregar un incremental nuevo, actualiza aquí su Id en 01, 02 y 03 (lo comprueba B3_3_ScriptGuardTests). */
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NOT NULL   -- anidado: en una BD nueva la tabla aún no existe
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions) AND NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_016_F4-B4.1_registro_clientes')
    BEGIN
        RAISERROR(N'Esta base de datos está en una versión anterior y los consolidados no la actualizan. No se ejecutó nada de este script; los errores que aparezcan después son solo de compilación. Aplica en orden los incrementales de scripts_db/historial/ que falten en dbo.SchemaVersions.', 16, 1);
        SET NOEXEC ON;
    END
END
GO

/* ===== Esquemas (B1.1) ===== */
IF SCHEMA_ID(N'auth')    IS NULL EXEC (N'CREATE SCHEMA auth');
IF SCHEMA_ID(N'catalog') IS NULL EXEC (N'CREATE SCHEMA catalog');
IF SCHEMA_ID(N'sales')   IS NULL EXEC (N'CREATE SCHEMA sales');
IF SCHEMA_ID(N'bot')     IS NULL EXEC (N'CREATE SCHEMA bot');
IF SCHEMA_ID(N'logs')    IS NULL EXEC (N'CREATE SCHEMA logs');
GO

/* ===== dbo ===== */

-- dbo.SchemaVersions: scripts incrementales aplicados a esta BD (B1.1)
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SchemaVersions
    (
        Id          NVARCHAR(200) NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
        AppliedAt   DATETIME2(3)  NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT SYSUTCDATETIME(),
        Block       NVARCHAR(10)  NOT NULL,
        Description NVARCHAR(400) NOT NULL
    );
    CREATE INDEX IX_SchemaVersions_AppliedAt ON dbo.SchemaVersions (AppliedAt DESC);
END
GO

/* ===== logs ===== */

-- logs.ErrorLogs: errores de la aplicación (B1.3)
IF OBJECT_ID(N'logs.ErrorLogs', N'U') IS NULL
BEGIN
    CREATE TABLE logs.ErrorLogs
    (
        Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ErrorLogs PRIMARY KEY,
        OccurredAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_ErrorLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
        Level       NVARCHAR(20)   NOT NULL CONSTRAINT CK_ErrorLogs_Level CHECK (Level IN (N'Warning', N'Error', N'Critical')),
        Source      NVARCHAR(256)  NOT NULL,
        Message     NVARCHAR(2000) NOT NULL,
        StackTrace  NVARCHAR(MAX)  NULL,
        Path        NVARCHAR(512)  NULL,
        UserId      INT            NULL,   -- sin FK: los logs sobreviven a los usuarios (decisión B1.3)
        RequestId   NVARCHAR(128)  NULL,
        Block       NVARCHAR(10)   NULL
    );
    CREATE INDEX IX_ErrorLogs_OccurredAt ON logs.ErrorLogs (OccurredAt DESC);
    CREATE INDEX IX_ErrorLogs_RequestId  ON logs.ErrorLogs (RequestId) WHERE RequestId IS NOT NULL;
    CREATE INDEX IX_ErrorLogs_Block      ON logs.ErrorLogs (Block, OccurredAt DESC) WHERE Block IS NOT NULL;
END
GO

-- logs.EventLogs: hechos importantes del sitio (B1.3)
IF OBJECT_ID(N'logs.EventLogs', N'U') IS NULL
BEGIN
    CREATE TABLE logs.EventLogs
    (
        Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EventLogs PRIMARY KEY,
        OccurredAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_EventLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
        EventType   NVARCHAR(100)  NOT NULL,
        Entity      NVARCHAR(100)  NULL,
        EntityId    NVARCHAR(100)  NULL,
        UserId      INT            NULL,
        Description NVARCHAR(1000) NULL,
        Data        NVARCHAR(MAX)  NULL CONSTRAINT CK_EventLogs_Data CHECK (Data IS NULL OR ISJSON(Data) = 1)
    );
    CREATE INDEX IX_EventLogs_OccurredAt ON logs.EventLogs (OccurredAt DESC);
    CREATE INDEX IX_EventLogs_EventType  ON logs.EventLogs (EventType, OccurredAt DESC);
    CREATE INDEX IX_EventLogs_Entity     ON logs.EventLogs (Entity, EntityId) WHERE Entity IS NOT NULL;
END
GO

-- logs.AnalyticsEvents: analítica del sitio y los bots, sin IP (B1.3)
IF OBJECT_ID(N'logs.AnalyticsEvents', N'U') IS NULL
BEGIN
    CREATE TABLE logs.AnalyticsEvents
    (
        Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AnalyticsEvents PRIMARY KEY,
        OccurredAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_AnalyticsEvents_OccurredAt DEFAULT SYSUTCDATETIME(),
        EventType   NVARCHAR(50)   NOT NULL,
        Channel     NVARCHAR(20)   NOT NULL CONSTRAINT CK_AnalyticsEvents_Channel CHECK (Channel IN (N'Web', N'Telegram', N'WhatsApp')),
        SessionId   NVARCHAR(64)   NULL,
        UserId      INT            NULL,
        Data        NVARCHAR(MAX)  NULL CONSTRAINT CK_AnalyticsEvents_Data CHECK (Data IS NULL OR ISJSON(Data) = 1)
    );
    CREATE INDEX IX_AnalyticsEvents_OccurredAt ON logs.AnalyticsEvents (OccurredAt DESC);
    CREATE INDEX IX_AnalyticsEvents_EventType  ON logs.AnalyticsEvents (EventType, OccurredAt DESC) INCLUDE (Channel);
END
GO


/* ===== auth (F1/B1.5) ===== */

-- auth.Users: cuentas (administración ahora; clientes desde B4.1). Phone en E.164 (+52XXXXXXXXXX).
IF OBJECT_ID(N'auth.Users', N'U') IS NULL
BEGIN
    CREATE TABLE auth.Users
    (
        Id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        Phone              NVARCHAR(16)     NOT NULL CONSTRAINT CK_Users_Phone CHECK (Phone LIKE N'+[1-9]%' AND LEN(Phone) BETWEEN 9 AND 16),
        Email              NVARCHAR(256)    NULL,
        PasswordHash       NVARCHAR(512)    NOT NULL,
        SecurityStamp      UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Users_SecurityStamp DEFAULT NEWID(),
        FailedAttempts     INT              NOT NULL CONSTRAINT DF_Users_FailedAttempts DEFAULT 0,
        LockoutEnd         DATETIME2(3)     NULL,
        MustChangePassword BIT              NOT NULL CONSTRAINT DF_Users_MustChangePassword DEFAULT 0,
        FullName           NVARCHAR(100)    NULL,          -- B4.1: nombre del cliente
        PrivacyAcceptedAt  DATETIME2(3)     NULL,          -- B4.1: aceptó el aviso de privacidad al registrarse
        IsActive          BIT              NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,
        LastLoginAt        DATETIME2(3)     NULL,
        CreatedAt          DATETIME2(3)     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          INT              NULL,
        UpdatedAt          DATETIME2(3)     NULL,
        UpdatedBy          INT              NULL,
        CONSTRAINT UQ_Users_Phone UNIQUE (Phone)
    );
    CREATE UNIQUE INDEX UX_Users_Email ON auth.Users (Email) WHERE Email IS NOT NULL;
END
GO

-- auth.Roles: conjuntos de permisos. Code en inglés (para el código), Name en español (para la interfaz).
IF OBJECT_ID(N'auth.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE auth.Roles
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
        Code        NVARCHAR(50)   NOT NULL CONSTRAINT UQ_Roles_Code UNIQUE,
        Name        NVARCHAR(100)  NOT NULL,
        Description NVARCHAR(300)  NULL,
        IsSystem    BIT            NOT NULL CONSTRAINT DF_Roles_IsSystem DEFAULT 0,
        CreatedAt   DATETIME2(3)   NOT NULL CONSTRAINT DF_Roles_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy   INT            NULL,
        UpdatedAt   DATETIME2(3)   NULL,
        UpdatedBy   INT            NULL
    );
END
GO

-- auth.Permissions: permisos granulares (Modulo.Accion).
IF OBJECT_ID(N'auth.Permissions', N'U') IS NULL
BEGIN
    CREATE TABLE auth.Permissions
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Permissions PRIMARY KEY,
        Code        NVARCHAR(100)  NOT NULL CONSTRAINT UQ_Permissions_Code UNIQUE,
        Description NVARCHAR(300)  NOT NULL,
        Module      NVARCHAR(50)   NOT NULL
    );
END
GO

IF OBJECT_ID(N'auth.RolePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE auth.RolePermissions
    (
        RoleId       INT NOT NULL CONSTRAINT FK_RolePermissions_Roles REFERENCES auth.Roles (Id),
        PermissionId INT NOT NULL CONSTRAINT FK_RolePermissions_Permissions REFERENCES auth.Permissions (Id),
        CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, PermissionId)
    );
    CREATE INDEX IX_RolePermissions_PermissionId ON auth.RolePermissions (PermissionId);
END
GO

IF OBJECT_ID(N'auth.UserRoles', N'U') IS NULL
BEGIN
    CREATE TABLE auth.UserRoles
    (
        UserId INT NOT NULL CONSTRAINT FK_UserRoles_Users REFERENCES auth.Users (Id),
        RoleId INT NOT NULL CONSTRAINT FK_UserRoles_Roles REFERENCES auth.Roles (Id),
        CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId)
    );
    CREATE INDEX IX_UserRoles_RoleId ON auth.UserRoles (RoleId);
END
GO


/* ===== catalog (F2/B2.1) ===== */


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
        RowVer      ROWVERSION     NOT NULL,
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
        RowVer      ROWVERSION     NOT NULL,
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
        RowVer      ROWVERSION     NOT NULL,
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
        UpdatedBy    INT            NULL,
        RowVer       ROWVERSION     NOT NULL
    );
    CREATE INDEX IX_CategoryActions_Category ON catalog.CategoryActions (CategoryId, SortOrder);
END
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
        RowVer      ROWVERSION     NOT NULL,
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
        RowVer      ROWVERSION     NOT NULL,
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

/* ===== dbo: configuración del sitio (F2/B2.2) ===== */

-- dbo.SiteSettings: una fila por ajuste. DataType: Text | Int | Bool | Json. GroupName agrupa el editor de B5.3.
IF OBJECT_ID(N'dbo.SiteSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SiteSettings
    (
        [Key]       NVARCHAR(100)  NOT NULL CONSTRAINT PK_SiteSettings PRIMARY KEY,
        Value       NVARCHAR(4000) NULL,
        DataType    NVARCHAR(10)   NOT NULL CONSTRAINT CK_SiteSettings_DataType CHECK (DataType IN (N'Text', N'Int', N'Bool', N'Json')),
        GroupName   NVARCHAR(50)   NOT NULL,
        Label       NVARCHAR(100)  NOT NULL,
        Description NVARCHAR(300)  NULL,
        SortOrder   INT            NOT NULL CONSTRAINT DF_SiteSettings_SortOrder DEFAULT 0,
        UpdatedAt   DATETIME2(3)   NULL,
        UpdatedBy   INT            NULL,
        CONSTRAINT CK_SiteSettings_Json CHECK (DataType <> N'Json' OR Value IS NULL OR ISJSON(Value) = 1)
    );
END
GO



/* ===== sales: modelo de ventas (F3/B3.1) ===== */

-- sales.OrderStatuses: estados del pedido con su nombre en español. IsFinal = no admite más cambios.
IF OBJECT_ID(N'sales.OrderStatuses', N'U') IS NULL
BEGIN
    CREATE TABLE sales.OrderStatuses
    (
        Code      NVARCHAR(20)  NOT NULL CONSTRAINT PK_OrderStatuses PRIMARY KEY,
        Name      NVARCHAR(50)  NOT NULL,
        SortOrder INT           NOT NULL,
        IsFinal   BIT           NOT NULL CONSTRAINT DF_OrderStatuses_IsFinal DEFAULT 0
    );
END
GO

-- sales.OrderStatusTransitions: transiciones permitidas. Permission = permiso que exige a un usuario del admin;
-- AllowSystem = también la puede hacer el sistema sin usuario (bots, pasarela); RequiresComment = motivo obligatorio.
IF OBJECT_ID(N'sales.OrderStatusTransitions', N'U') IS NULL
BEGIN
    CREATE TABLE sales.OrderStatusTransitions
    (
        FromStatus      NVARCHAR(20) NOT NULL CONSTRAINT FK_OrderStatusTransitions_From REFERENCES sales.OrderStatuses (Code),
        ToStatus        NVARCHAR(20) NOT NULL CONSTRAINT FK_OrderStatusTransitions_To REFERENCES sales.OrderStatuses (Code),
        Permission      NVARCHAR(50) NOT NULL,
        AllowSystem     BIT          NOT NULL CONSTRAINT DF_OrderStatusTransitions_AllowSystem DEFAULT 0,
        RequiresComment BIT          NOT NULL CONSTRAINT DF_OrderStatusTransitions_RequiresComment DEFAULT 0,
        ActionLabel     NVARCHAR(50) NOT NULL,
        CONSTRAINT PK_OrderStatusTransitions PRIMARY KEY (FromStatus, ToStatus),
        CONSTRAINT CK_OrderStatusTransitions_NotSame CHECK (FromStatus <> ToStatus)
    );
END
GO

-- sales.Carts: un carrito por invitado (AnonymousId de la cookie) o por usuario.
IF OBJECT_ID(N'sales.Carts', N'U') IS NULL
BEGIN
    CREATE TABLE sales.Carts
    (
        Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Carts PRIMARY KEY,
        AnonymousId UNIQUEIDENTIFIER  NULL,
        UserId      INT               NULL CONSTRAINT FK_Carts_Users REFERENCES auth.Users (Id) ON DELETE CASCADE, -- B3.2
        CreatedAt   DATETIME2(3)      NOT NULL CONSTRAINT DF_Carts_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedAt   DATETIME2(3)      NOT NULL CONSTRAINT DF_Carts_UpdatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_Carts_Owner CHECK (AnonymousId IS NOT NULL OR UserId IS NOT NULL)
    );
    CREATE UNIQUE INDEX UX_Carts_AnonymousId ON sales.Carts (AnonymousId) WHERE AnonymousId IS NOT NULL;
    CREATE UNIQUE INDEX UX_Carts_UserId ON sales.Carts (UserId) WHERE UserId IS NOT NULL;
    CREATE INDEX IX_Carts_UpdatedAt ON sales.Carts (UpdatedAt);
END
GO

-- sales.CartItems: un elemento (una sola vez, es digital) o un paquete (puede repetirse con otra selección).
IF OBJECT_ID(N'sales.CartItems', N'U') IS NULL
BEGIN
    CREATE TABLE sales.CartItems
    (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CartItems PRIMARY KEY,
        CartId    INT               NOT NULL CONSTRAINT FK_CartItems_Carts REFERENCES sales.Carts (Id) ON DELETE CASCADE,
        ItemId    INT               NULL CONSTRAINT FK_CartItems_Items REFERENCES catalog.Items (Id),
        BundleId  INT               NULL CONSTRAINT FK_CartItems_Bundles REFERENCES catalog.Bundles (Id),
        CreatedAt DATETIME2(3)      NOT NULL CONSTRAINT DF_CartItems_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_CartItems_Kind CHECK ((ItemId IS NULL AND BundleId IS NOT NULL) OR (ItemId IS NOT NULL AND BundleId IS NULL))
    );
    CREATE INDEX IX_CartItems_CartId ON sales.CartItems (CartId);
    CREATE UNIQUE INDEX UX_CartItems_Item ON sales.CartItems (CartId, ItemId) WHERE ItemId IS NOT NULL;
END
GO

-- sales.CartItemComponents: los elementos elegidos para una línea de paquete.
IF OBJECT_ID(N'sales.CartItemComponents', N'U') IS NULL
BEGIN
    CREATE TABLE sales.CartItemComponents
    (
        CartItemId INT NOT NULL CONSTRAINT FK_CartItemComponents_CartItems REFERENCES sales.CartItems (Id) ON DELETE CASCADE,
        ItemId     INT NOT NULL CONSTRAINT FK_CartItemComponents_Items REFERENCES catalog.Items (Id),
        CONSTRAINT PK_CartItemComponents PRIMARY KEY (CartItemId, ItemId)
    );
END
GO

-- sales.Orders: el pedido. Code legible (AV-AAMM-XXXX, 2A); del token del ticket solo se guarda su SHA-256 (3A).
-- Subtotal = suma de precios normales; Total = lo que se paga; Discount = la diferencia (negativa si un paquete no conviene).
IF OBJECT_ID(N'sales.Orders', N'U') IS NULL
BEGIN
    CREATE TABLE sales.Orders
    (
        Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
        Code            NVARCHAR(12)   NOT NULL CONSTRAINT UQ_Orders_Code UNIQUE,
        AccessTokenHash BINARY(32)     NOT NULL,
        UserId          INT            NULL CONSTRAINT FK_Orders_Users REFERENCES auth.Users (Id),
        CustomerName    NVARCHAR(120)  NOT NULL,
        Phone           NVARCHAR(16)   NOT NULL CONSTRAINT CK_Orders_Phone CHECK (Phone LIKE N'+[1-9]%' AND LEN(Phone) BETWEEN 9 AND 16),
        Email           NVARCHAR(256)  NULL,
        Notes           NVARCHAR(500)  NULL,
        Status          NVARCHAR(20)   NOT NULL CONSTRAINT FK_Orders_Status REFERENCES sales.OrderStatuses (Code),
        Subtotal        DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Orders_Subtotal CHECK (Subtotal >= 0),
        Total           DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Orders_Total CHECK (Total > 0),
        Discount        AS CAST(Subtotal - Total AS DECIMAL(10,2)),
        PaymentMethod   NVARCHAR(10)   NOT NULL CONSTRAINT CK_Orders_PaymentMethod CHECK (PaymentMethod IN (N'Transfer', N'Gateway')),
        Channel         NVARCHAR(10)   NOT NULL CONSTRAINT CK_Orders_Channel CHECK (Channel IN (N'Web', N'Telegram', N'WhatsApp')),
        StatusChangedAt DATETIME2(3)   NOT NULL CONSTRAINT DF_Orders_StatusChangedAt DEFAULT SYSUTCDATETIME(),
        IsDeleted       BIT            NOT NULL CONSTRAINT DF_Orders_IsDeleted DEFAULT 0,
        CreatedAt       DATETIME2(3)   NOT NULL CONSTRAINT DF_Orders_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy       INT            NULL,
        UpdatedAt       DATETIME2(3)   NULL,
        UpdatedBy       INT            NULL,
        RowVer          ROWVERSION     NOT NULL,
        CONSTRAINT CK_Orders_Code CHECK (Code LIKE N'AV-[0-9][0-9][0-9][0-9]-____')
    );
    -- Lista del admin (pendientes primero, B3.4), búsqueda por teléfono e historial del cliente (F4).
    CREATE INDEX IX_Orders_Status_CreatedAt ON sales.Orders (Status, CreatedAt) WHERE IsDeleted = 0;
    CREATE INDEX IX_Orders_Phone ON sales.Orders (Phone) WHERE IsDeleted = 0;
    CREATE INDEX IX_Orders_UserId ON sales.Orders (UserId, CreatedAt) WHERE UserId IS NOT NULL AND IsDeleted = 0;
END
GO

-- sales.OrderItems: copia de lo comprado. Un paquete es una línea padre (BundleId, su precio) con componentes
-- hijos (ParentOrderItemId, UnitPrice 0, NormalPrice informativo); cada elemento lleva su tipo de entrega.
IF OBJECT_ID(N'sales.OrderItems', N'U') IS NULL
BEGIN
    CREATE TABLE sales.OrderItems
    (
        Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderItems PRIMARY KEY,
        OrderId           INT            NOT NULL CONSTRAINT FK_OrderItems_Orders REFERENCES sales.Orders (Id),
        ParentOrderItemId INT            NULL CONSTRAINT FK_OrderItems_Parent REFERENCES sales.OrderItems (Id),
        ItemId            INT            NULL CONSTRAINT FK_OrderItems_Items REFERENCES catalog.Items (Id),
        BundleId          INT            NULL CONSTRAINT FK_OrderItems_Bundles REFERENCES catalog.Bundles (Id),
        Name              NVARCHAR(200)  NOT NULL,
        CategoryName      NVARCHAR(100)  NOT NULL,
        NormalPrice       DECIMAL(10,2)  NOT NULL CONSTRAINT CK_OrderItems_NormalPrice CHECK (NormalPrice >= 0),
        UnitPrice         DECIMAL(10,2)  NOT NULL CONSTRAINT CK_OrderItems_UnitPrice CHECK (UnitPrice >= 0),
        PromotionId       INT            NULL,
        PromotionName     NVARCHAR(120)  NULL,
        DeliveryType      NVARCHAR(10)   NULL CONSTRAINT CK_OrderItems_DeliveryType CHECK (DeliveryType IN (N'File', N'Key', N'Link')),
        SortOrder         INT            NOT NULL,
        CONSTRAINT CK_OrderItems_Kind CHECK (
            (BundleId IS NOT NULL AND ItemId IS NULL AND ParentOrderItemId IS NULL AND DeliveryType IS NULL)
            OR (ItemId IS NOT NULL AND BundleId IS NULL AND DeliveryType IS NOT NULL)),
        CONSTRAINT CK_OrderItems_ComponentPrice CHECK (ParentOrderItemId IS NULL OR UnitPrice = 0)
    );
    CREATE INDEX IX_OrderItems_OrderId ON sales.OrderItems (OrderId, SortOrder);
    CREATE INDEX IX_OrderItems_ItemId ON sales.OrderItems (ItemId) WHERE ItemId IS NOT NULL;
END
GO

-- sales.OrderStatusHistory: línea de tiempo. FromStatus NULL = creación. Source: quién originó el cambio.
IF OBJECT_ID(N'sales.OrderStatusHistory', N'U') IS NULL
BEGIN
    CREATE TABLE sales.OrderStatusHistory
    (
        Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderStatusHistory PRIMARY KEY,
        OrderId    INT            NOT NULL CONSTRAINT FK_OrderStatusHistory_Orders REFERENCES sales.Orders (Id),
        FromStatus NVARCHAR(20)   NULL CONSTRAINT FK_OrderStatusHistory_From REFERENCES sales.OrderStatuses (Code),
        ToStatus   NVARCHAR(20)   NOT NULL CONSTRAINT FK_OrderStatusHistory_To REFERENCES sales.OrderStatuses (Code),
        Comment    NVARCHAR(500)  NULL,
        Source     NVARCHAR(10)   NOT NULL CONSTRAINT CK_OrderStatusHistory_Source CHECK (Source IN (N'Web', N'Admin', N'Telegram', N'WhatsApp', N'Gateway', N'System')),
        UserId     INT            NULL,
        CreatedAt  DATETIME2(3)   NOT NULL CONSTRAINT DF_OrderStatusHistory_CreatedAt DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_OrderStatusHistory_OrderId ON sales.OrderStatusHistory (OrderId, Id);
END
GO

-- sales.PaymentReceipts: comprobantes de transferencia (archivo fuera de wwwroot). Status: Pending | Accepted | Rejected.
IF OBJECT_ID(N'sales.PaymentReceipts', N'U') IS NULL
BEGIN
    CREATE TABLE sales.PaymentReceipts
    (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PaymentReceipts PRIMARY KEY,
        OrderId       INT            NOT NULL CONSTRAINT FK_PaymentReceipts_Orders REFERENCES sales.Orders (Id),
        FilePath      NVARCHAR(260)  NOT NULL,
        OriginalName  NVARCHAR(200)  NULL,
        ContentType   NVARCHAR(100)  NOT NULL,
        SizeBytes     INT            NOT NULL CONSTRAINT CK_PaymentReceipts_Size CHECK (SizeBytes > 0),
        Source        NVARCHAR(10)   NOT NULL CONSTRAINT CK_PaymentReceipts_Source CHECK (Source IN (N'Admin', N'Telegram', N'WhatsApp')),
        Status        NVARCHAR(10)   NOT NULL CONSTRAINT DF_PaymentReceipts_Status DEFAULT N'Pending'
                                     CONSTRAINT CK_PaymentReceipts_Status CHECK (Status IN (N'Pending', N'Accepted', N'Rejected')),
        ReviewComment NVARCHAR(500)  NULL,
        CreatedAt     DATETIME2(3)   NOT NULL CONSTRAINT DF_PaymentReceipts_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy     INT            NULL,
        ReviewedAt    DATETIME2(3)   NULL,
        ReviewedBy    INT            NULL
    );
    CREATE INDEX IX_PaymentReceipts_OrderId ON sales.PaymentReceipts (OrderId, Id);
END
GO

-- sales.Deliveries: una por línea de elemento. Value: ruta del archivo, clave cifrada por la app (IsProtected) o enlace.
IF OBJECT_ID(N'sales.Deliveries', N'U') IS NULL
BEGIN
    CREATE TABLE sales.Deliveries
    (
        Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Deliveries PRIMARY KEY,
        OrderItemId  INT             NOT NULL CONSTRAINT FK_Deliveries_OrderItems REFERENCES sales.OrderItems (Id)
                                     CONSTRAINT UQ_Deliveries_OrderItem UNIQUE,
        DeliveryType NVARCHAR(10)    NOT NULL CONSTRAINT CK_Deliveries_Type CHECK (DeliveryType IN (N'File', N'Key', N'Link')),
        Value        NVARCHAR(2000)  NOT NULL,
        IsProtected  BIT             NOT NULL,
        FileName     NVARCHAR(200)   NULL,
        SizeBytes    BIGINT          NULL,          -- B3.6: peso del archivo subido
        FileExpiredAt DATETIME2(3)   NULL,          -- B3.6: el archivo se borró por vencimiento (regla 3C)
        CreatedAt    DATETIME2(3)    NOT NULL CONSTRAINT DF_Deliveries_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy    INT             NULL,
        UpdatedAt    DATETIME2(3)    NULL,
        UpdatedBy    INT             NULL,
        -- Una clave nunca se guarda en texto plano (6A).
        CONSTRAINT CK_Deliveries_KeyProtected CHECK (DeliveryType <> N'Key' OR IsProtected = 1)
    );
END
GO

-- sales.Payments: pagos de la pasarela (F8, A-014). Preparada, sin uso.
IF OBJECT_ID(N'sales.Payments', N'U') IS NULL
BEGIN
    CREATE TABLE sales.Payments
    (
        Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
        OrderId           INT            NOT NULL CONSTRAINT FK_Payments_Orders REFERENCES sales.Orders (Id),
        Provider          NVARCHAR(30)   NOT NULL,
        ProviderReference NVARCHAR(100)  NOT NULL,
        Amount            DECIMAL(10,2)  NOT NULL CONSTRAINT CK_Payments_Amount CHECK (Amount > 0),
        Currency          CHAR(3)        NOT NULL CONSTRAINT DF_Payments_Currency DEFAULT 'MXN',
        Status            NVARCHAR(12)   NOT NULL CONSTRAINT CK_Payments_Status CHECK (Status IN (N'Created', N'Pending', N'Approved', N'Declined', N'Refunded', N'Cancelled')),
        CreatedAt         DATETIME2(3)   NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedAt         DATETIME2(3)   NULL,
        CONSTRAINT UQ_Payments_Reference UNIQUE (Provider, ProviderReference)
    );
    CREATE INDEX IX_Payments_OrderId ON sales.Payments (OrderId);
END
GO

-- Fin del script: apaga la protección de versión y, si se activó, repite el aviso al final (SSMS lo muestra como lo último).
SET NOEXEC OFF;
GO
IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersions) AND NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_016_F4-B4.1_registro_clientes')
        RAISERROR(N'No se aplicó nada: la base de datos está en una versión anterior. Aplica primero los incrementales que falten de scripts_db/historial/.', 16, 1);
END
GO
