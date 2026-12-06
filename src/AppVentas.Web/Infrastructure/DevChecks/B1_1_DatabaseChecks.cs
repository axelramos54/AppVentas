using System.Diagnostics;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Services;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B1.1 · La app se conecta a la BD y ejecuta dbo.usp_System_Ping.</summary>
public sealed class DatabaseConnectionCheck(IDatabaseHealthService health) : IDevCheck
{
    public string Block => "B1.1";
    public string Name => "Conexión a la BD";
    public string Description => "Abre una conexión y ejecuta dbo.usp_System_Ping.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var report = await health.CheckAsync(ct);
        return report.IsHealthy
            ? DevCheckResult.Ok(report.Message, report.Duration)
            : DevCheckResult.Fail(report.Message, report.Duration);
    }
}

/// <summary>B1.1 · La versión de SQL Server es 2025 (17.x), igual que el hosting (A-012).</summary>
public sealed class SqlServerVersionCheck(IDatabaseHealthService health) : IDevCheck
{
    public const string ExpectedMajorVersion = "17.";

    public string Block => "B1.1";
    public string Name => "Versión de SQL Server";
    public string Description => "Confirma SQL Server 2025 (17.x) y el nivel de compatibilidad 170.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var report = await health.CheckAsync(ct);
        if (!report.IsHealthy || report.Ping is null)
        {
            return DevCheckResult.Fail(report.Message, report.Duration);
        }

        var ping = report.Ping;
        var details = $"{ping.ServerEdition} · compatibilidad {ping.CompatibilityLevel}";
        return ping.ServerVersion.StartsWith(ExpectedMajorVersion, StringComparison.Ordinal) && ping.CompatibilityLevel >= 170
            ? DevCheckResult.Ok($"SQL Server {ping.ServerVersion}", report.Duration, details)
            : DevCheckResult.Warning(
                $"SQL Server {ping.ServerVersion}: el hosting usa 2025 (17.x, compatibilidad 170).",
                report.Duration, details);
    }
}

/// <summary>B1.1 · dbo.SchemaVersions tiene registros y se puede leer.</summary>
public sealed class SchemaVersionsCheck(ISystemRepository repository) : IDevCheck
{
    public string Block => "B1.1";
    public string Name => "Últimos scripts aplicados";
    public string Description => "Lee los últimos 5 registros de dbo.SchemaVersions.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var result = await repository.GetLatestSchemaVersionsAsync(5, ct);
            watch.Stop();

            if (result.IsFailure)
            {
                return DevCheckResult.Fail(result.Message ?? "Error al leer SchemaVersions.", watch.Elapsed, result.Detail);
            }

            var rows = result.Value;
            if (rows.Count == 0)
            {
                return DevCheckResult.Warning("SchemaVersions está vacía.", watch.Elapsed);
            }

            var details = string.Join(Environment.NewLine, rows.Select(r => $"{r.AppliedAt:yyyy-MM-dd HH:mm} UTC · {r.Block} · {r.Id}"));
            return DevCheckResult.Ok($"Último: {rows[0].Id}", watch.Elapsed, details);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            watch.Stop();
            return DevCheckResult.Fail($"No se pudo leer SchemaVersions: {ex.Message}", watch.Elapsed);
        }
    }
}
