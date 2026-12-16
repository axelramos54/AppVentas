using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers.Api;

/// <summary>Clic enviado desde el navegador con navigator.sendBeacon (F2/B2.2 5A; CategoryClick en B2.3 7A).</summary>
public sealed class ClientAnalyticsEvent
{
    public string? Type { get; set; }
    public string? Category { get; set; }
    public string? Item { get; set; }
}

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

    /// <summary>Tipos aceptados y si llevan elemento.</summary>
    public static readonly IReadOnlyDictionary<string, bool> AllowedTypes = new Dictionary<string, bool>(StringComparer.Ordinal)
    {
        [AnalyticsEventTypes.ShelfItemClick] = true,
        [AnalyticsEventTypes.ShelfViewAll] = false,
        [AnalyticsEventTypes.CategoryClick] = false,
    };

    /// <summary>Valida el evento: tipo permitido, categoría y (si aplica) elemento con formato de slug.</summary>
    public static bool IsValid(ClientAnalyticsEvent? e) =>
        e?.Type is { } type
        && AllowedTypes.TryGetValue(type, out var needsItem)
        && Slug.IsValid(e.Category) && e.Category!.Length <= 100
        && (needsItem ? Slug.IsValid(e.Item) : e.Item is null);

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
        await tracker.TrackAsync(e!.Type!, e.Item is null ? new { category = e.Category } : new { category = e.Category, item = e.Item }, ct: ct);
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
