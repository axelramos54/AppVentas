using System.Globalization;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Resultado de una pasada de limpieza: archivos revisados, vencidos (borrados o por borrar) y bytes liberados.</summary>
public sealed record DeliveryCleanupResult(int Checked, int Expired, long FreedBytes, bool DryRun);

/// <summary>
/// Borra los archivos entregados cuyo plazo venció (B3.6, regla 3C). El plan gratuito no tiene tareas programadas:
/// la corre <see cref="DeliveryFileCleanupService"/> al arrancar y cada pocas horas. Cada archivo borrado queda en logs.EventLogs.
/// Con dryRun solo cuenta (lo usa el check de /dev, que no escribe). onlyOrderId limita la pasada a un pedido (checks y pruebas).
/// </summary>
public sealed class DeliveryFileCleanup(
    IServiceScopeFactory scopes,
    IOrderFileStore files,
    DeliveryRetention retention,
    TimeProvider clock,
    ILogger<DeliveryFileCleanup> logger)
{
    public async Task<Result<DeliveryCleanupResult>> RunAsync(bool dryRun, CancellationToken ct, DateTime? nowUtc = null, int? onlyOrderId = null)
    {
        await using var scope = scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ISalesRepository>();
        var events = scope.ServiceProvider.GetRequiredService<IEventLogger>();
        var now = nowUtc ?? clock.GetUtcNow().UtcDateTime;

        var candidates = await repository.GetFileCandidatesAsync(ct);
        if (candidates.IsFailure) return Result<DeliveryCleanupResult>.Failure(candidates.Code, candidates.Message, candidates.Detail);

        int expired = 0;
        long freed = 0;
        var list = onlyOrderId is { } only ? candidates.Value.Where(c => c.OrderId == only).ToList() : candidates.Value;
        foreach (var c in list)
        {
            if (retention.ExpiresAt(c.BaseAt, c.OrderFileBytes, c.OrderFileCount) > now) continue;
            expired++;
            var path = files.PhysicalPath(c.FilePath);
            var size = c.SizeBytes ?? (path is null ? 0 : new FileInfo(path).Length);
            if (dryRun) { freed += size; continue; }

            // Primero la marca en la BD (el cliente deja de ver «Descargar») y luego el archivo.
            var marked = await repository.MarkFileExpiredAsync(c.DeliveryId, ct);
            if (marked.IsFailure) { logger.LogWarning("No se pudo marcar como vencida la entrega {DeliveryId}: {Message}", c.DeliveryId, marked.Message); continue; }
            if (!marked.Value) continue; // otra pasada ya la marcó
            files.Delete(c.FilePath);
            freed += size;
            await events.LogAsync(SalesEvents.DeliveryFileExpired, "Order", c.OrderId.ToString(CultureInfo.InvariantCulture),
                $"Archivo de entrega borrado por vencimiento ({OrderFileStore.Megabytes(size)}).",
                new { deliveryId = c.DeliveryId, c.OrderItemId, size, baseAt = c.BaseAt, days = retention.DaysFor(c.OrderFileBytes, c.OrderFileCount) }, null, ct);
        }

        return Result<DeliveryCleanupResult>.Success(new DeliveryCleanupResult(list.Count, expired, freed, dryRun));
    }
}

/// <summary>Corre la limpieza al arrancar (tras un breve retraso) y luego cada CleanupEveryHours. Nunca tumba la app.</summary>
public sealed class DeliveryFileCleanupService(
    DeliveryFileCleanup cleanup,
    IOptions<DeliveryRetentionOptions> options,
    ILogger<DeliveryFileCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.CleanupEnabled) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, settings.CleanupStartupDelaySeconds)), stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(Math.Max(1, settings.CleanupEveryHours)));
            do
            {
                try
                {
                    var result = await cleanup.RunAsync(dryRun: false, stoppingToken);
                    if (result.IsFailure) logger.LogWarning("Limpieza de entregas: {Message}", result.Message);
                    else if (result.Value.Expired > 0) logger.LogInformation("Limpieza de entregas: {Count} archivos borrados ({Bytes} bytes).", result.Value.Expired, result.Value.FreedBytes);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "La limpieza de entregas falló; se intentará en la siguiente pasada.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // la app se está deteniendo
        }
    }
}
