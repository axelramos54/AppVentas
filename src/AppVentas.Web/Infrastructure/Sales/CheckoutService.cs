using System.Globalization;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace AppVentas.Web.Infrastructure.Sales;

// F3/B3.3 · Agendar pedido desde el carrito, ticket del cliente y pedidos recordados en el navegador.

/// <summary>Lo que captura el formulario de /carrito/agendar. ExpectedTotal = el total que vio el cliente (3A); RequestId evita el doble envío.</summary>
public sealed record CheckoutForm(string? CustomerName, string? Phone, string? Email, string? Notes, decimal ExpectedTotal, Guid RequestId);

/// <summary>Resultado: el pedido creado o, si el total cambió, el total nuevo para confirmar (3A).</summary>
public sealed record CheckoutResult(OrderCreated? Order, decimal? NewTotal)
{
    public bool PriceChanged => Order is null && NewTotal is not null;
}

/// <summary>Aviso al panel de administración de un pedido nuevo. Se conecta con SignalR en B3.5.</summary>
public interface IOrderNotifier
{
    Task OrderCreatedAsync(OrderCreated order, CancellationToken ct);
}

/// <summary>Sin aviso hasta B3.5.</summary>
public sealed class NullOrderNotifier : IOrderNotifier
{
    public Task OrderCreatedAsync(OrderCreated order, CancellationToken ct) => Task.CompletedTask;
}

public interface ICheckoutService
{
    /// <summary>Crea el pedido con lo disponible del carrito y quita del carrito lo pedido (2A).
    /// El mismo RequestId (doble clic o reenvío) devuelve el mismo pedido sin crear otro.</summary>
    Task<Result<CheckoutResult>> PlaceAsync(CartOwner? owner, CheckoutForm form, int? userId, string? clientIp, CancellationToken ct);
}

public sealed class CheckoutService(
    ICartService carts,
    ICartRepository cartRepository,
    IOrderService orders,
    IOrderNotifier notifier,
    IAnalyticsTracker analytics,
    IMemoryCache cache) : ICheckoutService
{
    /// <summary>Pedidos creados por IP en 10 minutos (además del límite de envíos del formulario).</summary>
    public const int MaxOrdersPerIp = 5;
    public static readonly TimeSpan OrdersWindow = TimeSpan.FromMinutes(10);

    private static readonly Lock Gate = new();

    public async Task<Result<CheckoutResult>> PlaceAsync(CartOwner? owner, CheckoutForm form, int? userId, string? clientIp, CancellationToken ct)
    {
        if (owner is null) return Result<CheckoutResult>.Failure(BusinessErrorCode.InvalidData, "Tu carrito está vacío.");
        if (form.RequestId == Guid.Empty) return Result<CheckoutResult>.Failure(BusinessErrorCode.InvalidData, "Vuelve a abrir el formulario.");

        // Un solo pedido por envío del formulario, aunque lleguen dos peticiones a la vez (doble clic).
        var key = $"checkout:{form.RequestId:N}:{owner.AnonymousId:N}:{owner.UserId}";
        Lazy<Task<Result<CheckoutResult>>> attempt;
        lock (Gate)
        {
            attempt = cache.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
                return new Lazy<Task<Result<CheckoutResult>>>(() => PlaceCoreAsync(owner, form, userId, clientIp));
            })!;
        }

        var result = await attempt.Value.WaitAsync(ct);
        if (result.IsFailure || result.Value.Order is null)
        {
            cache.Remove(key); // corregir y volver a enviar con el mismo formulario
        }

        return result;
    }

    // Sin el CancellationToken de la petición: si el primer envío se corta, el pedido termina igual y el reenvío lo encuentra.
    private async Task<Result<CheckoutResult>> PlaceCoreAsync(CartOwner owner, CheckoutForm form, int? userId, string? clientIp)
    {
        var ct = CancellationToken.None;
        var ipKey = $"checkout-ip:{clientIp}";
        if (clientIp is not null && cache.TryGetValue(ipKey, out int placed) && placed >= MaxOrdersPerIp)
            return Result<CheckoutResult>.Failure(BusinessErrorCode.Forbidden, "Ya agendaste varios pedidos. Espera unos minutos para agendar otro.");

        var loaded = await carts.GetAsync(owner, ct);
        if (loaded.IsFailure) return Result<CheckoutResult>.Failure(loaded.Code, loaded.Message);
        var cart = loaded.Value;
        if (cart.IsEmpty) return Result<CheckoutResult>.Failure(BusinessErrorCode.InvalidData, "Tu carrito está vacío.");
        if (cart.HasUnavailable) return Result<CheckoutResult>.Failure(BusinessErrorCode.InvalidData, "Quita lo que ya no está disponible para continuar.");
        if (cart.Total != form.ExpectedTotal) return Result<CheckoutResult>.Success(new CheckoutResult(null, cart.Total)); // 3A

        var lines = cart.Lines.Select(l => l.Line.IsBundle
            ? OrderLineInput.Bundle(l.Line.BundleId!.Value, l.Components.Select(c => c.ItemId).ToList())
            : OrderLineInput.Item(l.Line.ItemId!.Value)).ToList();
        var created = await orders.CreateAsync(new OrderCreateInput(form.CustomerName ?? "", form.Phone ?? "", form.Email, form.Notes, lines, userId), ct);
        if (created.IsFailure) return Result<CheckoutResult>.Failure(created.Code, created.Message);

        var order = created.Value;
        await cartRepository.RemoveLinesAsync(owner, cart.Lines.Select(l => l.Line.CartItemId).ToList(), ct);
        if (clientIp is not null)
        {
            cache.Set(ipKey, (cache.TryGetValue(ipKey, out int count) ? count : 0) + 1, OrdersWindow);
        }

        await analytics.TrackAsync(AnalyticsEventTypes.OrderCreated,
            new { lines = lines.Count, total = order.Total, channel = "Web" }, userId: userId, ct: ct); // nunca el token
        await notifier.OrderCreatedAsync(order, ct);
        return Result<CheckoutResult>.Success(new CheckoutResult(order, null));
    }
}

