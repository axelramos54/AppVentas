using System.Globalization;
using System.Security.Claims;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.WebUtilities;

namespace AppVentas.Web.Models.ViewModels;

// F3/B3.4 · Gestión de pedidos en el admin.

/// <summary>Filtros del listado tal como llegan en la dirección (fechas locales, AAAA-MM-DD).</summary>
public sealed record AdminOrderFilters(string Tab, string? Search, string? Status, string? Channel, DateOnly? From, DateOnly? To, int Page)
{
    public bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || Status is not null || Channel is not null || From is not null || To is not null;

    /// <summary>Dirección del listado con estos filtros; tab/page cambian solo lo indicado.</summary>
    public string Url(string? tab = null, int? page = null)
    {
        var query = new Dictionary<string, string?>
        {
            ["vista"] = OrderTabs.SlugOf(tab ?? Tab),
            ["q"] = string.IsNullOrWhiteSpace(Search) ? null : Search,
            ["estado"] = tab is null || tab == Tab ? Status : null, // al cambiar de pestaña, el estado de otra no aplica
            ["canal"] = Channel,
            ["desde"] = From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["hasta"] = To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["pagina"] = (page ?? (tab is null ? Page : 1)) is var p and > 1 ? p.ToString(CultureInfo.InvariantCulture) : null,
        };
        return QueryHelpers.AddQueryString("/admin/pedidos", query.Where(kv => kv.Value is not null)!);
    }
}

public sealed record AdminOrderListViewModel(AdminOrderFilters Filters, OrderSearchPage Page, OrderStateMachine Machine, Func<DateTime, DateTime> ToLocal)
{
    public static readonly IReadOnlyList<(string Value, string Label)> Channels = [("Web", "Sitio"), ("Telegram", "Telegram"), ("WhatsApp", "WhatsApp")];

    public IReadOnlyList<string> TabStatuses => OrderTabs.Items.First(t => t.Key == Filters.Tab).Statuses;

    public OrderStatusStyle Badge(AdminOrderRowDto row) => OrderStatusBadge.For(row.Status, row.StatusName);

    public static string ChannelLabel(string channel) => Channels.FirstOrDefault(c => c.Value == channel).Label ?? channel;

    /// <summary>"hace 3 h", "hace 2 días"… para el tiempo en el estado actual.</summary>
    public static string Ago(DateTime utc, DateTime nowUtc)
    {
        var span = nowUtc - utc;
        if (span.TotalMinutes < 1) return "ahora";
        if (span.TotalHours < 1) return $"hace {(int)span.TotalMinutes} min";
        if (span.TotalDays < 1) return $"hace {(int)span.TotalHours} h";
        var days = (int)span.TotalDays;
        return days == 1 ? "hace 1 día" : $"hace {days} días";
    }
}

/// <summary>Una acción de estado disponible: transición permitida desde el estado actual y si la persona tiene el permiso.</summary>
public sealed record AdminOrderAction(OrderTransitionDto Transition, bool Allowed)
{
    public string ToStatus => Transition.ToStatus;
    public bool IsDestructive => ToStatus is OrderStatuses.Cancelled or OrderStatuses.Rejected;

    public string Icon => ToStatus switch
    {
        OrderStatuses.ToFulfill => Transition.FromStatus == OrderStatuses.Sent ? "bi-arrow-counterclockwise" : "bi-check2-circle",
        OrderStatuses.Sent => "bi-send",
        OrderStatuses.Completed => "bi-flag",
        OrderStatuses.Rejected => "bi-x-circle",
        OrderStatuses.Cancelled => "bi-slash-circle",
        _ => "bi-arrow-right",
    };

    /// <summary>Motivos rápidos para las acciones que piden comentario.</summary>
    public IReadOnlyList<string> QuickReasons => ToStatus switch
    {
        OrderStatuses.Rejected => ["El monto no coincide", "No se ve la referencia", "El comprobante no se lee", "No encontramos el depósito"],
        OrderStatuses.Cancelled => ["El cliente lo pidió", "Sin pago después de 48 h", "Pedido duplicado"],
        OrderStatuses.ToFulfill when Transition.FromStatus == OrderStatuses.PendingPayment => ["Verificado en el banco"],
        OrderStatuses.ToFulfill when Transition.FromStatus == OrderStatuses.Sent => ["El cliente no recibió la entrega", "Entrega equivocada"],
        _ => [],
    };

