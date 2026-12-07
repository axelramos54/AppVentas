using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>
/// Registra hechos importantes del sitio en logs.EventLogs (p. ej., un cambio en el catálogo o una entrega).
/// <b>Nunca lanza excepciones.</b> F1/B1.3.
/// </summary>
public interface IEventLogger
{
    /// <param name="data">Objeto o cadena JSON; las propiedades sensibles se guardan como "[oculto]".</param>
    Task<LogWriteResult> LogAsync(string eventType, string? entity = null, string? entityId = null,
        string? description = null, object? data = null, int? userId = null, CancellationToken ct = default);
}

public sealed class EventLogger(
    ILogRepository repository,
    IHttpContextAccessor httpContextAccessor,
    ILogger<EventLogger> logger) : IEventLogger
{
    public async Task<LogWriteResult> LogAsync(string eventType, string? entity = null, string? entityId = null,
        string? description = null, object? data = null, int? userId = null, CancellationToken ct = default)
    {
        try
        {
            var row = new EventLogDto
            {
                EventType = LogSanitizer.Truncate(eventType, LogSanitizer.EventTypeLength) ?? "",
                Entity = LogSanitizer.Truncate(entity, LogSanitizer.EntityLength),
                EntityId = LogSanitizer.Truncate(entityId, LogSanitizer.EntityLength),
                UserId = userId ?? RequestContext.UserIdOf(httpContextAccessor.HttpContext),
                Description = LogSanitizer.Truncate(description, LogSanitizer.DescriptionLength),
                Data = LogSanitizer.ToSafeJson(data),
            };

            var result = await repository.InsertEventAsync(row, CancellationToken.None);
            if (result.IsSuccess && result.Value > 0)
            {
                return LogWriteResult.InDatabase(result.Value);
            }

            logger.LogWarning("No se pudo registrar el evento {EventType}: {Detail}", eventType, result.Detail ?? result.Message);
            return new LogWriteResult(LogStorage.None, null, result.Detail ?? result.Message);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo registrar el evento {EventType}.", eventType);
            return new LogWriteResult(LogStorage.None, null, ex.Message);
        }
    }
}
