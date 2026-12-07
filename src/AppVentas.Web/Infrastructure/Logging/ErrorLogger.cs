using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Models.Dtos;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>
/// Registra errores en logs.ErrorLogs. Si la BD falla, los guarda en el archivo alternativo.
/// <b>Nunca lanza excepciones</b>: un fallo al registrar no debe tumbar la app. F1/B1.3.
/// </summary>
public interface IErrorLogger
{
    Task<LogWriteResult> LogAsync(ErrorLogEntry entry, CancellationToken ct = default);

    Task<LogWriteResult> LogExceptionAsync(Exception exception, string? source = null, string? block = null,
        ErrorLevel level = ErrorLevel.Error, CancellationToken ct = default);
}

public sealed class ErrorLogger(
    ILogRepository repository,
    FallbackLogWriter fallback,
    IHttpContextAccessor httpContextAccessor,
    IOptions<LogsOptions> options,
    ILogger<ErrorLogger> logger) : IErrorLogger
{
    public Task<LogWriteResult> LogExceptionAsync(Exception exception, string? source = null, string? block = null,
        ErrorLevel level = ErrorLevel.Error, CancellationToken ct = default) =>
        LogAsync(ErrorLogEntry.FromException(exception, source, block, level), ct);

    public async Task<LogWriteResult> LogAsync(ErrorLogEntry entry, CancellationToken ct = default)
    {
        ErrorLogDto row;
        try
        {
            row = ToRow(entry);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo preparar el registro de error: {Message}", entry.Message);
            return new LogWriteResult(LogStorage.None, null, ex.Message);
        }

        // Siempre queda también en el log del framework (consola / log del hosting).
        logger.Log(ToLogLevel(entry.Level), "[{RequestId}] {Source}: {Message}", row.RequestId, row.Source, row.Message);

        string databaseError;
        try
        {
            // Se registra aunque la petición se haya cancelado: el error ya ocurrió.
            var result = await repository.InsertErrorAsync(row, CancellationToken.None);
            if (result.IsSuccess && result.Value > 0)
            {
                return LogWriteResult.InDatabase(result.Value);
            }

            databaseError = result.Detail ?? result.Message ?? "El SP no devolvió el Id.";
        }
        catch (Exception ex)
        {
            databaseError = $"{ex.GetType().Name}: {ex.Message}";
        }

        logger.LogWarning("No se pudo guardar el error en la BD ({DatabaseError}); se usa el archivo alternativo.", databaseError);

        var saved = fallback.TryWrite(new FallbackLogRecord
        {
            OccurredAt = DateTime.UtcNow,
            Level = row.Level,
            Source = row.Source,
            Message = row.Message,
            StackTrace = row.StackTrace,
            Path = row.Path,
            UserId = row.UserId,
            RequestId = row.RequestId,
            Block = row.Block,
            DatabaseError = LogSanitizer.Truncate(databaseError, LogSanitizer.MessageLength),
        });

        return saved
            ? new LogWriteResult(LogStorage.File, null, databaseError)
            : new LogWriteResult(LogStorage.None, null, databaseError);
    }

    private ErrorLogDto ToRow(ErrorLogEntry entry)
    {
        var context = httpContextAccessor.HttpContext;
        var path = entry.Path ?? (context is null ? null : $"{context.Request.PathBase}{context.Request.Path}");

        return new ErrorLogDto
        {
            Level = entry.Level.ToString(),
            Source = LogSanitizer.Truncate(string.IsNullOrWhiteSpace(entry.Source) ? "Desconocido" : entry.Source, LogSanitizer.SourceLength)!,
            Message = LogSanitizer.Truncate(string.IsNullOrWhiteSpace(entry.Message) ? "(sin mensaje)" : entry.Message, LogSanitizer.MessageLength)!,
            StackTrace = LogSanitizer.Truncate(entry.StackTrace, Math.Max(100, options.Value.MaxStackTraceLength)),
            Path = LogSanitizer.PathOnly(path),
            UserId = entry.UserId ?? RequestContext.UserIdOf(context),
            RequestId = LogSanitizer.Truncate(entry.RequestId ?? RequestContext.RequestIdOf(context), LogSanitizer.RequestIdLength),
            Block = LogSanitizer.Truncate(entry.Block, LogSanitizer.BlockLength),
        };
    }

    private static LogLevel ToLogLevel(ErrorLevel level) => level switch
    {
        ErrorLevel.Warning => LogLevel.Warning,
        ErrorLevel.Critical => LogLevel.Critical,
        _ => LogLevel.Error,
    };
}
