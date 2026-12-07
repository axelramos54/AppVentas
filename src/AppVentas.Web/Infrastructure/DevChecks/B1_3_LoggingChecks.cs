using System.Diagnostics;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>
/// B1.3 · Escribe un error de prueba con IErrorLogger y lo lee con su Id y RequestId.
/// Datos "__dev__" que se borran al terminar; solo contra SQL Server local (A-017).
/// </summary>
public sealed class ErrorLogWriteReadCheck(IErrorLogger errorLogger, ILogRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B1.3";
    public string Name => "Escribir y leer un error";
    public string Description => "Registra un error __dev__ con IErrorLogger, lo lee por Id (con su RequestId) y lo borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var requestId = $"{DevData.Prefix}{Guid.NewGuid():N}";
        try
        {
            var written = await errorLogger.LogAsync(new ErrorLogEntry
            {
                Level = ErrorLevel.Warning,
                Source = $"{DevData.Prefix}{nameof(ErrorLogWriteReadCheck)}",
                Message = "Error de prueba del check de B1.3.",
                StackTrace = "(sin stack trace)",
                RequestId = requestId,
                Block = Block,
            }, ct);

            if (written.Storage != LogStorage.Database || written.Id is null)
            {
                return DevCheckResult.Fail($"No se guardó en la BD (quedó en: {written.Storage}). {written.Error}", watch.Elapsed);
            }

            var read = await repository.GetErrorByIdAsync(written.Id.Value, ct);
            watch.Stop();
            if (read.IsFailure || read.Value is null)
            {
                return DevCheckResult.Fail($"Se escribió el Id {written.Id} pero no se pudo leer: {read.Detail ?? read.Message}", watch.Elapsed);
            }

            var row = read.Value;
            var ok = row.RequestId == requestId && row.Block == Block && row.Level == "Warning" && row.StackTrace is not null;
            return ok
                ? DevCheckResult.Ok($"Error {row.Id} escrito y leído con su RequestId.", watch.Elapsed)
                : DevCheckResult.Fail("El error leído no coincide con el escrito.", watch.Elapsed,
                    $"RequestId {row.RequestId} · Block {row.Block} · Level {row.Level}");
        }
        finally
        {
            await repository.DeleteDevRowsAsync(CancellationToken.None);
        }
    }
}

/// <summary>B1.3 · Registra un evento de prueba con IEventLogger (con datos JSON sensibles ocultos) y lo lee.</summary>
public sealed class EventLogCheck(IEventLogger eventLogger, ILogRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B1.3";
    public string Name => "Registrar un evento";
    public string Description => "Registra un evento __dev__ con IEventLogger, comprueba que el JSON oculta datos sensibles y lo borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var eventType = $"{DevData.Prefix}Check";
        try
        {
            var written = await eventLogger.LogAsync(eventType, "DevCheck", "B1.3", "Evento de prueba del check de B1.3.",
                new { bloque = "B1.3", password = "no-debe-guardarse" }, ct: ct);

            if (written.Id is null)
            {
                return DevCheckResult.Fail($"No se registró el evento: {written.Error}", watch.Elapsed);
            }

            var read = await repository.GetLatestEventsAsync(20, eventType, ct);
            watch.Stop();
            var row = read.IsSuccess ? read.Value.FirstOrDefault(e => e.Id == written.Id) : null;
            if (row is null)
            {
                return DevCheckResult.Fail($"Se escribió el Id {written.Id} pero no se pudo leer.", watch.Elapsed, read.Detail);
            }

            if (row.Data is null || row.Data.Contains("no-debe-guardarse", StringComparison.Ordinal) || !row.Data.Contains(LogSanitizer.Hidden, StringComparison.Ordinal))
            {
                return DevCheckResult.Fail("El JSON no ocultó la propiedad sensible.", watch.Elapsed, row.Data);
            }

            return DevCheckResult.Ok($"Evento {row.Id} registrado y leído.", watch.Elapsed, row.Data);
        }
        finally
        {
            await repository.DeleteDevRowsAsync(CancellationToken.None);
        }
    }
}

/// <summary>B1.3 · Registra un evento de analítica de prueba con IAnalyticsTracker (sin IP) y lo lee.</summary>
public sealed class AnalyticsEventCheck(IAnalyticsTracker tracker, ILogRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B1.3";
    public string Name => "Registrar un evento de analítica";
    public string Description => "Registra un PageView __dev__ en el canal Web con IAnalyticsTracker, lo lee y lo borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var eventType = $"{DevData.Prefix}{AnalyticsEventTypes.PageView}";
        // Sesión explícita: así el check no crea la cookie av_sid en el navegador de quien prueba.
        var sessionId = $"{DevData.Prefix}{Guid.NewGuid():N}"[..32];
        try
        {
            var written = await tracker.TrackAsync(eventType, new { path = "/dev" }, AnalyticsChannel.Web, sessionId, ct: ct);
            if (written.Id is null)
            {
                return DevCheckResult.Fail($"No se registró el evento de analítica: {written.Error}", watch.Elapsed);
            }

            var read = await repository.GetLatestAnalyticsEventsAsync(20, eventType, "Web", ct);
            watch.Stop();
            var row = read.IsSuccess ? read.Value.FirstOrDefault(e => e.Id == written.Id) : null;
            if (row is null)
            {
                return DevCheckResult.Fail($"Se escribió el Id {written.Id} pero no se pudo leer.", watch.Elapsed, read.Detail);
            }

            return row.SessionId == sessionId && row.Channel == "Web"
                ? DevCheckResult.Ok($"Evento de analítica {row.Id} registrado y leído.", watch.Elapsed, row.Data)
                : DevCheckResult.Fail("El evento leído no coincide con el escrito.", watch.Elapsed);
        }
        finally
        {
            await repository.DeleteDevRowsAsync(CancellationToken.None);
        }
    }
}

/// <summary>B1.3 · La carpeta del archivo alternativo existe o se puede crear, y se puede escribir en ella.</summary>
public sealed class FallbackLogFolderCheck(FallbackLogWriter fallback) : IDevCheck
{
    public string Block => "B1.3";
    public string Name => "Archivo alternativo de errores";
    public string Description => "Comprueba que se puede escribir en la carpeta del archivo alternativo y cuenta los errores que hay en él.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var probe = Path.Combine(fallback.Folder, $".{DevData.Prefix}{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(fallback.Folder);
            File.WriteAllText(probe, "ok");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult(DevCheckResult.Fail($"No se puede escribir en {fallback.Folder}: {ex.Message}", watch.Elapsed));
        }
        finally
        {
            try { File.Delete(probe); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* temporal: se ignora */ }
        }

        var pending = fallback.ReadLatest(100).Count;
        watch.Stop();
        return Task.FromResult(pending == 0
            ? DevCheckResult.Ok("La carpeta es escribible y no hay errores en archivo.", watch.Elapsed, fallback.Folder)
            : DevCheckResult.Warning($"Hay {pending} errores en el archivo alternativo: la BD falló en algún momento. Revísalos en /dev/errores.",
                watch.Elapsed, fallback.Folder));
    }
}
