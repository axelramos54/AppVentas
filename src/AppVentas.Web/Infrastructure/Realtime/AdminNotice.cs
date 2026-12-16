using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Realtime;

/// <summary>Qué pasó con un pedido, para el panel (B3.5).</summary>
public enum OrderNoticeKind
{
    /// <summary>Pedido nuevo (sitio o bot): aviso flotante para todos.</summary>
    OrderCreated,
    /// <summary>Comprobante registrado: aviso flotante, salvo a quien lo registró.</summary>
    PaymentReceiptReceived,
    /// <summary>Otro cambio (estado o entrega): sin aviso flotante; solo contador y franja (6A).</summary>
    OrderChanged,
    /// <summary>Aviso de prueba de /dev.</summary>
    Test,
}

/// <summary>
/// Lo que recibe el navegador en «Notice». El texto del aviso lo arma el servidor (2A): código, cliente con el apellido
/// abreviado, total y canal. Nunca lleva teléfono, correo, token ni datos de pago.
/// </summary>
public sealed record AdminNotice(
    string Kind,
    string? Code,
    string? Url,
    string? Message,
    bool Toast,
    int Attend,
    int? ByUserId,
    string? Status)
{
    public static AdminNotice From(OrderNoticeKind kind, OrderNoticeDto? order, int attend, int? byUserId)
    {
        var message = order is null ? null : kind switch
        {
            OrderNoticeKind.OrderCreated => $"Pedido nuevo {order.Code} · {CustomerNames.Short(order.CustomerName)} · {ItemCard.Money(order.Total)}{ChannelSuffix(order.Channel)}",
            OrderNoticeKind.PaymentReceiptReceived => $"Comprobante recibido · {order.Code} · {CustomerNames.Short(order.CustomerName)} · {ItemCard.Money(order.Total)}",
            _ => null,
        };
        return new AdminNotice(kind.ToString(), order?.Code, order is null ? null : $"/admin/pedidos/{order.Code}", message,
            message is not null, attend, byUserId, order?.Status);
    }

    public static AdminNotice Test(DateTimeOffset at) =>
        new(nameof(OrderNoticeKind.Test), null, "/admin/pedidos", $"Aviso de prueba · {TimeZoneInfo.ConvertTime(at, MexicoTime.Zone):HH:mm:ss}", true, -1, null, null);

    private static string ChannelSuffix(string channel) => channel switch
    {
        "Telegram" => " · Telegram",
        "WhatsApp" => " · WhatsApp",
        _ => " · Sitio",
    };
}

public static class CustomerNames
{
    /// <summary>«Laura Méndez» → «Laura M.»; «Miguel Ángel Torres» → «Miguel T.»; un solo nombre queda igual (2A).</summary>
    public static string Short(string? name)
    {
        var parts = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "Cliente",
            1 => parts[0],
            _ => $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}.",
        };
    }
}
