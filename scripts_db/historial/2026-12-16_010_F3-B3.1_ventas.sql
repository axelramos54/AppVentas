/* 2026-12-16_010_F3-B3.1_ventas.sql · F3/B3.1 · 2026-12-16
   Modelo de ventas (decisiones 1A–9A):
   - carritos (invitado por cookie anónima o usuario) con líneas de elemento o de paquete y sus componentes;
   - pedidos con código legible, hash del token del ticket, precios congelados al comprar y paquetes como línea padre (4A);
   - estados y transiciones permitidas en tablas; el SP valida transición (50003), permiso (50005) y motivo (50002);
   - comprobantes, entregas por línea (las claves llegan cifradas desde la app, 6A) y pagos de la pasarela (sin uso, A-014);
   - permiso Orders.Cancel (9A) y datos de transferencia como marcadores (8A).
   Se ejecuta conectado a la BD de destino (sqlcmd -d). Re-ejecutable. Nunca se edita una vez aplicado. */

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* ===== Tablas ===== */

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
        UserId      INT               NULL CONSTRAINT FK_Carts_Users REFERENCES auth.Users (Id),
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


/* ===== Datos ===== */

MERGE sales.OrderStatuses AS t
USING (VALUES
    (N'PendingPayment',  N'Pendiente de pago',    1, 0),
    (N'ReceiptReceived', N'Comprobante recibido', 2, 0),
    (N'Rejected',        N'Rechazada',            3, 0),
    (N'ToFulfill',       N'Por realizar',         4, 0),
    (N'Sent',            N'Enviada',              5, 0),
    (N'Completed',       N'Terminada',            6, 1),
    (N'Cancelled',       N'Cancelada',            7, 1)
) AS s (Code, Name, SortOrder, IsFinal)
ON t.Code = s.Code
WHEN MATCHED THEN UPDATE SET Name = s.Name, SortOrder = s.SortOrder, IsFinal = s.IsFinal
WHEN NOT MATCHED THEN INSERT (Code, Name, SortOrder, IsFinal) VALUES (s.Code, s.Name, s.SortOrder, s.IsFinal);
GO

-- Transiciones (decisión 1A). A «Comprobante recibido» solo se llega registrando un comprobante (usp_PaymentReceipts_Add).
MERGE sales.OrderStatusTransitions AS t
USING (VALUES
    (N'PendingPayment',  N'ReceiptReceived', N'Orders.Confirm', 1, 0, N'Registrar comprobante'),
    (N'PendingPayment',  N'ToFulfill',       N'Orders.Confirm', 1, 0, N'Confirmar pago'),
    (N'PendingPayment',  N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'ReceiptReceived', N'ToFulfill',       N'Orders.Confirm', 1, 0, N'Confirmar pago'),
    (N'ReceiptReceived', N'Rejected',        N'Orders.Confirm', 0, 1, N'Rechazar comprobante'),
    (N'ReceiptReceived', N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'Rejected',        N'ReceiptReceived', N'Orders.Confirm', 1, 0, N'Registrar comprobante'),
    (N'Rejected',        N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'ToFulfill',       N'Sent',            N'Orders.Deliver', 0, 0, N'Marcar como enviada'),
    (N'ToFulfill',       N'Cancelled',       N'Orders.Cancel',  0, 1, N'Cancelar pedido'),
    (N'Sent',            N'Completed',       N'Orders.Deliver', 0, 0, N'Marcar como terminada'),
    (N'Sent',            N'ToFulfill',       N'Orders.Deliver', 0, 1, N'Corregir entrega')
) AS s (FromStatus, ToStatus, Permission, AllowSystem, RequiresComment, ActionLabel)
ON t.FromStatus = s.FromStatus AND t.ToStatus = s.ToStatus
WHEN MATCHED THEN UPDATE SET Permission = s.Permission, AllowSystem = s.AllowSystem, RequiresComment = s.RequiresComment, ActionLabel = s.ActionLabel
WHEN NOT MATCHED THEN INSERT (FromStatus, ToStatus, Permission, AllowSystem, RequiresComment, ActionLabel)
                      VALUES (s.FromStatus, s.ToStatus, s.Permission, s.AllowSystem, s.RequiresComment, s.ActionLabel)
