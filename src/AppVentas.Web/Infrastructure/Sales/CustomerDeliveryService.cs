using System.Globalization;
using System.Security.Cryptography;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.DataProtection;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Un entregable en el ticket: la línea (elemento suelto o componente de un paquete) y lo que se registró para ella.</summary>
public sealed record TicketDelivery(OrderItemDto Item, string? BundleName, DeliveryDto? Delivery)
{
    public string Kind => Delivery?.DeliveryType ?? "Pending";
    public bool FileExpired => Delivery is { DeliveryType: "File", FileExpiredAt: not null };
}

/// <summary>Sección «Tus entregables» del ticket (B3.6): visible solo con el pedido «Enviada» o «Terminada» (1A).</summary>
public sealed record TicketDeliveries(
    string Status, IReadOnlyList<TicketDelivery> Items, DateTime? FilesAvailableUntil, string? SupportWhatsAppUrl)
{
    public bool Visible => Status is OrderStatuses.Sent or OrderStatuses.Completed;
    public bool Preparing => Status == OrderStatuses.ToFulfill;
    public bool Cancelled => Status == OrderStatuses.Cancelled;
}

/// <summary>Archivo listo para descargar: ruta física y nombre con que se entrega.</summary>
public sealed record DeliveryDownload(string PhysicalPath, string FileName);

public interface ICustomerDeliveryService
{
    TicketDeliveries Build(OrderDetail detail, string? supportWhatsApp);

    /// <summary>Firma de un uso temporal (2A, 5 minutos) para descargar el archivo de una entrega del ticket.</summary>
    Task<Result<string>> CreateDownloadAsync(string? code, string? token, int deliveryId, CancellationToken ct);

    /// <summary>Valida la firma y el pedido otra vez (si se canceló, ya no se descarga) y registra la descarga.</summary>
    Task<Result<DeliveryDownload>> OpenDownloadAsync(string? signature, CancellationToken ct);

    /// <summary>Descifra una clave del ticket y registra que el cliente la mostró (nunca el valor).</summary>
    Task<Result<string>> ShowKeyAsync(string? code, string? token, int deliveryId, CancellationToken ct);
}

