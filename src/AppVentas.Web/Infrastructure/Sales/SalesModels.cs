using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Códigos de estado del pedido (sales.OrderStatuses). F3/B3.1, decisión 1A.</summary>
public static class OrderStatuses
{
    public const string PendingPayment = "PendingPayment";
    public const string ReceiptReceived = "ReceiptReceived";
    public const string Rejected = "Rejected";
    public const string ToFulfill = "ToFulfill";
    public const string Sent = "Sent";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly IReadOnlyList<string> All = [PendingPayment, ReceiptReceived, Rejected, ToFulfill, Sent, Completed, Cancelled];
}

/// <summary>Valores permitidos de canal, método de pago, origen y tipo de entrega.</summary>
public static class SalesCodes
{
    public static readonly IReadOnlyList<string> Channels = ["Web", "Telegram", "WhatsApp"];
    public static readonly IReadOnlyList<string> PaymentMethods = ["Transfer", "Gateway"];
    public static readonly IReadOnlyList<string> Sources = ["Web", "Admin", "Telegram", "WhatsApp", "Gateway", "System"];
    public static readonly IReadOnlyList<string> ReceiptSources = ["Admin", "Telegram", "WhatsApp"];
    public static readonly IReadOnlyList<string> DeliveryTypes = ["File", "Key", "Link"];
}

/// <summary>Línea pedida: un elemento suelto, o un paquete con los elementos elegidos.</summary>
public sealed record OrderLineInput(int? ItemId, int? BundleId = null, IReadOnlyList<int>? ItemIds = null)
{
    public static OrderLineInput Item(int itemId) => new(itemId);
    public static OrderLineInput Bundle(int bundleId, IReadOnlyList<int> itemIds) => new(null, bundleId, itemIds);
}

/// <summary>Datos para crear un pedido. Los precios no viajan: los calcula el SP.</summary>
public sealed record OrderCreateInput(
    string CustomerName, string Phone, string? Email, string? Notes, IReadOnlyList<OrderLineInput> Lines,
    int? UserId = null, string PaymentMethod = "Transfer", string Channel = "Web");

/// <summary>Pedido creado. AccessToken solo existe aquí (en la BD queda su hash): va en el enlace del ticket.</summary>
public sealed record OrderCreated(int Id, string Code, string AccessToken, decimal Subtotal, decimal Total);

/// <summary>Comprobante ya guardado en disco que se registra en un pedido.</summary>
public sealed record ReceiptInput(string FilePath, string? OriginalName, string ContentType, int SizeBytes, string Source = "Admin");

/// <summary>Estados y transiciones (datos fijos, se cachean).</summary>
public sealed record OrderStateMachine(IReadOnlyList<OrderStatusDto> Statuses, IReadOnlyList<OrderTransitionDto> Transitions)
{
    public string NameOf(string code) => Statuses.FirstOrDefault(s => s.Code == code)?.Name ?? code;

    public IReadOnlyList<OrderTransitionDto> From(string status) => Transitions.Where(t => t.FromStatus == status).ToList();

    public bool Allows(string from, string to) => Transitions.Any(t => t.FromStatus == from && t.ToStatus == to);
}

/// <summary>Un pedido con sus líneas, línea de tiempo, comprobantes y entregas.</summary>
public sealed record OrderDetail(
    OrderDto Order, IReadOnlyList<OrderItemDto> Items, IReadOnlyList<OrderHistoryDto> History,
    IReadOnlyList<PaymentReceiptDto> Receipts, IReadOnlyList<DeliveryDto> Deliveries)
{
    /// <summary>Líneas principales en orden: elementos sueltos y paquetes (sin sus componentes).</summary>
    public IReadOnlyList<OrderItemDto> Lines => Items.Where(i => !i.IsComponent).OrderBy(i => i.SortOrder).ToList();

    public IReadOnlyList<OrderItemDto> ComponentsOf(int bundleLineId) =>
        Items.Where(i => i.ParentOrderItemId == bundleLineId).OrderBy(i => i.SortOrder).ToList();

    /// <summary>Líneas que se entregan (elementos sueltos y componentes de paquetes).</summary>
    public IReadOnlyList<OrderItemDto> Deliverables => Items.Where(i => i.ItemId is not null).OrderBy(i => i.SortOrder).ToList();

    public DeliveryDto? DeliveryOf(int orderItemId) => Deliveries.FirstOrDefault(d => d.OrderItemId == orderItemId);

    public bool AllDelivered => Deliverables.All(i => DeliveryOf(i.Id) is not null);
}

/// <summary>Datos de un aviso en tiempo real (B3.5): el pedido (si se indicó) y el contador «Por atender».</summary>
public sealed record OrderNoticeData(Models.Dtos.OrderNoticeDto? Order, int Attend);