WHEN NOT MATCHED BY SOURCE THEN DELETE;
GO

-- Permiso nuevo (9A): Desarrollador y Administrador lo reciben al crearse.
IF NOT EXISTS (SELECT 1 FROM auth.Permissions WHERE Code = N'Orders.Cancel')
BEGIN
    INSERT INTO auth.Permissions (Code, Description, Module) VALUES (N'Orders.Cancel', N'Cancelar pedidos.', N'Orders');
    INSERT INTO auth.RolePermissions (RoleId, PermissionId)
    SELECT r.Id, p.Id FROM auth.Roles r CROSS JOIN auth.Permissions p
    WHERE r.Code IN (N'Developer', N'Administrator') AND p.Code = N'Orders.Cancel'
      AND NOT EXISTS (SELECT 1 FROM auth.RolePermissions x WHERE x.RoleId = r.Id AND x.PermissionId = p.Id);
END
GO

-- Datos para transferir (8A): marcadores; los reales se capturan en el servidor (SQL ahora, admin en B5.3).
MERGE dbo.SiteSettings AS t
USING (VALUES
    (N'Payment.TransferBank',         N'', N'Text', N'Pagos', N'Banco', N'Banco de la cuenta que recibe las transferencias.', 1),
    (N'Payment.TransferBeneficiary',  N'', N'Text', N'Pagos', N'Titular', N'Nombre del titular de la cuenta.', 2),
    (N'Payment.TransferClabe',        N'', N'Text', N'Pagos', N'CLABE', N'18 dígitos.', 3),
    (N'Payment.TransferCard',         N'', N'Text', N'Pagos', N'Tarjeta (opcional)', N'Para depósitos en OXXO o transferencia a tarjeta. Vacío = no se muestra.', 4),
    (N'Payment.TransferInstructions', N'Usa tu código de pedido como concepto o referencia de la transferencia.', N'Text', N'Pagos', N'Instrucciones', N'Se muestran en el ticket bajo los datos.', 5)
) AS s ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
ON t.[Key] = s.[Key]
WHEN MATCHED THEN UPDATE SET DataType = s.DataType, GroupName = s.GroupName, Label = s.Label, Description = s.Description, SortOrder = s.SortOrder
WHEN NOT MATCHED THEN INSERT ([Key], Value, DataType, GroupName, Label, Description, SortOrder)
                      VALUES (s.[Key], s.Value, s.DataType, s.GroupName, s.Label, s.Description, s.SortOrder);
GO


/* ===== Procedimientos ===== */

/* sales.usp_OrderStatuses_GetAll · F3/B3.1 · 2026-12-16
   Estados con su nombre y transiciones permitidas (dos resultados). */
CREATE OR ALTER PROCEDURE sales.usp_OrderStatuses_GetAll
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Code, Name, SortOrder, IsFinal FROM sales.OrderStatuses ORDER BY SortOrder;
    SELECT FromStatus, ToStatus, Permission, AllowSystem, RequiresComment, ActionLabel
    FROM sales.OrderStatusTransitions ORDER BY FromStatus, ToStatus;
END
GO

