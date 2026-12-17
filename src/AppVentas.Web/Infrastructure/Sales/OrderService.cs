using AppVentas.Web.Infrastructure.Realtime;
using AppVentas.Web.Models.Dtos;
using System.Globalization;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Eventos de ventas en logs.EventLogs. Nunca llevan el token ni el valor de una entrega.</summary>
public static class SalesEvents
{
    public const string OrderCreated = "Sales.OrderCreated";
    public const string StatusChanged = "Sales.StatusChanged";
    public const string ReceiptAdded = "Sales.ReceiptAdded";
    public const string DeliverySaved = "Sales.DeliverySaved";
    public const string AccessTokenRegenerated = "Sales.AccessTokenRegenerated";
    public const string CartMergeFailed = "Sales.CartMergeFailed";   // B3.2
    public const string DeliveryDownloaded = "Sales.DeliveryDownloaded";   // B3.6: el cliente descargó un archivo
    public const string DeliveryKeyShown = "Sales.DeliveryKeyShown";       // B3.6: el cliente mostró una clave (nunca el valor)
    public const string DeliveryFileExpired = "Sales.DeliveryFileExpired"; // B3.6: archivo borrado por vencimiento (regla 3C)
}

/// <summary>Pedidos: creación con código y token, consulta del ticket, máquina de estados, comprobantes y entregas. F3/B3.1.</summary>
public interface IOrderService
{
    Task<Result<OrderStateMachine>> GetStateMachineAsync(CancellationToken ct);
    Task<Result<OrderCreated>> CreateAsync(OrderCreateInput input, CancellationToken ct);

    /// <summary>Ticket del cliente: código + token del enlace. Null si no coincide (la página responde 404).</summary>
    Task<Result<OrderDetail?>> GetForCustomerAsync(string? code, string? token, CancellationToken ct);

    /// <summary>Estado de los tickets recordados en el navegador (B3.3, 4A): solo los que coinciden en código y token.</summary>
    Task<Result<IReadOnlyList<RecentOrderDto>>> GetRecentAsync(IReadOnlyList<RecentTicket> tickets, CancellationToken ct);

    Task<Result<OrderDetail?>> GetAsync(int orderId, CancellationToken ct);
    Task<Result<string>> ChangeStatusAsync(int orderId, string toStatus, string? comment, int? userId, string source, byte[]? rowVersion, CancellationToken ct);
    Task<Result<int>> AddReceiptAsync(int orderId, ReceiptInput receipt, int? userId, CancellationToken ct);
    Task<Result<int>> SaveDeliveryAsync(int orderItemId, string deliveryType, string value, string? fileName, int? userId, CancellationToken ct, long? sizeBytes = null);

    /// <summary>Valor visible de una entrega (la clave descifrada). Null si no se puede descifrar.</summary>
    string? ReadDeliveryValue(Models.Dtos.DeliveryDto delivery);

    /// <summary>Nuevo enlace del ticket (3A): el anterior deja de funcionar. Devuelve el token nuevo.</summary>
    Task<Result<string>> RegenerateAccessTokenAsync(int orderId, int? userId, CancellationToken ct);
}

