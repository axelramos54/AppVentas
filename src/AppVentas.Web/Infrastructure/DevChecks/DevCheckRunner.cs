using System.Collections.Concurrent;
using System.Diagnostics;
using AppVentas.Web.Infrastructure.Logging;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Resultado de un check ya ejecutado, con su identidad y la hora.</summary>
public sealed record DevCheckRun(
    string CheckId,
    string Block,
    string Name,
    string Description,
    DevCheckResult Result,
    DateTime RanAtUtc);

/// <summary>Información de un check registrado (sin ejecutarlo).</summary>
public sealed record DevCheckInfo(string CheckId, string Block, string Name, string Description);

/// <summary>
/// Últimos resultados de los checks, en memoria (decisión B1.2 2A): se pierden al reiniciar la app.
/// </summary>
public sealed class DevCheckResultStore
{
    private readonly ConcurrentDictionary<string, DevCheckRun> _runs = new(StringComparer.Ordinal);

    public void Save(DevCheckRun run) => _runs[run.CheckId] = run;

    public DevCheckRun? Get(string checkId) => _runs.TryGetValue(checkId, out var run) ? run : null;
}

public interface IDevCheckRunner
{
    /// <summary>Checks registrados, opcionalmente filtrados por bloque, ordenados por bloque y nombre.</summary>
    IReadOnlyList<DevCheckInfo> GetChecks(string? block = null);

    /// <summary>Ejecuta los checks del bloque (o todos si es null). Si se indica checkId, solo ese.</summary>
    Task<IReadOnlyList<DevCheckRun>> RunAsync(string? block, string? checkId, CancellationToken ct);
}

/// <summary>
/// Ejecuta checks de uno en uno, con límite de tiempo, midiendo la duración y
/// convirtiendo cualquier excepción en Fail. Guarda cada resultado en <see cref="DevCheckResultStore"/>.
/// Desde B1.3, la excepción de un check se registra en logs.ErrorLogs con el bloque del check.
/// </summary>
public sealed class DevCheckRunner(
    IEnumerable<IDevCheck> checks,
    DevCheckResultStore store,
    ILogger<DevCheckRunner> logger,
    TimeSpan? timeout = null,
    IErrorLogger? errorLogger = null) : IDevCheckRunner
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    private readonly TimeSpan _timeout = timeout ?? DefaultTimeout;

    private readonly IReadOnlyList<IDevCheck> _checks = checks
        .OrderBy(c => c.Block, StringComparer.Ordinal)
        .ThenBy(c => c.Name, StringComparer.CurrentCulture)
        .ToList();

    public static string IdOf(IDevCheck check) => check.GetType().Name;

    public IReadOnlyList<DevCheckInfo> GetChecks(string? block = null) =>
        Filter(block).Select(c => new DevCheckInfo(IdOf(c), c.Block, c.Name, c.Description)).ToList();

    public async Task<IReadOnlyList<DevCheckRun>> RunAsync(string? block, string? checkId, CancellationToken ct)
    {
        var selected = Filter(block)
            .Where(c => checkId is null || string.Equals(IdOf(c), checkId, StringComparison.Ordinal))
            .ToList();

        var runs = new List<DevCheckRun>(selected.Count);
        foreach (var check in selected)
        {
            var result = await RunOneAsync(check, ct);
            var run = new DevCheckRun(IdOf(check), check.Block, check.Name, check.Description, result, DateTime.UtcNow);
            store.Save(run);
            runs.Add(run);
        }

        return runs;
    }

    private IEnumerable<IDevCheck> Filter(string? block) =>
        string.IsNullOrWhiteSpace(block)
            ? _checks
            : _checks.Where(c => string.Equals(c.Block, block.Trim(), StringComparison.OrdinalIgnoreCase));

    private async Task<DevCheckResult> RunOneAsync(IDevCheck check, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_timeout);
        var watch = Stopwatch.StartNew();
        try
        {
            return await check.RunAsync(limit.Token);
        }
        catch (Exception ex) when (limit.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            // Venció el límite. SqlClient no lanza OperationCanceledException al cancelar un comando en curso, sino
            // SqlException («Operación cancelada por el usuario»): también es tiempo agotado, no un error del check (B3.3).
            logger.LogWarning("El check {CheckId} del bloque {Block} superó {Seconds} s ({Exception}).", IdOf(check), check.Block, _timeout.TotalSeconds, ex.GetType().Name);
            return DevCheckResult.Fail($"Se agotó el tiempo ({_timeout.TotalSeconds:0.#} s).", watch.Elapsed,
                "Si se repite con la BD libre, revisa el check; si es ocasional, el servidor SQL estaba lento.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "El check {CheckId} del bloque {Block} lanzó una excepción.", IdOf(check), check.Block);
            if (errorLogger is not null)
            {
                await errorLogger.LogExceptionAsync(ex, $"DevCheck {IdOf(check)}", check.Block, ct: CancellationToken.None);
            }

            return DevCheckResult.Fail($"Excepción: {ex.Message}", watch.Elapsed, ex.GetType().FullName);
        }
    }
}