/// <summary>Un ticket recordado en el navegador: código y token (el token solo viaja en la cookie HttpOnly y en el enlace).</summary>
public sealed record RecentTicket(string Code, string Token)
{
    public string Url => TicketLinks.Url(Code, Token);
}

/// <summary>Pedido reciente listo para mostrar.</summary>
public sealed record RecentOrderView(RecentOrderDto Order, string Url)
{
    public OrderStatusStyle Badge => OrderStatusBadge.For(Order.Status, Order.StatusName);
}

/// <summary>Enlaces del ticket: /pedido/{código}?t={token}.</summary>
public static class TicketLinks
{
    public const string TokenParam = "t";

    public static string Url(string code, string token) => $"/pedido/{code}?{TokenParam}={token}";
}

/// <summary>
/// Cookie funcional av_orders (4A): los últimos 5 tickets de este navegador, para «Tus pedidos recientes».
/// HttpOnly, SameSite=Lax, Secure fuera de Development, 1 año. Valor: «CÓDIGO.token|CÓDIGO.token».
/// </summary>
public sealed class RecentTickets(IWebHostEnvironment environment)
{
    public const string CookieName = "av_orders";
    public const int Max = 5;

    public static IReadOnlyList<RecentTicket> Read(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var value) || string.IsNullOrEmpty(value)) return [];
        return value.Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('.', 2))
            .Where(p => p.Length == 2 && OrderCodes.IsValidCode(p[0]) && OrderCodes.IsValidToken(p[1]))
            .Select(p => new RecentTicket(p[0], p[1]))
            .DistinctBy(t => t.Code)
            .Take(Max)
            .ToList();
    }

    /// <summary>Lo pone primero (sin repetir) y conserva los 5 más recientes.</summary>
    public void Remember(HttpContext context, string code, string token)
    {
        var tickets = Read(context).Where(t => t.Code != code).Prepend(new RecentTicket(code, token)).Take(Max);
        context.Response.Cookies.Append(CookieName, string.Join('|', tickets.Select(t => $"{t.Code}.{t.Token}")), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps || !environment.IsDevelopment(),
            MaxAge = TimeSpan.FromDays(365),
            Path = "/",
        });
    }

    /// <summary>Estado actual de los tickets recordados (una consulta). Sin cookie, lista vacía sin tocar la BD.</summary>
    public static async Task<IReadOnlyList<RecentOrderView>> LoadAsync(HttpContext context, IOrderService orders, CancellationToken ct)
    {
        var tickets = Read(context);
        if (tickets.Count == 0) return [];
        var found = await orders.GetRecentAsync(tickets, ct);
        if (found.IsFailure) return [];
        return found.Value.Select(o => new RecentOrderView(o, tickets.First(t => t.Code == o.Code).Url)).ToList();
    }
}