/* sales.usp_Orders_Create · F3/B3.1 · 2026-12-16
   Crea un pedido «Pendiente de pago» con precios calculados aquí, nunca los del navegador.
   @Lines: JSON [{"itemId":1},{"bundleId":3,"itemIds":[4,5,6]}]. Un elemento no puede repetirse (ni dentro de paquetes).
   Elementos: activos, con precio (5A); precio vigente con la mejor promoción. Paquetes: vigentes, N elementos elegibles (4A).
   Código repetido → 50004 (la app genera otro); datos no válidos → 50002. Devuelve Id, Code, Subtotal y Total. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_Create
    @Code            NVARCHAR(12),
    @AccessTokenHash BINARY(32),
    @UserId          INT = NULL,
    @CustomerName    NVARCHAR(120),
    @Phone           NVARCHAR(16),
    @Email           NVARCHAR(256) = NULL,
    @Notes           NVARCHAR(500) = NULL,
    @Lines           NVARCHAR(MAX),
    @PaymentMethod   NVARCHAR(10) = N'Transfer',
    @Channel         NVARCHAR(10) = N'Web'
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @CustomerName = NULLIF(LTRIM(RTRIM(@CustomerName)), N'');
    SET @Email = NULLIF(LTRIM(RTRIM(@Email)), N'');
    SET @Notes = NULLIF(LTRIM(RTRIM(@Notes)), N'');
    IF @CustomerName IS NULL THROW 50002, N'Escribe tu nombre.', 1;
    IF @Phone IS NULL OR @Phone NOT LIKE N'+[1-9]%' OR LEN(@Phone) NOT BETWEEN 9 AND 16 OR @Phone LIKE N'+%[^0-9]%'
        THROW 50002, N'El teléfono no es válido.', 1;
    IF @Code IS NULL OR @Code NOT LIKE N'AV-[0-9][0-9][0-9][0-9]-____' THROW 50002, N'Código de pedido no válido.', 1;
    IF @AccessTokenHash IS NULL OR DATALENGTH(@AccessTokenHash) <> 32 THROW 50002, N'Token no válido.', 1;
    IF @PaymentMethod NOT IN (N'Transfer', N'Gateway') OR @Channel NOT IN (N'Web', N'Telegram', N'WhatsApp')
        THROW 50002, N'Método de pago o canal no válido.', 1;
    IF @Lines IS NULL OR ISJSON(@Lines) = 0 THROW 50002, N'El pedido no tiene líneas válidas.', 1;
    IF @UserId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM auth.Users WHERE Id = @UserId) THROW 50001, N'El usuario no existe.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();

    -- Líneas pedidas: Line = posición; ItemId (suelto) o BundleId con sus componentes.
    DECLARE @Requested TABLE (Line INT NOT NULL PRIMARY KEY, ItemId INT NULL, BundleId INT NULL, Components NVARCHAR(MAX) NULL);
    INSERT INTO @Requested (Line, ItemId, BundleId, Components)
    SELECT CAST([key] AS INT) + 1, TRY_CAST(JSON_VALUE(value, N'$.itemId') AS INT), TRY_CAST(JSON_VALUE(value, N'$.bundleId') AS INT),
           JSON_QUERY(value, N'$.itemIds')
    FROM OPENJSON(@Lines);
    IF NOT EXISTS (SELECT 1 FROM @Requested) THROW 50002, N'El pedido está vacío.', 1;
    IF EXISTS (SELECT 1 FROM @Requested WHERE (ItemId IS NULL AND BundleId IS NULL) OR (ItemId IS NOT NULL AND BundleId IS NOT NULL)
                                          OR (BundleId IS NOT NULL AND (Components IS NULL OR ISJSON(Components) = 0)))
        THROW 50002, N'El pedido tiene líneas no válidas.', 1;

    -- Todos los elementos (sueltos y de paquetes), cada uno una sola vez.
    DECLARE @All TABLE (Line INT NOT NULL, ItemId INT NULL);
    INSERT INTO @All (Line, ItemId) SELECT Line, ItemId FROM @Requested WHERE ItemId IS NOT NULL;
    INSERT INTO @All (Line, ItemId)
    SELECT r.Line, TRY_CAST(c.value AS INT) FROM @Requested r CROSS APPLY OPENJSON(r.Components) c WHERE r.BundleId IS NOT NULL;
    IF EXISTS (SELECT 1 FROM @All WHERE ItemId IS NULL) THROW 50002, N'El pedido tiene elementos no válidos.', 1;
    IF EXISTS (SELECT ItemId FROM @All GROUP BY ItemId HAVING COUNT(*) > 1) THROW 50002, N'Un elemento aparece más de una vez en el pedido.', 1;

    -- Precios vigentes de cada elemento.
    DECLARE @Priced TABLE (ItemId INT NOT NULL PRIMARY KEY, CategoryId INT NOT NULL, Name NVARCHAR(200) NOT NULL, CategoryName NVARCHAR(100) NOT NULL,
                           Price DECIMAL(10,2) NOT NULL, FinalPrice DECIMAL(10,2) NOT NULL, PromotionId INT NULL, PromotionName NVARCHAR(120) NULL,
                           DeliveryType NVARCHAR(10) NOT NULL);
    INSERT INTO @Priced (ItemId, CategoryId, Name, CategoryName, Price, FinalPrice, PromotionId, PromotionName, DeliveryType)
    SELECT i.Id, i.CategoryId, i.Name, c.Name, i.Price, COALESCE(pr.PromoPrice, i.Price), pr.PromotionId, p.Name, i.DeliveryType
    FROM @All a
    JOIN catalog.Items i ON i.Id = a.ItemId
    JOIN catalog.Categories c ON c.Id = i.CategoryId
    OUTER APPLY catalog.tvf_ItemPromotion(i.Id, i.CategoryId, i.Price, @Now) pr
    LEFT JOIN catalog.Promotions p ON p.Id = pr.PromotionId
    WHERE i.IsActive = 1 AND c.IsActive = 1 AND i.IsPriceOnRequest = 0 AND i.Price IS NOT NULL;
    IF (SELECT COUNT(*) FROM @Priced) <> (SELECT COUNT(*) FROM @All)
        THROW 50002, N'Algún elemento ya no está disponible o no tiene precio.', 1;

    -- Paquetes: vigentes, exactamente N componentes, todos elegibles y de su categoría.
    DECLARE @Bundles TABLE (Line INT NOT NULL PRIMARY KEY, BundleId INT NOT NULL, Name NVARCHAR(120) NOT NULL, CategoryName NVARCHAR(100) NOT NULL, Price DECIMAL(10,2) NOT NULL);
    INSERT INTO @Bundles (Line, BundleId, Name, CategoryName, Price)
    SELECT r.Line, b.Id, b.Name, c.Name, b.Price
    FROM @Requested r
    JOIN catalog.Bundles b ON b.Id = r.BundleId
    JOIN catalog.Categories c ON c.Id = b.CategoryId
    WHERE b.IsActive = 1 AND c.IsActive = 1
      AND (b.StartsAt IS NULL OR b.StartsAt <= @Now) AND (b.EndsAt IS NULL OR b.EndsAt > @Now)
      AND b.ItemCount = (SELECT COUNT(*) FROM @All a WHERE a.Line = r.Line)
      AND NOT EXISTS (SELECT 1 FROM @All a JOIN @Priced x ON x.ItemId = a.ItemId
                      WHERE a.Line = r.Line
                        AND (x.CategoryId <> b.CategoryId
                             OR (b.Scope = N'Items' AND NOT EXISTS (SELECT 1 FROM catalog.BundleItems bi WHERE bi.BundleId = b.Id AND bi.ItemId = x.ItemId))));
    IF (SELECT COUNT(*) FROM @Bundles) <> (SELECT COUNT(*) FROM @Requested WHERE BundleId IS NOT NULL)
        THROW 50002, N'Algún paquete ya no está vigente o su selección no es válida.', 1;

    -- Totales: los sueltos con su precio vigente; los paquetes con su precio (los componentes cuentan su precio normal en el subtotal).
    DECLARE @Subtotal DECIMAL(10,2) = (SELECT SUM(Price) FROM @Priced);
    DECLARE @Total DECIMAL(10,2) = ISNULL((SELECT SUM(x.FinalPrice) FROM @Requested r JOIN @Priced x ON x.ItemId = r.ItemId), 0)
                                 + ISNULL((SELECT SUM(Price) FROM @Bundles), 0);
    IF @Total <= 0 THROW 50002, N'El total del pedido debe ser mayor que cero.', 1;
    IF EXISTS (SELECT 1 FROM sales.Orders WHERE Code = @Code) THROW 50004, N'El código de pedido ya existe.', 1;

    BEGIN TRANSACTION;
    INSERT INTO sales.Orders (Code, AccessTokenHash, UserId, CustomerName, Phone, Email, Notes, Status, Subtotal, Total,
                              PaymentMethod, Channel, StatusChangedAt, CreatedAt, CreatedBy)
    VALUES (@Code, @AccessTokenHash, @UserId, @CustomerName, @Phone, @Email, @Notes, N'PendingPayment', @Subtotal, @Total,
            @PaymentMethod, @Channel, @Now, @Now, @UserId);
    DECLARE @OrderId INT = SCOPE_IDENTITY();

    -- Elementos sueltos.
    INSERT INTO sales.OrderItems (OrderId, ItemId, Name, CategoryName, NormalPrice, UnitPrice, PromotionId, PromotionName, DeliveryType, SortOrder)
    SELECT @OrderId, x.ItemId, x.Name, x.CategoryName, x.Price, x.FinalPrice, x.PromotionId, x.PromotionName, x.DeliveryType, r.Line * 100
    FROM @Requested r JOIN @Priced x ON x.ItemId = r.ItemId;

    -- Paquetes: la línea padre y sus componentes a $0 (sin promociones: el paquete usa precios normales).
    INSERT INTO sales.OrderItems (OrderId, BundleId, Name, CategoryName, NormalPrice, UnitPrice, SortOrder)
    SELECT @OrderId, b.BundleId, b.Name, b.CategoryName,
           (SELECT SUM(x.Price) FROM @All a JOIN @Priced x ON x.ItemId = a.ItemId WHERE a.Line = b.Line), b.Price, b.Line * 100
    FROM @Bundles b;
    INSERT INTO sales.OrderItems (OrderId, ParentOrderItemId, ItemId, Name, CategoryName, NormalPrice, UnitPrice, DeliveryType, SortOrder)
    SELECT @OrderId, parent.Id, x.ItemId, x.Name, x.CategoryName, x.Price, 0, x.DeliveryType,
           b.Line * 100 + ROW_NUMBER() OVER (PARTITION BY b.Line ORDER BY x.Name, x.ItemId)
    FROM @Bundles b
    JOIN sales.OrderItems parent ON parent.OrderId = @OrderId AND parent.BundleId = b.BundleId AND parent.SortOrder = b.Line * 100
    JOIN @All a ON a.Line = b.Line
    JOIN @Priced x ON x.ItemId = a.ItemId;

    INSERT INTO sales.OrderStatusHistory (OrderId, FromStatus, ToStatus, Source, UserId, CreatedAt)
    VALUES (@OrderId, NULL, N'PendingPayment', @Channel, @UserId, @Now);
    COMMIT TRANSACTION;

    SELECT @OrderId AS Id, @Code AS Code, @Subtotal AS Subtotal, @Total AS Total;
END
GO

/* sales.usp_Orders_GetDetail · F3/B3.1 · 2026-12-16
   Un pedido con todo lo suyo (cinco resultados: pedido, líneas, línea de tiempo, comprobantes y entregas).
   Por @Id (admin) o por @Code + @AccessTokenHash (ticket del cliente). Si no coincide no devuelve filas: la app responde 404. */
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

    SELECT d.Id, d.OrderItemId, d.DeliveryType, d.Value, d.IsProtected, d.FileName, d.CreatedAt, d.UpdatedAt
    FROM sales.Deliveries d JOIN sales.OrderItems i ON i.Id = d.OrderItemId
    WHERE i.OrderId = @OrderId ORDER BY i.SortOrder, d.Id;
