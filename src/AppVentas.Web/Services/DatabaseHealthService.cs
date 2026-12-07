using System.Diagnostics;
using AppVentas.Web.Data;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Services;

/// <summary>Estado de la BD según dbo.usp_System_Ping. F1/B1.1.</summary>
public sealed record DatabaseHealthReport(
    bool IsHealthy,
    TimeSpan Duration,
    DatabasePingDto? Ping,
    string Message);

public interface IDatabaseHealthService
{
    Task<DatabaseHealthReport> CheckAsync(CancellationToken ct);
}

public sealed class DatabaseHealthService(
    ISystemRepository repository,
    ISqlConnectionFactory connectionFactory,
    ILogger<DatabaseHealthService> logger)
    : IDatabaseHealthService
{
    public async Task<DatabaseHealthReport> CheckAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var result = await repository.PingAsync(ct);
            watch.Stop();

            if (result.IsFailure || result.Value is null)
            {
                return new DatabaseHealthReport(false, watch.Elapsed, null,
                    $"{result.Message ?? "La BD no devolvió datos."} ({connectionFactory.DescribeTarget()})");
            }

            var ping = result.Value;
            return new DatabaseHealthReport(true, watch.Elapsed, ping,
                $"Conectado a {ping.DatabaseName} (SQL Server {ping.ServerVersion}).");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Un chequeo de salud no debe tumbar a quien lo llama: informa la falla.
            watch.Stop();
            logger.LogError(ex, "Falló el chequeo de salud de la BD.");
            return new DatabaseHealthReport(false, watch.Elapsed, null,
                $"No se pudo conectar a la BD ({connectionFactory.DescribeTarget()}): {ex.Message}");
        }
    }
}