    public string ConfirmText => ToStatus switch
    {
        OrderStatuses.Cancelled => "El pedido se cancela y ya no se puede reactivar.",
        OrderStatuses.Rejected => "El cliente tendrá que enviar otro comprobante.",
        OrderStatuses.ToFulfill when Transition.FromStatus == OrderStatuses.PendingPayment => "No hay comprobante registrado: anota cómo verificaste el pago.",
        OrderStatuses.ToFulfill when Transition.FromStatus == OrderStatuses.Sent => "El pedido regresa a «Por realizar» para corregir la entrega.",
        OrderStatuses.ToFulfill => "El pedido pasa a «Por realizar» y ya puedes registrar las entregas.",
        OrderStatuses.Sent => "El cliente verá sus entregas en su ticket.",
        OrderStatuses.Completed => "El pedido se cierra y ya no se podrá cambiar.",
        _ => "",
    };
}

/// <summary>Un renglón de la línea de tiempo del detalle.</summary>
public sealed record AdminTimelineEntry(DateTime AtUtc, string Icon, string Title, string? Detail, string? Who, string? Comment);

public sealed record AdminOrderDetailViewModel(
    AdminOrderView View,
    ClaimsPrincipal User,
    Func<DateTime, DateTime> ToLocal,
    DateTime NowUtc,
    string? NewTicketUrl = null)
{
    public OrderDetail Detail => View.Detail;
    public OrderDto Order => View.Detail.Order;
    public OrderStatusStyle Badge => OrderStatusBadge.For(Order.Status, Order.StatusName);
    public string RowVersion => Convert.ToBase64String(Order.RowVer);
    public string BackUrl => new AdminOrderFilters(OrderTabs.OfStatus(Order.Status), null, null, null, null, null, 1).Url();

    public bool Can(string permission) => User.HasClaim(AuthClaims.Permission, permission);
    public bool CanConfirm => Can(Permissions.Orders.Confirm);
    public bool CanDeliver => Can(Permissions.Orders.Deliver);

    public bool AwaitsReceipt => View.Machine.Transitions.Any(t => t.FromStatus == Order.Status && t.ToStatus == OrderStatuses.ReceiptReceived);
    public bool CanEditDeliveries => Order.Status == OrderStatuses.ToFulfill && CanDeliver;
    public bool IsOverdue => Order.Status == OrderStatuses.PendingPayment && NowUtc - Order.CreatedAt > OrderAdminService.OverdueAfter;
    public int DeliveredCount => Detail.Deliverables.Count(i => DeliveryOf(i.Id) is not null);

    /// <summary>Acciones de estado del estado actual, sin «Registrar comprobante» (tiene su propio formulario).</summary>
    public IReadOnlyList<AdminOrderAction> Actions => View.Machine.Transitions
        .Where(t => t.FromStatus == Order.Status && t.ToStatus != OrderStatuses.ReceiptReceived)
        .Select(t => new AdminOrderAction(t, Can(t.Permission)))
        .OrderBy(a => a.IsDestructive) // primero lo que avanza el pedido
        .ToList();

    public DeliveryDto? DeliveryOf(int orderItemId) => Detail.Deliveries.FirstOrDefault(d => d.OrderItemId == orderItemId);
    public IEnumerable<KeyRevealDto> RevealsOf(int deliveryId) => View.Extras.KeyReveals.Where(r => r.DeliveryId == deliveryId);

    /// <summary>Nombre del componente con su paquete, para las entregas.</summary>
    public string? BundleOf(OrderItemDto line) =>
        line.ParentOrderItemId is { } parent ? Detail.Items.FirstOrDefault(i => i.Id == parent)?.Name : null;

    public string Who(int? userId, string source) => source switch
    {
        "Web" => "Cliente (sitio)",
        "Telegram" => "Telegram",
        "WhatsApp" => "WhatsApp",
        "Gateway" => "Pasarela",
        "System" => "Sistema",
        _ => View.ActorPhone(userId) is { } phone ? $"Equipo · {PhoneDisplay(phone)}" : "Equipo",
    };

    public IReadOnlyList<AdminTimelineEntry> Timeline
    {
        get
        {
            var entries = new List<AdminTimelineEntry>();
            foreach (var h in Detail.History)
            {
                var title = h.FromStatus is null ? "Pedido creado" : h.ToStatusName;
                var icon = h.FromStatus is null ? "bi-bag-check" : OrderStatusBadge.For(h.ToStatus).Icon;
                entries.Add(new AdminTimelineEntry(h.CreatedAt, icon, title, null, Who(h.UserId, h.Source), h.Comment));
            }

            foreach (var d in Detail.Deliveries)
            {
                var line = Detail.Items.FirstOrDefault(i => i.Id == d.OrderItemId);
                var at = d.UpdatedAt ?? d.CreatedAt;
                entries.Add(new AdminTimelineEntry(at, "bi-box-seam", d.UpdatedAt is null ? "Entrega registrada" : "Entrega actualizada",
                    line?.Name, null, null));
            }

            // B3.6 (5A): lo que hizo el cliente con sus entregas, y los archivos que se borraron por vencimiento.
            foreach (var a in View.CustomerActivity)
            {
                var name = DeliveryName(a.DeliveryId);
                var (icon, title, who) = a.EventType switch
                {
                    SalesEvents.DeliveryDownloaded => ("bi-download", "El cliente descargó", "Cliente"),
                    SalesEvents.DeliveryKeyShown => ("bi-eye", "El cliente mostró la clave", "Cliente"),
                    _ => ("bi-trash3", "Archivo borrado por vencimiento", "Sistema"),
                };
                entries.Add(new AdminTimelineEntry(a.OccurredAt, icon, title, name, who, null));
            }

            return entries.OrderByDescending(e => e.AtUtc).ToList();
        }
    }

    /* ===== B3.6: entrega al cliente ===== */

    /// <summary>Veces que el cliente descargó el archivo o mostró la clave de una entrega.</summary>
    public int CustomerUsesOf(int deliveryId) => View.CustomerActivity.Count(a =>
        a.DeliveryId == deliveryId && a.EventType is SalesEvents.DeliveryDownloaded or SalesEvents.DeliveryKeyShown);

    /// <summary>«Disponible hasta …» de los archivos subidos (null mientras el pedido no se ha enviado).</summary>
    public DateTime? FilesExpireAt => View.Retention?.ExpiresAt;

    public string? RetentionText => View.Retention is { } r
        ? $"{r.Files} {(r.Files == 1 ? "archivo" : "archivos")} · {OrderFileStore.Megabytes(r.Bytes)} · se guardan {r.Days} días"
        : null;

    private string? DeliveryName(int? deliveryId) =>
        Detail.Deliveries.FirstOrDefault(d => d.Id == deliveryId) is { } d ? Detail.Items.FirstOrDefault(i => i.Id == d.OrderItemId)?.Name : null;

    public string Local(DateTime utc) => ToLocal(utc).ToString("d MMM yyyy, HH:mm", CultureInfo.GetCultureInfo("es-MX"));

    /// <summary>+525512345678 → 55 1234 5678 (los de otro país, tal cual).</summary>
    public static string PhoneDisplay(string phone) =>
        phone.StartsWith("+52", StringComparison.Ordinal) && phone.Length == 13 ? $"{phone[3..5]} {phone[5..9]} {phone[9..]}" : phone;

    /// <summary>Contacto (5A): wa.me con el código del pedido en el mensaje.</summary>
    public string WhatsAppUrl(string? message = null)
    {
        var text = message ?? $"Hola {FirstName}, te escribimos sobre tu pedido {Order.Code}.";
        return $"https://wa.me/{Order.Phone.TrimStart('+')}?text={Uri.EscapeDataString(text)}";
    }

    public string FirstName => Order.CustomerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? Order.CustomerName;

    public string? NewTicketWhatsAppUrl => NewTicketUrl is null ? null
        : WhatsAppUrl($"Hola {FirstName}, este es el nuevo enlace de tu pedido {Order.Code}: {NewTicketUrl}");

    public static string Size(int bytes) => bytes < 1024 * 1024
        ? $"{Math.Max(1, bytes / 1024)} KB"
        : $"{bytes / (1024 * 1024.0):0.#} MB";

    public static string ReceiptStatus(string status) => status switch
    {
        "Accepted" => "Aceptado",
        "Rejected" => "Rechazado",
        _ => "Por revisar",
    };
}
