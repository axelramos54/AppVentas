namespace AppVentas.Web.Models.Dtos;

// F3/B3.1 · Filas de los SPs de ventas (esquema sales).

/// <summary>Estado del pedido (sales.OrderStatuses).</summary>
public sealed class OrderStatusDto
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public int SortOrder { get; init; }
    public bool IsFinal { get; init; }
}

/// <summary>Transición permitida (sales.OrderStatusTransitions).</summary>
public sealed class OrderTransitionDto
{
    public string FromStatus { get; init; } = "";
    public string ToStatus { get; init; } = "";
    public string Permission { get; init; } = "";
    public bool AllowSystem { get; init; }
    public bool RequiresComment { get; init; }
    public string ActionLabel { get; init; } = "";
}

/// <summary>Resultado de crear un pedido (sales.usp_Orders_Create).</summary>
public sealed class OrderCreatedRow
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public decimal Subtotal { get; init; }
    public decimal Total { get; init; }
}

/// <summary>Encabezado de un pedido.</summary>
public sealed class OrderDto
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public int? UserId { get; init; }
    public string CustomerName { get; init; } = "";
    public string Phone { get; init; } = "";
    public string? Email { get; init; }
    public string? Notes { get; init; }
    public string Status { get; init; } = "";
    public string StatusName { get; init; } = "";
    public bool IsFinal { get; init; }
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Total { get; init; }
    public string PaymentMethod { get; init; } = "";
    public string Channel { get; init; } = "";
    public DateTime StatusChangedAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public byte[] RowVer { get; init; } = [];
}

/// <summary>Línea del pedido: elemento suelto, paquete (BundleId) o componente de un paquete (ParentOrderItemId).</summary>
public sealed class OrderItemDto
{
    public int Id { get; init; }
    public int? ParentOrderItemId { get; init; }
    public int? ItemId { get; init; }
    public int? BundleId { get; init; }
    public string Name { get; init; } = "";
    public string CategoryName { get; init; } = "";
    public decimal NormalPrice { get; init; }
    public decimal UnitPrice { get; init; }
    public int? PromotionId { get; init; }
    public string? PromotionName { get; init; }
    public string? DeliveryType { get; init; }
    public int SortOrder { get; init; }

    public bool IsBundle => BundleId is not null;
    public bool IsComponent => ParentOrderItemId is not null;
}

/// <summary>Cambio de estado en la línea de tiempo.</summary>
public sealed class OrderHistoryDto
{
    public int Id { get; init; }
    public string? FromStatus { get; init; }
    public string ToStatus { get; init; } = "";
    public string ToStatusName { get; init; } = "";
    public string? Comment { get; init; }
    public string Source { get; init; } = "";
    public int? UserId { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>Comprobante de transferencia.</summary>
public sealed class PaymentReceiptDto
{
    public int Id { get; init; }
    public string FilePath { get; init; } = "";
    public string? OriginalName { get; init; }
    public string ContentType { get; init; } = "";
    public int SizeBytes { get; init; }
    public string Source { get; init; } = "";
    public string Status { get; init; } = "";
    public string? ReviewComment { get; init; }
    public DateTime CreatedAt { get; init; }
    public int? CreatedBy { get; init; }
    public DateTime? ReviewedAt { get; init; }
    public int? ReviewedBy { get; init; }
}

/// <summary>Entrega de una línea. Value de una clave va cifrado (IsProtected); se descifra solo al mostrarla (B3.6).</summary>
public sealed class DeliveryDto
{
    public int Id { get; init; }
    public int OrderItemId { get; init; }
    public string DeliveryType { get; init; } = "";
    public string Value { get; init; } = "";
    public bool IsProtected { get; init; }
    public string? FileName { get; init; }
    public long? SizeBytes { get; init; }          // B3.6: peso del archivo subido
    public DateTime? FileExpiredAt { get; init; }  // B3.6: se borró por vencimiento
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>Pedido recordado en el navegador (sales.usp_Orders_GetRecent). F3/B3.3.</summary>
public sealed class RecentOrderDto
{
    public string Code { get; init; } = "";
    public string Status { get; init; } = "";
    public string StatusName { get; init; } = "";
    public decimal Total { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>Fila del listado del admin (sales.usp_Orders_Search). F3/B3.4.</summary>
public sealed class AdminOrderRowDto
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public string Phone { get; init; } = "";
    public string Status { get; init; } = "";
    public string StatusName { get; init; } = "";
    public decimal Total { get; init; }
    public string Channel { get; init; } = "";
    public DateTime CreatedAt { get; init; }
    public DateTime StatusChangedAt { get; init; }
    public int LineCount { get; init; }
    public bool IsOverdue { get; init; }
}

/// <summary>Conteo de cada pestaña con los mismos filtros (3A) y los pedidos de más de 48 h sin pagar.</summary>
public sealed class AdminOrderTabCountsDto
{
    public int Attend { get; init; }
    public int Waiting { get; init; }
    public int Sent { get; init; }
    public int Closed { get; init; }
    public int All { get; init; }
    public int Overdue { get; init; }
}

/// <summary>Persona del equipo que aparece en el detalle (se identifica por su teléfono).</summary>
public sealed class OrderActorDto
{
    public int Id { get; init; }
    public string Phone { get; init; } = "";
}

/// <summary>Una clave revelada en el admin (6A).</summary>
public sealed class KeyRevealDto
{
    public DateTime OccurredAt { get; init; }
    public int? UserId { get; init; }
    public int? DeliveryId { get; init; }
}

/// <summary>Pedido para un aviso en tiempo real (F3/B3.5, sales.usp_Orders_GetNotice).</summary>
public sealed class OrderNoticeDto
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public decimal Total { get; init; }
    public string Channel { get; init; } = "";
    public string Status { get; init; } = "";
    public string StatusName { get; init; } = "";
}

/// <summary>Archivo entregado que sigue en disco, con los datos de su pedido para la regla de retención (F3/B3.6).</summary>
public sealed class DeliveryFileCandidateDto
{
    public int DeliveryId { get; init; }
    public int OrderItemId { get; init; }
    public int OrderId { get; init; }
    public string FilePath { get; init; } = "";
    public long? SizeBytes { get; init; }
    public DateTime BaseAt { get; init; }
    public long OrderFileBytes { get; init; }
    public int OrderFileCount { get; init; }
}

/// <summary>Descarga, clave mostrada o archivo vencido del lado del cliente (F3/B3.6, 5A).</summary>
public sealed class CustomerActivityDto
{
    public DateTime OccurredAt { get; init; }
    public string EventType { get; init; } = "";
    public int? DeliveryId { get; init; }
}