END
GO

/* sales.usp_Orders_ChangeStatus · F3/B3.1 · 2026-12-16
   Cambia el estado si la transición existe (si no, 50003). Con @UserId exige el permiso de la transición (50005);
   sin usuario solo las marcadas AllowSystem. Motivo obligatorio donde se pide (50002). @RowVersion vieja → 50004.
   Reglas extra: «Enviada» exige una entrega en cada elemento; confirmar o rechazar resuelve los comprobantes pendientes;
   la primera confirmación suma 1 a OrderCount de cada elemento (cancelar después lo resta). Devuelve el estado nuevo. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_ChangeStatus
    @OrderId    INT,
    @ToStatus   NVARCHAR(20),
    @Comment    NVARCHAR(500) = NULL,
    @UserId     INT = NULL,
    @Source     NVARCHAR(10) = N'Admin',
    @RowVersion BINARY(8) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    SET @Comment = NULLIF(LTRIM(RTRIM(@Comment)), N'');
    IF @Source NOT IN (N'Web', N'Admin', N'Telegram', N'WhatsApp', N'Gateway', N'System') THROW 50002, N'Origen no válido.', 1;
    IF @ToStatus = N'ReceiptReceived' THROW 50003, N'Este estado se alcanza registrando un comprobante.', 1;

    BEGIN TRANSACTION;
    DECLARE @From NVARCHAR(20), @Version BINARY(8);
    SELECT @From = Status, @Version = RowVer FROM sales.Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = @OrderId AND IsDeleted = 0;
    IF @From IS NULL THROW 50001, N'El pedido no existe.', 1;
    IF @RowVersion IS NOT NULL AND @RowVersion <> @Version
        THROW 50004, N'Otra persona cambió este pedido mientras lo veías. Actualiza la página e intenta de nuevo.', 1;

    DECLARE @Permission NVARCHAR(50), @AllowSystem BIT, @RequiresComment BIT;
    SELECT @Permission = Permission, @AllowSystem = AllowSystem, @RequiresComment = RequiresComment
    FROM sales.OrderStatusTransitions WHERE FromStatus = @From AND ToStatus = @ToStatus;
    IF @Permission IS NULL
    BEGIN
        DECLARE @Message NVARCHAR(300) = CONCAT(N'No se puede pasar de «', (SELECT Name FROM sales.OrderStatuses WHERE Code = @From),
            N'» a «', ISNULL((SELECT Name FROM sales.OrderStatuses WHERE Code = @ToStatus), @ToStatus), N'».');
        THROW 50003, @Message, 1;
    END
    IF @UserId IS NULL AND @AllowSystem = 0 THROW 50005, N'Esta acción la hace una persona del equipo.', 1;
    IF @UserId IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM auth.UserRoles ur
        JOIN auth.RolePermissions rp ON rp.RoleId = ur.RoleId
        JOIN auth.Permissions p ON p.Id = rp.PermissionId
        WHERE ur.UserId = @UserId AND p.Code = @Permission)
        THROW 50005, N'No tienes permiso para esta acción.', 1;
    IF @RequiresComment = 1 AND @Comment IS NULL THROW 50002, N'Escribe el motivo.', 1;
    IF @ToStatus = N'Sent' AND EXISTS (
        SELECT 1 FROM sales.OrderItems i
        WHERE i.OrderId = @OrderId AND i.ItemId IS NOT NULL
          AND NOT EXISTS (SELECT 1 FROM sales.Deliveries d WHERE d.OrderItemId = i.Id))
        THROW 50003, N'Falta registrar la entrega de algún elemento.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    DECLARE @WasConfirmed BIT = CASE WHEN EXISTS (SELECT 1 FROM sales.OrderStatusHistory WHERE OrderId = @OrderId AND ToStatus = N'ToFulfill') THEN 1 ELSE 0 END;

    UPDATE sales.Orders SET Status = @ToStatus, StatusChangedAt = @Now, UpdatedAt = @Now, UpdatedBy = @UserId WHERE Id = @OrderId;
    INSERT INTO sales.OrderStatusHistory (OrderId, FromStatus, ToStatus, Comment, Source, UserId, CreatedAt)
    VALUES (@OrderId, @From, @ToStatus, @Comment, @Source, @UserId, @Now);

    -- Comprobantes pendientes: aceptados al confirmar el pago, rechazados con el motivo.
    IF @ToStatus IN (N'ToFulfill', N'Rejected') AND @From IN (N'PendingPayment', N'ReceiptReceived')
        UPDATE sales.PaymentReceipts
        SET Status = CASE @ToStatus WHEN N'ToFulfill' THEN N'Accepted' ELSE N'Rejected' END,
            ReviewComment = @Comment, ReviewedAt = @Now, ReviewedBy = @UserId
        WHERE OrderId = @OrderId AND Status = N'Pending';

    -- «Más pedidos» (botón Populares): cuenta cada pedido pagado una sola vez.
    IF @ToStatus = N'ToFulfill' AND @WasConfirmed = 0
        UPDATE ci SET OrderCount = ci.OrderCount + 1
        FROM catalog.Items ci WHERE ci.Id IN (SELECT ItemId FROM sales.OrderItems WHERE OrderId = @OrderId AND ItemId IS NOT NULL);
    IF @ToStatus = N'Cancelled' AND @WasConfirmed = 1
        UPDATE ci SET OrderCount = CASE WHEN ci.OrderCount > 0 THEN ci.OrderCount - 1 ELSE 0 END
        FROM catalog.Items ci WHERE ci.Id IN (SELECT ItemId FROM sales.OrderItems WHERE OrderId = @OrderId AND ItemId IS NOT NULL);
    COMMIT TRANSACTION;

    SELECT @ToStatus;
END
GO

/* sales.usp_PaymentReceipts_Add · F3/B3.1 · 2026-12-16
   Registra un comprobante (el archivo ya está guardado) y pasa el pedido a «Comprobante recibido».
   Solo desde «Pendiente de pago» o «Rechazada» (si no, 50003). Admin con Orders.Confirm o un bot (sin usuario). Devuelve el Id. */
