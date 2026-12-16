using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers.Api;

/// <summary>Clic enviado desde el navegador con navigator.sendBeacon (F2/B2.2 5A; CategoryClick B2.3 7A; ActionClick B2.4 8A).</summary>
public sealed class ClientAnalyticsEvent
{
    public string? Type { get; set; }
    public string? Category { get; set; }
    public string? Item { get; set; }

    /// <summary>Tipo de botón de categoría (catalog.ActionTypes.Code) en ActionClick.</summary>
    public string? Action { get; set; }

    /// <summary>Slug del paquete en BundleItemAdd / BundleItemRemove (B2.6).</summary>
    public string? Bundle { get; set; }
}

/// <summary>Qué datos lleva cada tipo de clic además de la categoría.</summary>
public enum ClientEventShape { CategoryOnly, WithItem, WithAction, WithBundleItem }

/// <summary>
/// POST /api/analitica: solo acepta los tipos de la lista (clics del Inicio) con slugs válidos; sin IP.
/// Límite por IP (política "analytics") y cuerpo pequeño. Responde 204 o 400.
/// </summary>
[ApiController]
[Route("api/analitica")]
public sealed class AnalyticsController(IAnalyticsTracker tracker) : ControllerBase
{
    public const string RateLimitPolicy = "analytics";
    public const int MaxBodyBytes = 1024;

    /// <summary>Tipos aceptados y qué datos llevan.</summary>
    public static readonly IReadOnlyDictionary<string, ClientEventShape> AllowedTypes = new Dictionary<string, ClientEventShape>(StringComparer.Ordinal)
    {
        [AnalyticsEventTypes.ShelfItemClick] = ClientEventShape.WithItem,
        [AnalyticsEventTypes.ShelfViewAll] = ClientEventShape.CategoryOnly,
        [AnalyticsEventTypes.CategoryClick] = ClientEventShape.CategoryOnly,
        [AnalyticsEventTypes.ActionClick] = ClientEventShape.WithAction,
        [AnalyticsEventTypes.BundleItemAdd] = ClientEventShape.WithBundleItem,
        [AnalyticsEventTypes.BundleItemRemove] = ClientEventShape.WithBundleItem,
    };

    /// <summary>Valida el evento: tipo permitido, categoría con formato de slug y solo los datos de su forma.</summary>
    public static bool IsValid(ClientAnalyticsEvent? e) =>
        e?.Type is { } type
        && AllowedTypes.TryGetValue(type, out var shape)
        && Slug.IsValid(e.Category) && e.Category!.Length <= 100
        && (shape is ClientEventShape.WithItem or ClientEventShape.WithBundleItem ? Slug.IsValid(e.Item) : e.Item is null)
        && (shape == ClientEventShape.WithBundleItem ? Slug.IsValid(e.Bundle) && e.Bundle!.Length <= 100 : e.Bundle is null)
        && (shape == ClientEventShape.WithAction ? CatalogCodes.ActionTypes.All.Contains(e.Action) : e.Action is null);

    [HttpPost("")]
    [EnableRateLimiting(RateLimitPolicy)]
    [RequestSizeLimit(MaxBodyBytes)]
    [Consumes("application/json", "text/plain")]
    public async Task<IActionResult> Track(CancellationToken ct)
    {
        // sendBeacon puede enviar text/plain: se lee el cuerpo a mano y se interpreta como JSON.
        ClientAnalyticsEvent? e;
        try
        {
            e = await System.Text.Json.JsonSerializer.DeserializeAsync<ClientAnalyticsEvent>(Request.Body,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web), ct);
        }
        catch (System.Text.Json.JsonException)
        {
            return BadRequest();
        }

        if (!IsValid(e)) return BadRequest();
        object data = AllowedTypes[e!.Type!] switch
        {
            ClientEventShape.WithItem => new { category = e.Category, item = e.Item },
            ClientEventShape.WithAction => new { category = e.Category, action = e.Action },
            ClientEventShape.WithBundleItem => new { category = e.Category, bundle = e.Bundle, item = e.Item },
            _ => new { category = e.Category },
        };
        await tracker.TrackAsync(e.Type!, data, ct: ct);
        return NoContent();
    }
}

/// <summary>Registro del límite de /api/analitica: 60 eventos por minuto por IP (la IP no se guarda).</summary>
public static class ClientAnalyticsExtensions
{
    public const int PermitPerMinute = 60;

    public static IServiceCollection AddClientAnalytics(this IServiceCollection services)
    {
        services.Configure<RateLimiterOptions>(options =>
            options.AddPolicy(AnalyticsController.RateLimitPolicy, context =>
                System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                    _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                    {
                        PermitLimit = PermitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    })));
        return services;
    }
}