public sealed class CustomerDeliveryService(
    IOrderService orders,
    ISalesRepository repository,
    IOrderFileStore files,
    DeliveryRetention retention,
    IDataProtectionProvider protection,
    IEventLogger events,
    TimeProvider clock) : ICustomerDeliveryService
{
    public const string DownloadPurpose = "AppVentas.Sales.DeliveryDownload.v1";
    public static readonly TimeSpan DownloadLifetime = TimeSpan.FromMinutes(5);

    public const string NotAvailable = "Esta entrega no está disponible.";
    public const string FileGone = "Este archivo ya no está disponible.";
    public const string KeyUnreadable = "No se pudo mostrar esta clave. Escríbenos y te ayudamos.";
    public const string LinkExpired = "El enlace de descarga venció. Vuelve a tocar «Descargar».";

    private ITimeLimitedDataProtector Protector => protection.CreateProtector(DownloadPurpose).ToTimeLimitedDataProtector();

    public static bool IsVisible(string status) => status is OrderStatuses.Sent or OrderStatuses.Completed;

    public TicketDeliveries Build(OrderDetail detail, string? supportWhatsApp)
    {
        var items = detail.Deliverables
            .Select(i => new TicketDelivery(i,
                i.ParentOrderItemId is { } parent ? detail.Items.FirstOrDefault(p => p.Id == parent)?.Name : null,
                detail.DeliveryOf(i.Id)))
            .ToList();
        return new TicketDeliveries(detail.Order.Status, items, retention.For(detail)?.ExpiresAt,
            SupportLinks.WhatsApp(supportWhatsApp, detail.Order.Code));
    }

    public async Task<Result<string>> CreateDownloadAsync(string? code, string? token, int deliveryId, CancellationToken ct)
    {
        var found = await FindAsync(code, token, deliveryId, "File", ct);
        if (found.IsFailure) return Result<string>.Failure(found.Code, found.Message, found.Detail);
        var (detail, delivery) = found.Value;
        if (delivery.FileExpiredAt is not null || files.PhysicalPath(delivery.Value) is null) return Fail<string>(BusinessErrorCode.NotFound, FileGone);

        var payload = string.Create(CultureInfo.InvariantCulture, $"{detail.Order.Id}:{delivery.Id}");
        return Result<string>.Success(Protector.Protect(payload, clock.GetUtcNow() + DownloadLifetime));
    }

    public async Task<Result<DeliveryDownload>> OpenDownloadAsync(string? signature, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(signature) || signature.Length > 1000) return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, LinkExpired);
        string payload;
        try
        {
            payload = Protector.Unprotect(signature, out var expiration);
            if (expiration < clock.GetUtcNow()) return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, LinkExpired);
        }
        catch (CryptographicException)
        {
            return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, LinkExpired); // alterada o vencida: igual para el cliente
        }

        var parts = payload.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var orderId)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var deliveryId))
            return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, LinkExpired);

        // El pedido se vuelve a leer: si lo cancelaron o lo regresaron a «Por realizar» en estos minutos, ya no se descarga.
        var read = await repository.GetOrderByIdAsync(orderId, ct);
        if (read.IsFailure) return Result<DeliveryDownload>.Failure(read.Code, read.Message, read.Detail);
        if (read.Value is not { } detail || !IsVisible(detail.Order.Status)) return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, NotAvailable);
        var delivery = detail.Deliveries.FirstOrDefault(d => d.Id == deliveryId && d.DeliveryType == "File");
        if (delivery is null) return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, NotAvailable);
        var path = delivery.FileExpiredAt is null ? files.PhysicalPath(delivery.Value) : null;
        if (path is null) return Fail<DeliveryDownload>(BusinessErrorCode.NotFound, FileGone);

        var name = NameOf(detail, delivery);
        await events.LogAsync(SalesEvents.DeliveryDownloaded, "Order", detail.Order.Id.ToString(CultureInfo.InvariantCulture),
            $"El cliente descargó {name} del pedido {detail.Order.Code}.", new { deliveryId = delivery.Id, delivery.OrderItemId }, null, ct);
        return Result<DeliveryDownload>.Success(new DeliveryDownload(path, delivery.FileName ?? $"entrega-{delivery.Id}"));
    }

    public async Task<Result<string>> ShowKeyAsync(string? code, string? token, int deliveryId, CancellationToken ct)
    {
        var found = await FindAsync(code, token, deliveryId, "Key", ct);
        if (found.IsFailure) return Result<string>.Failure(found.Code, found.Message, found.Detail);
        var (detail, delivery) = found.Value;

        var value = orders.ReadDeliveryValue(delivery);
        if (value is null) return Fail<string>(BusinessErrorCode.InvalidData, KeyUnreadable); // A-020: llaves perdidas

        await events.LogAsync(SalesEvents.DeliveryKeyShown, "Order", detail.Order.Id.ToString(CultureInfo.InvariantCulture),
            $"El cliente mostró la clave de {NameOf(detail, delivery)} del pedido {detail.Order.Code}.", new { deliveryId = delivery.Id, delivery.OrderItemId }, null, ct);
        return Result<string>.Success(value);
    }

    /// <summary>Nombre del elemento de una entrega (para los registros y la línea de tiempo del admin).</summary>
    public static string NameOf(OrderDetail detail, DeliveryDto delivery) =>
        detail.Items.FirstOrDefault(i => i.Id == delivery.OrderItemId)?.Name ?? "un elemento";

    private async Task<Result<(OrderDetail Detail, DeliveryDto Delivery)>> FindAsync(string? code, string? token, int deliveryId, string type, CancellationToken ct)
    {
        var read = await orders.GetForCustomerAsync(code, token, ct);
        if (read.IsFailure) return Result<(OrderDetail, DeliveryDto)>.Failure(read.Code, read.Message, read.Detail);
        if (read.Value is not { } detail) return Fail<(OrderDetail, DeliveryDto)>(BusinessErrorCode.NotFound, NotAvailable);
        if (!IsVisible(detail.Order.Status)) return Fail<(OrderDetail, DeliveryDto)>(BusinessErrorCode.InvalidTransition, NotAvailable);
        var delivery = detail.Deliveries.FirstOrDefault(d => d.Id == deliveryId && d.DeliveryType == type);
        return delivery is null
            ? Fail<(OrderDetail, DeliveryDto)>(BusinessErrorCode.NotFound, NotAvailable)
            : Result<(OrderDetail, DeliveryDto)>.Success((detail, delivery));
    }

    private static Result<T> Fail<T>(BusinessErrorCode code, string message) => Result<T>.Failure(code, message, message);
}

/// <summary>Enlaces de soporte (6A): WhatsApp con el código del pedido ya escrito.</summary>
public static class SupportLinks
{
    /// <summary>https://wa.me/52XXXXXXXXXX?text=…; null si no hay número válido (10 dígitos, o 12 empezando con 52).</summary>
    public static string? WhatsApp(string? number, string orderCode)
    {
        if (string.IsNullOrWhiteSpace(number)) return null;
        var digits = new string(number.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 10) digits = "52" + digits;
        if (digits.Length != 12 || !digits.StartsWith("52", StringComparison.Ordinal)) return null;
        return $"https://wa.me/{digits}?text={Uri.EscapeDataString($"Hola, tengo un problema con mi pedido {orderCode}")}";
    }
}