CREATE OR ALTER PROCEDURE sales.usp_PaymentReceipts_Add
    @OrderId      INT,
    @FilePath     NVARCHAR(260),
    @OriginalName NVARCHAR(200) = NULL,
    @ContentType  NVARCHAR(100),
    @SizeBytes    INT,
    @Source       NVARCHAR(10) = N'Admin',
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @Source NOT IN (N'Admin', N'Telegram', N'WhatsApp') OR NULLIF(@FilePath, N'') IS NULL OR @SizeBytes IS NULL OR @SizeBytes <= 0
        THROW 50002, N'Comprobante no válido.', 1;
    IF @UserId IS NULL AND @Source = N'Admin' THROW 50005, N'Falta el usuario que registra el comprobante.', 1;
    IF @UserId IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM auth.UserRoles ur JOIN auth.RolePermissions rp ON rp.RoleId = ur.RoleId JOIN auth.Permissions p ON p.Id = rp.PermissionId
        WHERE ur.UserId = @UserId AND p.Code = N'Orders.Confirm')
        THROW 50005, N'No tienes permiso para esta acción.', 1;

    BEGIN TRANSACTION;
    DECLARE @From NVARCHAR(20) = (SELECT Status FROM sales.Orders WITH (UPDLOCK, HOLDLOCK) WHERE Id = @OrderId AND IsDeleted = 0);
    IF @From IS NULL THROW 50001, N'El pedido no existe.', 1;
    IF NOT EXISTS (SELECT 1 FROM sales.OrderStatusTransitions WHERE FromStatus = @From AND ToStatus = N'ReceiptReceived')
        THROW 50003, N'Este pedido ya no espera comprobante.', 1;

    DECLARE @Now DATETIME2(3) = SYSUTCDATETIME();
    INSERT INTO sales.PaymentReceipts (OrderId, FilePath, OriginalName, ContentType, SizeBytes, Source, CreatedAt, CreatedBy)
    VALUES (@OrderId, @FilePath, @OriginalName, @ContentType, @SizeBytes, @Source, @Now, @UserId);
    DECLARE @ReceiptId INT = SCOPE_IDENTITY();
    UPDATE sales.Orders SET Status = N'ReceiptReceived', StatusChangedAt = @Now, UpdatedAt = @Now, UpdatedBy = @UserId WHERE Id = @OrderId;
    INSERT INTO sales.OrderStatusHistory (OrderId, FromStatus, ToStatus, Source, UserId, CreatedAt)
    VALUES (@OrderId, @From, N'ReceiptReceived', @Source, @UserId, @Now);
    COMMIT TRANSACTION;

    SELECT @ReceiptId;