/// <summary>Insignia de estado del sistema de diseño (B1.4) para los códigos de ventas (B3.1); el texto viene de la BD.</summary>
public static class OrderStatusBadge
{
    private static readonly Dictionary<string, string> Modifiers = new(StringComparer.Ordinal)
    {
        [OrderStatuses.PendingPayment] = "pending",
        [OrderStatuses.ReceiptReceived] = "proof",
        [OrderStatuses.ToFulfill] = "todo",
        [OrderStatuses.Sent] = "sent",
        [OrderStatuses.Completed] = "done",
        [OrderStatuses.Rejected] = "rejected",
        [OrderStatuses.Cancelled] = "cancelled",
    };

    public static OrderStatusStyle For(string status, string? name = null)
    {
        var modifier = Modifiers.GetValueOrDefault(status, "pending");
        var style = DesignCatalog.OrderStatuses.First(s => s.Modifier == modifier);
        return style with { Code = status, Label = string.IsNullOrWhiteSpace(name) ? style.Label : name };
    }

    /// <summary>Pasos del camino feliz para la línea de avance del ticket.</summary>
    public static readonly IReadOnlyList<(string Code, string Label)> Steps =
    [
        (OrderStatuses.PendingPayment, "Pago"),
        (OrderStatuses.ReceiptReceived, "Comprobante"),
        (OrderStatuses.ToFulfill, "En preparación"),
        (OrderStatuses.Sent, "Enviado"),
        (OrderStatuses.Completed, "Terminado"),
    ];

    /// <summary>Posición en los pasos (Rechazada cuenta como comprobante; Cancelada, ninguna).</summary>
    public static int StepOf(string status) => status switch
    {
        OrderStatuses.Rejected => 1,
        OrderStatuses.Cancelled => -1,
        _ => Steps.Select(s => s.Code).ToList().IndexOf(status),
    };
}

/// <summary>Datos para transferir de dbo.SiteSettings (B3.1 8A). Sin banco, titular ni CLABE: «En breve…» (6A).</summary>
public sealed record PaymentInfo(string? Bank, string? Beneficiary, string? Clabe, string? Card, string Instructions, string? ReceiptInstructions)
{
    public const string DefaultInstructions = "Usa tu código de pedido como concepto o referencia de la transferencia.";
    public const string DefaultReceiptInstructions = "Cuando transfieras, guarda tu comprobante: te lo pediremos para confirmar tu pago.";

    public bool IsConfigured => Bank is not null && Beneficiary is not null && Clabe is not null;

    public static PaymentInfo From(SiteSettingsSnapshot s) => new(
        s.OptionalText(SiteSettingKeys.TransferBank),
        s.OptionalText(SiteSettingKeys.TransferBeneficiary),
        s.OptionalText(SiteSettingKeys.TransferClabe),
        s.OptionalText(SiteSettingKeys.TransferCard),
        s.Text(SiteSettingKeys.TransferInstructions, DefaultInstructions),
        s.OptionalText(SiteSettingKeys.ReceiptInstructions));

    /// <summary>CLABE en grupos de 3-3-11-1 para leerla mejor (el botón copia los 18 dígitos).</summary>
    public static string GroupClabe(string clabe)
    {
        var digits = new string(clabe.Where(char.IsDigit).ToArray());
        return digits.Length == 18 ? string.Create(CultureInfo.InvariantCulture, $"{digits[..3]} {digits[3..6]} {digits[6..17]} {digits[17..]}") : clabe;
    }
}
