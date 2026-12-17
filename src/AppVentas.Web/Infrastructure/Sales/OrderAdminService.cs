using System.Globalization;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Pestañas del listado (3A).</summary>
public static class OrderTabs
{
    public const string Attend = "attend";
    public const string Waiting = "waiting";
    public const string Sent = "sent";
    public const string Closed = "closed";
    public const string All = "all";

    /// <summary>Clave interna, texto del parámetro "vista" en la dirección, etiqueta y estados que incluye.</summary>
    public static readonly IReadOnlyList<(string Key, string Slug, string Label, string[] Statuses)> Items =
    [
        (Attend, "por-atender", "Por atender", [OrderStatuses.ReceiptReceived, OrderStatuses.ToFulfill]),
        (Waiting, "esperando-pago", "Esperando pago", [OrderStatuses.PendingPayment, OrderStatuses.Rejected]),
        (Sent, "enviados", "Enviados", [OrderStatuses.Sent]),
        (Closed, "cerrados", "Cerrados", [OrderStatuses.Completed, OrderStatuses.Cancelled]),
        (All, "todos", "Todos", [.. OrderStatuses.All]),
    ];

    public static string FromSlug(string? slug) => Items.FirstOrDefault(t => t.Slug == slug).Key ?? Attend;
    public static string SlugOf(string key) => Items.First(t => t.Key == key).Slug;

    /// <summary>Pestaña donde vive un estado (para volver al listado desde el detalle).</summary>
    public static string OfStatus(string status) => Items.First(t => t.Key != All && t.Statuses.Contains(status)).Key;
}

/// <summary>Búsqueda del listado. Las fechas ya van en UTC.</summary>
public sealed record OrderSearchQuery(
    string Tab, string? Search, string? PhoneDigits, string? Status, string? Channel, DateTime? FromUtc, DateTime? ToUtc, int Page, int PageSize);

public sealed record OrderSearchPage(
    IReadOnlyList<AdminOrderRowDto> Items, int TotalCount, AdminOrderTabCountsDto Counts, int Page, int PageSize)
{
    public int PageCount => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    public int CountOf(string tab) => tab switch
    {
        OrderTabs.Attend => Counts.Attend,
        OrderTabs.Waiting => Counts.Waiting,
        OrderTabs.Sent => Counts.Sent,
        OrderTabs.Closed => Counts.Closed,
        _ => Counts.All,
    };
}

public sealed record OrderAdminExtras(IReadOnlyList<OrderActorDto> Actors, IReadOnlyList<KeyRevealDto> KeyReveals, int OtherOrdersWithPhone);

/// <summary>Detalle del admin: el pedido, los datos que solo ve el equipo y la máquina de estados.</summary>
public sealed record AdminOrderView(OrderDetail Detail, OrderAdminExtras Extras, OrderStateMachine Machine)
{
    /// <summary>Descargas, claves mostradas y archivos vencidos del lado del cliente (B3.6, 5A).</summary>
    public IReadOnlyList<CustomerActivityDto> CustomerActivity { get; init; } = [];

    /// <summary>Cuándo vence (o venció) cada archivo subido, según la regla de retención (B3.6, 3C).</summary>
    public DeliveryRetentionInfo? Retention { get; init; }

    public string? ActorPhone(int? userId) => userId is null ? null : Extras.Actors.FirstOrDefault(a => a.Id == userId)?.Phone;
}

/// <summary>Entrega capturada en el formulario: un archivo subido, una clave o un enlace (2A: un archivo también puede ser un enlace externo).</summary>
public sealed record DeliveryInput(string Mode, string? Text, Stream? File, string? FileName)
{
    public const string Upload = "File";
    public const string Key = "Key";
    public const string Link = "Link";
}

public interface IOrderAdminService
{
    Task<Result<OrderSearchPage>> SearchAsync(OrderSearchQuery query, CancellationToken ct);

    /// <summary>El detalle por código; null si no existe.</summary>
    Task<Result<AdminOrderView?>> GetAsync(string? code, CancellationToken ct);