END
GO

/* sales.usp_Deliveries_Save · F3/B3.1 · 2026-12-16
   Guarda (o reemplaza) la entrega de una línea de elemento mientras el pedido está «Por realizar» (si no, 50003).
   Una clave debe llegar cifrada (@IsProtected = 1). Devuelve el Id. */
CREATE OR ALTER PROCEDURE sales.usp_Deliveries_Save
    @OrderItemId  INT,
    @DeliveryType NVARCHAR(10),
    @Value        NVARCHAR(2000),
    @IsProtected  BIT,
    @FileName     NVARCHAR(200) = NULL,
    @UserId       INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @DeliveryType NOT IN (N'File', N'Key', N'Link') OR NULLIF(LTRIM(RTRIM(@Value)), N'') IS NULL THROW 50002, N'Entrega no válida.', 1;
    IF @DeliveryType = N'Key' AND @IsProtected = 0 THROW 50002, N'Una clave no se guarda sin cifrar.', 1;
    IF @DeliveryType = N'Link' AND @Value NOT LIKE N'https://%' AND @Value NOT LIKE N'http://%' THROW 50002, N'El enlace debe empezar con https://.', 1;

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
    SET DeliveryType = @DeliveryType, Value = @Value, IsProtected = @IsProtected, FileName = @FileName, UpdatedAt = @Now, UpdatedBy = @UserId
    WHERE OrderItemId = @OrderItemId;
    IF @@ROWCOUNT = 0
        INSERT INTO sales.Deliveries (OrderItemId, DeliveryType, Value, IsProtected, FileName, CreatedAt, CreatedBy)
        VALUES (@OrderItemId, @DeliveryType, @Value, @IsProtected, @FileName, @Now, @UserId);
    UPDATE sales.Orders SET UpdatedAt = @Now, UpdatedBy = @UserId
    WHERE Id = (SELECT OrderId FROM sales.OrderItems WHERE Id = @OrderItemId);
    COMMIT TRANSACTION;

    SELECT Id FROM sales.Deliveries WHERE OrderItemId = @OrderItemId;