public sealed class OrderService(
    ISalesRepository repository,
    IDeliveryProtector protector,
    IEventLogger events,
    IOrderNotifier notifier,
    IMemoryCache cache,
    TimeProvider clock,
    IOptions<RegionalSettings> regional) : IOrderService
{
    public const int MaxCodeAttempts = 5;
    private const string StateMachineKey = "sales:state-machine";

    public async Task<Result<OrderStateMachine>> GetStateMachineAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(StateMachineKey, out OrderStateMachine? cached) && cached is not null) return Result<OrderStateMachine>.Success(cached);
        var loaded = await repository.GetStateMachineAsync(ct);
        if (loaded.IsSuccess) cache.Set(StateMachineKey, loaded.Value, TimeSpan.FromHours(1));
        return loaded;
    }

    public async Task<Result<OrderCreated>> CreateAsync(OrderCreateInput input, CancellationToken ct)
    {
        var name = input.CustomerName?.Trim() ?? "";
        if (name.Length is 0 or > 120) return Invalid<OrderCreated>("Escribe tu nombre (hasta 120 caracteres).");
        if (!PhoneNumber.TryNormalize(input.Phone, out var phone)) return Invalid<OrderCreated>("Escribe un teléfono de 10 dígitos.");
        var email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        if (email is not null && (email.Length > 256 || !email.Contains('@') || email.StartsWith('@') || email.EndsWith('@')))
            return Invalid<OrderCreated>("El correo no es válido.");
        var notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();
        if (notes is { Length: > 500 }) return Invalid<OrderCreated>("Las notas admiten hasta 500 caracteres.");
        if (input.Lines is not { Count: > 0 }) return Invalid<OrderCreated>("El pedido está vacío.");
        if (input.Lines.Any(l => (l.ItemId is null) == (l.BundleId is null) || (l.BundleId is not null && l.ItemIds is not { Count: > 0 })))
            return Invalid<OrderCreated>("El pedido tiene líneas no válidas.");
        if (!SalesCodes.Channels.Contains(input.Channel) || !SalesCodes.PaymentMethods.Contains(input.PaymentMethod))
            return Invalid<OrderCreated>("Método de pago o canal no válido.");

        var clean = input with { CustomerName = name, Email = email, Notes = notes };
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, regional.Value.Zone);
        for (var attempt = 1; ; attempt++)
        {
            var code = OrderCodes.NewCode(localNow);
            var token = OrderCodes.NewToken();
            var created = await repository.CreateOrderAsync(code, OrderCodes.HashToken(token), clean, phone, ct);
            if (created.Code == BusinessErrorCode.Conflict && attempt < MaxCodeAttempts) continue; // código repetido: otro
            if (created.IsFailure) return Result<OrderCreated>.Failure(created.Code, created.Detail ?? created.Message, created.Detail);
            var row = created.Value!;
            await events.LogAsync(SalesEvents.OrderCreated, "Order", row.Id.ToString(CultureInfo.InvariantCulture), $"Pedido {row.Code} creado.",
                new { row.Code, row.Total, clean.Channel, clean.PaymentMethod, Lines = clean.Lines.Count }, clean.UserId, ct);
            await notifier.NotifyAsync(OrderNoticeKind.OrderCreated, row.Id, null, clean.UserId, ct); // B3.5
            return Result<OrderCreated>.Success(new OrderCreated(row.Id, row.Code, token, row.Subtotal, row.Total));
        }
    }

    public async Task<Result<OrderDetail?>> GetForCustomerAsync(string? code, string? token, CancellationToken ct)
    {
        var normalized = OrderCodes.NormalizeCode(code);
        if (!OrderCodes.IsValidCode(normalized) || !OrderCodes.IsValidToken(token)) return Result<OrderDetail?>.Success(null);
        return await repository.GetOrderByTokenAsync(normalized, OrderCodes.HashToken(token!), ct);
    }

    public Task<Result<OrderDetail?>> GetAsync(int orderId, CancellationToken ct) => repository.GetOrderByIdAsync(orderId, ct);

    public Task<Result<IReadOnlyList<RecentOrderDto>>> GetRecentAsync(IReadOnlyList<RecentTicket> tickets, CancellationToken ct) =>
        repository.GetRecentAsync(tickets.Where(t => OrderCodes.IsValidCode(t.Code) && OrderCodes.IsValidToken(t.Token))
            .Select(t => (t.Code, OrderCodes.HashToken(t.Token))).ToList(), ct);

    public async Task<Result<string>> ChangeStatusAsync(int orderId, string toStatus, string? comment, int? userId, string source, byte[]? rowVersion, CancellationToken ct)
    {
        if (!OrderStatuses.All.Contains(toStatus)) return Invalid<string>("Estado no válido.");
        if (!SalesCodes.Sources.Contains(source)) return Invalid<string>("Origen no válido.");
        if (comment is { Length: > 500 }) return Invalid<string>("El motivo admite hasta 500 caracteres.");
        var changed = await repository.ChangeStatusAsync(orderId, toStatus, comment, userId, source, rowVersion, ct);
        if (changed.IsFailure) return Result<string>.Failure(changed.Code, changed.Detail ?? changed.Message, changed.Detail);
        await events.LogAsync(SalesEvents.StatusChanged, "Order", orderId.ToString(CultureInfo.InvariantCulture), $"Pedido → {toStatus}.",
            new { toStatus, source, hasComment = comment is not null }, userId, ct);
        await notifier.NotifyAsync(OrderNoticeKind.OrderChanged, orderId, null, userId, ct); // B3.5 (6A)
        return Result<string>.Success(changed.Value!);
    }

    public async Task<Result<int>> AddReceiptAsync(int orderId, ReceiptInput receipt, int? userId, CancellationToken ct)
    {
        if (!SalesCodes.ReceiptSources.Contains(receipt.Source)) return Invalid<int>("Origen no válido.");
        var added = await repository.AddReceiptAsync(orderId, receipt, userId, ct);
        if (added.IsFailure) return Result<int>.Failure(added.Code, added.Detail ?? added.Message, added.Detail);
        await events.LogAsync(SalesEvents.ReceiptAdded, "Order", orderId.ToString(CultureInfo.InvariantCulture), "Comprobante registrado.",
            new { receiptId = added.Value, receipt.Source, receipt.ContentType, receipt.SizeBytes }, userId, ct);
        await notifier.NotifyAsync(OrderNoticeKind.PaymentReceiptReceived, orderId, null, userId, ct); // B3.5
        return added;
    }

    public async Task<Result<int>> SaveDeliveryAsync(int orderItemId, string deliveryType, string value, string? fileName, int? userId, CancellationToken ct, long? sizeBytes = null)
    {
        if (!SalesCodes.DeliveryTypes.Contains(deliveryType)) return Invalid<int>("Tipo de entrega no válido.");
        var text = value?.Trim() ?? "";
        if (text.Length is 0 or > 1000) return Invalid<int>("Escribe la entrega (hasta 1,000 caracteres).");
        if (deliveryType == "Link" && !(Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"))
            return Invalid<int>("El enlace debe empezar con https://.");

        var isKey = deliveryType == "Key";
        var stored = isKey ? protector.Protect(text) : text;
        var saved = await repository.SaveDeliveryAsync(orderItemId, deliveryType, stored, isKey, fileName, userId, ct, sizeBytes);
        if (saved.IsFailure) return Result<int>.Failure(saved.Code, saved.Detail ?? saved.Message, saved.Detail);
        await events.LogAsync(SalesEvents.DeliverySaved, "OrderItem", orderItemId.ToString(CultureInfo.InvariantCulture), "Entrega registrada.",
            new { deliveryType }, userId, ct);
        await notifier.NotifyAsync(OrderNoticeKind.OrderChanged, null, orderItemId, userId, ct); // B3.5 (6A)
        return saved;
    }

    public string? ReadDeliveryValue(Models.Dtos.DeliveryDto delivery) =>
        delivery.IsProtected ? protector.Unprotect(delivery.Value) : delivery.Value;

    public async Task<Result<string>> RegenerateAccessTokenAsync(int orderId, int? userId, CancellationToken ct)
    {
        var token = OrderCodes.NewToken();
        var set = await repository.SetAccessTokenAsync(orderId, OrderCodes.HashToken(token), userId, ct);
        if (set.IsFailure) return Result<string>.Failure(set.Code, set.Detail ?? set.Message, set.Detail);
        await events.LogAsync(SalesEvents.AccessTokenRegenerated, "Order", orderId.ToString(CultureInfo.InvariantCulture),
            "Enlace del ticket regenerado; el anterior ya no funciona.", null, userId, ct);
        return Result<string>.Success(token);
    }

    private static Result<T> Invalid<T>(string message) => Result<T>.Failure(BusinessErrorCode.InvalidData, message, message);
}
