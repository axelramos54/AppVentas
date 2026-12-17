using System.Globalization;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Sales;

namespace AppVentas.Web.Models.ViewModels;

// F3/B3.3 · Formulario para agendar, ticket y aviso de privacidad.

/// <summary>Campos del formulario de /carrito/agendar. Website es un campo trampa invisible (los bots lo llenan).</summary>
public sealed class CheckoutFormModel
{
    public string? CustomerName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public decimal ExpectedTotal { get; set; }
    public Guid RequestId { get; set; }
    public string? Website { get; set; }

    public CheckoutForm ToForm() => new(CustomerName, Phone, Email, Notes, ExpectedTotal, RequestId);
}

/// <summary>Página de agendar: el carrito, el formulario y, si el total cambió, el aviso con el total nuevo (3A).</summary>
public sealed record CheckoutViewModel(CartView Cart, CheckoutFormModel Form, string? Error = null, decimal? NewTotal = null);

/// <summary>Ticket del cliente (/pedido/{código}?t={token}).</summary>
public sealed record TicketViewModel(OrderDetail Detail, string Token, PaymentInfo Payment, string AbsoluteUrl, bool IsNew)
{
    public OrderStatusStyle Badge => OrderStatusBadge.For(Detail.Order.Status, Detail.Order.StatusName);
    public int Step => OrderStatusBadge.StepOf(Detail.Order.Status);
    public bool AwaitingPayment => Detail.Order.Status is OrderStatuses.PendingPayment or OrderStatuses.Rejected;

    /// <summary>Motivo del último comprobante rechazado (si el pedido está Rechazado).</summary>
    public string? RejectionReason => Detail.Order.Status == OrderStatuses.Rejected
        ? Detail.Receipts.Where(r => r.Status == "Rejected").OrderByDescending(r => r.ReviewedAt ?? r.CreatedAt).FirstOrDefault()?.ReviewComment
        : null;

    /// <summary>«Tus entregables» (B3.6). Vacío fuera del ticket.</summary>
    public TicketDeliveries? Deliveries { get; init; }

    /// <summary>Aviso tras un «Descargar» que no se pudo (archivo vencido o pedido cambiado).</summary>
    public string? DeliveryMessage { get; init; }

    public string CreatedText => LocalText(Detail.Order.CreatedAt);

    /// <summary>«15 de enero de 2027» en hora de México.</summary>
    public static string DateText(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), MexicoTime.Zone)
            .ToString("d 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("es-MX"));

    /// <summary>Peso legible: «850 KB», «12.4 MB».</summary>
    public static string SizeText(long bytes) => bytes < 1024 * 1024
        ? string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, (int)Math.Ceiling(bytes / 1024.0))} KB")
        : string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024 * 1024.0):0.#} MB");

    /// <summary>Dominio de un enlace para mostrarlo corto (el enlace completo se abre o se copia).</summary>
    public static string LinkHost(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : url;

    public static string LocalText(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), MexicoTime.Zone)
            .ToString("d 'de' MMMM 'de' yyyy, h:mm tt", CultureInfo.GetCultureInfo("es-MX"));
}

/// <summary>Aviso de privacidad (7A, A-009): párrafos del ajuste Legal.PrivacyNotice; vacío = en preparación.</summary>
public sealed record PrivacyViewModel(IReadOnlyList<string> Paragraphs)
{
    public bool IsPending => Paragraphs.Count == 0;
}