END
GO

/* sales.usp_Orders_SetAccessToken · F3/B3.1 · 2026-12-16
   Reemplaza el hash del token del ticket (3A): el enlace anterior deja de funcionar. */
CREATE OR ALTER PROCEDURE sales.usp_Orders_SetAccessToken
    @OrderId         INT,
    @AccessTokenHash BINARY(32),
    @UserId          INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @AccessTokenHash IS NULL OR DATALENGTH(@AccessTokenHash) <> 32 THROW 50002, N'Token no válido.', 1;
    UPDATE sales.Orders SET AccessTokenHash = @AccessTokenHash, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UserId
    WHERE Id = @OrderId AND IsDeleted = 0;
    IF @@ROWCOUNT = 0 THROW 50001, N'El pedido no existe.', 1;
    SELECT 1;
END
GO


/* catalog.usp_Catalog_DeleteDev · F2/B2.1 · 2026-12-15 · actualizado F3/B3.1 · 2026-12-16
   Borra físicamente una categoría de prueba (dev-) con todo lo suyo, incluidos los pedidos y carritos que la usan.
   Cualquier otra → 50005. */
CREATE OR ALTER PROCEDURE catalog.usp_Catalog_DeleteDev
    @CategoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WHERE Id = @CategoryId AND Slug LIKE N'dev-%')
        THROW 50005, N'Solo se pueden borrar categorías de prueba (dev-).', 1;

    BEGIN TRANSACTION;
    -- Pedidos y carritos con elementos o paquetes de esta categoría (solo existen en pruebas).
    DECLARE @Orders TABLE (Id INT PRIMARY KEY);
    INSERT INTO @Orders (Id)
    SELECT DISTINCT oi.OrderId FROM sales.OrderItems oi
    LEFT JOIN catalog.Items i ON i.Id = oi.ItemId
    LEFT JOIN catalog.Bundles b ON b.Id = oi.BundleId
    WHERE i.CategoryId = @CategoryId OR b.CategoryId = @CategoryId;
    DELETE d FROM sales.Deliveries d JOIN sales.OrderItems oi ON oi.Id = d.OrderItemId WHERE oi.OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.PaymentReceipts WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.Payments WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.OrderStatusHistory WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.OrderItems WHERE OrderId IN (SELECT Id FROM @Orders) AND ParentOrderItemId IS NOT NULL;
    DELETE FROM sales.OrderItems WHERE OrderId IN (SELECT Id FROM @Orders);
    DELETE FROM sales.Orders WHERE Id IN (SELECT Id FROM @Orders);
    DELETE c FROM sales.CartItemComponents c JOIN catalog.Items i ON i.Id = c.ItemId WHERE i.CategoryId = @CategoryId;
    DELETE ci FROM sales.CartItems ci LEFT JOIN catalog.Items i ON i.Id = ci.ItemId LEFT JOIN catalog.Bundles b ON b.Id = ci.BundleId
    WHERE i.CategoryId = @CategoryId OR b.CategoryId = @CategoryId;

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

/* ===== Registro ===== */
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Id = N'2026-12-16_010_F3-B3.1_ventas')
    INSERT INTO dbo.SchemaVersions (Id, Block, Description)
    VALUES (N'2026-12-16_010_F3-B3.1_ventas', N'B3.1', N'Modelo de ventas: carritos, pedidos, estados, comprobantes, entregas y pagos.');
GO
