using AppVentas.Web.Infrastructure.DevChecks;

namespace AppVentas.Web.Models.ViewModels;

/// <summary>Estado agregado de un bloque en el hub /dev.</summary>
public enum DevBlockStatus
{
    NoChecks,
    NotRun,
    Ok,
    Warning,
    Fail,
}

public sealed record DevIndexViewModel(IReadOnlyList<DevPhaseViewModel> Phases);

public sealed record DevPhaseViewModel(string Id, string Name, IReadOnlyList<DevBlockSummaryViewModel> Blocks);

public sealed record DevBlockSummaryViewModel(
    string Id,
    string Name,
    int CheckCount,
    DevBlockStatus Status,
    string? LastRunLocal);

public sealed record DevBlockViewModel(
    DevBlock Block,
    string PhaseName,
    DevBlockStatus Status,
    IReadOnlyList<DevCheckRowViewModel> Checks);

public sealed record DevCheckRowViewModel(
    DevCheckInfo Info,
    string? Status,
    string? Message,
    double? DurationMs,
    string? Details,
    string? RanAtLocal);

/// <summary>Respuesta JSON de los checks (/dev/api/checks y /dev/probar).</summary>
public sealed record DevCheckReportDto(
    string? Bloque,
    int Total,
    int Ok,
    int Warning,
    int Fail,
    IReadOnlyList<DevCheckRunDto> Results)
{
    public static DevCheckReportDto From(string? block, IReadOnlyList<DevCheckRun> runs) => new(
        block,
        runs.Count,
        runs.Count(r => r.Result.Status == DevCheckStatus.Ok),
        runs.Count(r => r.Result.Status == DevCheckStatus.Warning),
        runs.Count(r => r.Result.Status == DevCheckStatus.Fail),
        runs.Select(DevCheckRunDto.From).ToList());
}

public sealed record DevCheckRunDto(
    string CheckId,
    string Block,
    string Name,
    string Description,
    string Status,
    string Message,
    double DurationMs,
    string? Details,
    DateTime RanAtUtc)
{
    public static DevCheckRunDto From(DevCheckRun run) => new(
        run.CheckId,
        run.Block,
        run.Name,
        run.Description,
        run.Result.Status.ToString(),
        run.Result.Message,
        Math.Round(run.Result.Duration.TotalMilliseconds, 1),
        run.Result.Details,
        run.RanAtUtc);
}
