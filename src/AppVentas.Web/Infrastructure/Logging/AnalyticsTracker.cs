using System.Security.Cryptography;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>
/// Registra eventos de analítica en logs.AnalyticsEvents, sin IP. En la web, la sesión anónima
/// es la cookie "av_sid" (decisión B1.3 3A). <b>Nunca lanza excepciones.</b> F1/B1.3.
/// </summary>
public interface IAnalyticsTracker
{
    /// <param name="eventType">Uno de <see cref="AnalyticsEventTypes"/> (u otro nuevo).</param>
    /// <param name="sessionId">Para los bots (p. ej., el chat); en la web se toma de la cookie.</param>
    Task<LogWriteResult> TrackAsync(string eventType, object? data = null, AnalyticsChannel channel = AnalyticsChannel.Web,
        string? sessionId = null, int? userId = null, CancellationToken ct = default);
}

public sealed class AnalyticsTracker(
    ILogRepository repository,
    IHttpContextAccessor httpContextAccessor,
    ILogger<AnalyticsTracker> logger) : IAnalyticsTracker
{
    public async Task<LogWriteResult> TrackAsync(string eventType, object? data = null, AnalyticsChannel channel = AnalyticsChannel.Web,
        string? sessionId = null, int? userId = null, CancellationToken ct = default)
    {
        try
        {
            var context = httpContextAccessor.HttpContext;
            if (sessionId is null && channel == AnalyticsChannel.Web && context is not null)
            {
                sessionId = AnalyticsSession.GetOrCreate(context);
            }

            var row = new AnalyticsEventDto
            {
                EventType = LogSanitizer.Truncate(eventType, LogSanitizer.AnalyticsEventTypeLength) ?? "",
                Channel = channel.ToString(),
                SessionId = LogSanitizer.Truncate(sessionId, LogSanitizer.SessionIdLength),
                UserId = userId ?? RequestContext.UserIdOf(context),
                Data = LogSanitizer.ToSafeJson(data),
            };

            var result = await repository.InsertAnalyticsEventAsync(row, CancellationToken.None);
            if (result.IsSuccess && result.Value > 0)
            {
                return LogWriteResult.InDatabase(result.Value);
            }

            logger.LogWarning("No se pudo registrar el evento de analítica {EventType}: {Detail}", eventType, result.Detail ?? result.Message);
            return new LogWriteResult(LogStorage.None, null, result.Detail ?? result.Message);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo registrar el evento de analítica {EventType}.", eventType);
            return new LogWriteResult(LogStorage.None, null, ex.Message);
        }
    }
}

/// <summary>
/// Sesión anónima de analítica: cookie propia "av_sid", aleatoria, HttpOnly y de sesión
/// (sin fecha de expiración: se borra al cerrar el navegador). No identifica a nadie.
/// </summary>
public static class AnalyticsSession
{
    public const string CookieName = "av_sid";
    private const string ItemKey = "AppVentas.AnalyticsSessionId";

    public static string GetOrCreate(HttpContext context)
    {
        if (context.Items[ItemKey] is string cached) return cached;

        var existing = context.Request.Cookies[CookieName];
        if (IsValid(existing))
        {
            context.Items[ItemKey] = existing;
            return existing!;
        }

        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        context.Items[ItemKey] = id;
        if (!context.Response.HasStarted)
        {
            context.Response.Cookies.Append(CookieName, id, new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Path = "/",
            });
        }

        return id;
    }

    /// <summary>Solo se aceptan 32 caracteres hexadecimales en minúscula (lo que genera la app).</summary>
    public static bool IsValid(string? value) =>
        value is { Length: 32 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