    Task<Result<string>> ChangeStatusAsync(int orderId, string toStatus, string? comment, int userId, byte[]? rowVersion, CancellationToken ct);
    Task<Result<int>> AddReceiptAsync(int orderId, Stream content, string? fileName, int userId, CancellationToken ct);
    Task<Result<int>> SaveDeliveryAsync(AdminOrderView view, int orderItemId, DeliveryInput input, int userId, CancellationToken ct);

    /// <summary>Clave descifrada (6A); cada revelación queda en logs.EventLogs con quién y cuándo. Null si no se puede descifrar.</summary>
    Task<Result<string?>> RevealKeyAsync(AdminOrderView view, int deliveryId, int userId, CancellationToken ct);

    Task<Result<string>> RegenerateLinkAsync(int orderId, int userId, CancellationToken ct);
}

/// <summary>Gestión de pedidos en /admin (F3/B3.4). Las reglas de estado y permisos las aplica la BD (B3.1); aquí van los archivos y el registro.</summary>
public sealed class OrderAdminService(
    ISalesRepository repository,
    IOrderService orders,
    IOrderFileStore files,
    IEventLogger events,
    TimeProvider clock,
    DeliveryRetention retention,
    ILogger<OrderAdminService> logger) : IOrderAdminService
{
    public const string KeyRevealedEvent = "Sales.DeliveryKeyRevealed";
    public const int PageSize = 25;
    public static readonly TimeSpan OverdueAfter = TimeSpan.FromHours(48);

    public Task<Result<OrderSearchPage>> SearchAsync(OrderSearchQuery query, CancellationToken ct) =>
        repository.SearchAsync(query, clock.GetUtcNow().UtcDateTime - OverdueAfter, ct);

    public async Task<Result<AdminOrderView?>> GetAsync(string? code, CancellationToken ct)
    {
        var normalized = OrderCodes.NormalizeCode(code);
        if (!OrderCodes.IsValidCode(normalized)) return Result<AdminOrderView?>.Success(null);
        var id = await repository.FindIdByCodeAsync(normalized, ct);
        if (id.IsFailure) return Result<AdminOrderView?>.Failure(id.Code, id.Message, id.Detail);
        if (id.Value is not { } orderId) return Result<AdminOrderView?>.Success(null);

        var detail = await orders.GetAsync(orderId, ct);
        if (detail.IsFailure) return Result<AdminOrderView?>.Failure(detail.Code, detail.Message, detail.Detail);
        if (detail.Value is null) return Result<AdminOrderView?>.Success(null);
        var extras = await repository.GetAdminExtrasAsync(orderId, ct);
        if (extras.IsFailure) return Result<AdminOrderView?>.Failure(extras.Code, extras.Message, extras.Detail);
        var machine = await orders.GetStateMachineAsync(ct);
        if (machine.IsFailure) return Result<AdminOrderView?>.Failure(machine.Code, machine.Message, machine.Detail);
        var activity = await repository.GetCustomerActivityAsync(orderId, ct); // B3.6
        if (activity.IsFailure) return Result<AdminOrderView?>.Failure(activity.Code, activity.Message, activity.Detail);
        return Result<AdminOrderView?>.Success(new AdminOrderView(detail.Value, extras.Value, machine.Value)
        {
            CustomerActivity = activity.Value,
            Retention = retention.For(detail.Value),
        });
    }

    public Task<Result<string>> ChangeStatusAsync(int orderId, string toStatus, string? comment, int userId, byte[]? rowVersion, CancellationToken ct) =>
        orders.ChangeStatusAsync(orderId, toStatus, comment, userId, "Admin", rowVersion, ct);

    public async Task<Result<int>> AddReceiptAsync(int orderId, Stream content, string? fileName, int userId, CancellationToken ct)
    {
        var stored = await files.SaveReceiptAsync(content, fileName, ct);
        if (stored.IsFailure) return Result<int>.Failure(stored.Code, stored.Message, stored.Detail);
        var file = stored.Value;
        var added = await orders.AddReceiptAsync(orderId, new ReceiptInput(file.Path, file.OriginalName, file.ContentType, file.SizeBytes), userId, ct);
        if (added.IsFailure) files.Delete(file.Path); // la BD lo rechazó: no se queda un archivo huérfano
        return added;
    }

    public async Task<Result<int>> SaveDeliveryAsync(AdminOrderView view, int orderItemId, DeliveryInput input, int userId, CancellationToken ct)
    {
        var line = view.Detail.Deliverables.FirstOrDefault(i => i.Id == orderItemId);
        if (line is null) return Invalid<int>("Esa línea no es de este pedido.");
        var previous = view.Detail.Deliveries.FirstOrDefault(d => d.OrderItemId == orderItemId);

        Result<int> saved;
        StoredOrderFile? uploaded = null;
        switch (input.Mode)
        {
            case DeliveryInput.Upload:
                if (input.File is null) return Invalid<int>("Elige el archivo que vas a entregar.");
                // El estado se revisa antes de escribir en disco: no se sube un archivo que la BD va a rechazar.
                if (view.Detail.Order.Status != OrderStatuses.ToFulfill) return Result<int>.Failure(BusinessErrorCode.InvalidTransition,
                    "Las entregas se registran con el pedido «Por realizar».", "Las entregas se registran con el pedido «Por realizar».");
                var stored = await files.SaveDeliveryAsync(input.File, input.FileName, ct);
                if (stored.IsFailure) return Result<int>.Failure(stored.Code, stored.Message, stored.Detail);
                uploaded = stored.Value;
                saved = await orders.SaveDeliveryAsync(orderItemId, "File", uploaded.Path, uploaded.OriginalName ?? "archivo", userId, ct, uploaded.SizeBytes);
                break;
            case DeliveryInput.Key:
                saved = await orders.SaveDeliveryAsync(orderItemId, "Key", input.Text ?? "", null, userId, ct);
                break;
            case DeliveryInput.Link:
                saved = await orders.SaveDeliveryAsync(orderItemId, "Link", input.Text ?? "", null, userId, ct);
                break;
            default:
                return Invalid<int>("Tipo de entrega no válido.");
        }

        if (saved.IsFailure)
        {
            if (uploaded is not null) files.Delete(uploaded.Path);
            return saved;
        }

        // Se reemplazó un archivo: el anterior ya no lo usa nadie.
        if (previous is { DeliveryType: "File" } && previous.Value != uploaded?.Path) files.Delete(previous.Value);
        return saved;
    }

    public async Task<Result<string?>> RevealKeyAsync(AdminOrderView view, int deliveryId, int userId, CancellationToken ct)
    {
        var delivery = view.Detail.Deliveries.FirstOrDefault(d => d.Id == deliveryId && d.DeliveryType == "Key");
        if (delivery is null) return Result<string?>.Failure(BusinessErrorCode.NotFound, "Esa clave no es de este pedido.", "Esa clave no es de este pedido.");

        var value = orders.ReadDeliveryValue(delivery);
        if (value is null) logger.LogWarning("No se pudo descifrar la clave de la entrega {DeliveryId}: ¿se perdieron las llaves de almacen/llaves? (A-020)", deliveryId);

        // Sin registro no se muestra: así cada revelación queda con quién y cuándo (6A). El valor nunca va al registro.
        var logged = await events.LogAsync(KeyRevealedEvent, "Order", view.Detail.Order.Id.ToString(CultureInfo.InvariantCulture),
            "Clave entregada revelada en el admin.", new { deliveryId, orderItemId = delivery.OrderItemId }, userId, ct);
        if (!logged.Saved) return Result<string?>.Failure(BusinessErrorCode.Conflict, "No se pudo registrar quién ve la clave. Intenta de nuevo.", "No se pudo registrar quién ve la clave. Intenta de nuevo.");
        return Result<string?>.Success(value);
    }

    public Task<Result<string>> RegenerateLinkAsync(int orderId, int userId, CancellationToken ct) =>
        orders.RegenerateAccessTokenAsync(orderId, userId, ct);

    private static Result<T> Invalid<T>(string message) => Result<T>.Failure(BusinessErrorCode.InvalidData, message, message);
}
