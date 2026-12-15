using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Areas.Dev.Controllers;

/// <summary>Hub de desarrollador: índice de fases/bloques y página por bloque. F1/B1.2.</summary>
[Area("Dev")]
[Route("dev")]
[ServiceFilter(typeof(DevAccessFilter), Order = DevAccessFilter.FilterOrder)]
[HasPermission(Permissions.Dev.Access)] // B1.5 · A-004
public sealed class DevController(
    IDevCheckRunner runner,
    DevCheckResultStore store,
    IOptions<RegionalSettings> regional,
    ILogRepository logRepository) : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        var phases = DevCatalog.Phases
            .Select(phase => new DevPhaseViewModel(
                phase.Id,
                phase.Name,
                phase.Blocks.Select(BuildSummary).ToList()))
            .ToList();

        return View(new DevIndexViewModel(phases));
    }

    [HttpGet("bloque/{id}")]
    public async Task<IActionResult> Block(string id, CancellationToken ct)
    {
        var block = DevCatalog.FindBlock(id);
        if (block is null)
        {
            return NotFound();
        }

        var phase = DevCatalog.Phases.First(p => p.Blocks.Contains(block));
        var rows = runner.GetChecks(block.Id).Select(BuildRow).ToList();

        // Últimos 20 errores relacionados con el bloque (§1.10, B1.3).
        var (errors, errorsProblem) = await DevErrorsController.LoadAsync(
            logRepository, new ErrorLogFilter(BlockErrorsTop, Block: block.Id), regional.Value, ct);

        return View(new DevBlockViewModel(block, $"{phase.Id} — {phase.Name}", Aggregate(block.Id), rows,
            new DevBlockErrorsViewModel(block.Id, errors, errorsProblem)));
    }

    public const int BlockErrorsTop = 20;

    /// <summary>Ejecuta checks desde la interfaz (botones "Probar" y "Probar todo").</summary>
    [HttpPost("probar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Run([FromForm] string? bloque, [FromForm] string? check, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(bloque) && !DevCatalog.ContainsBlock(bloque))
        {
            return NotFound();
        }

        var runs = await runner.RunAsync(bloque, string.IsNullOrWhiteSpace(check) ? null : check, ct);
        return Json(DevCheckReportDto.From(bloque, runs));
    }

    private DevBlockSummaryViewModel BuildSummary(DevBlock block)
    {
        var checks = runner.GetChecks(block.Id);
        var lastRun = checks
            .Select(c => store.Get(c.CheckId)?.RanAtUtc)
            .Where(d => d.HasValue)
            .Max();

        return new DevBlockSummaryViewModel(block.Id, block.Name, checks.Count, Aggregate(block.Id), FormatLocal(lastRun));
    }

    private DevCheckRowViewModel BuildRow(DevCheckInfo info)
    {
        var run = store.Get(info.CheckId);
        return new DevCheckRowViewModel(
            info,
            run?.Result.Status.ToString(),
            run?.Result.Message,
            run is null ? null : Math.Round(run.Result.Duration.TotalMilliseconds, 1),
            run?.Result.Details,
            FormatLocal(run?.RanAtUtc));
    }

    private DevBlockStatus Aggregate(string blockId)
    {
        var checks = runner.GetChecks(blockId);
        if (checks.Count == 0)
        {
            return DevBlockStatus.NoChecks;
        }

        var results = checks.Select(c => store.Get(c.CheckId)?.Result.Status).ToList();
        if (results.Contains(DevCheckStatus.Fail)) return DevBlockStatus.Fail;
        if (results.Contains(DevCheckStatus.Warning)) return DevBlockStatus.Warning;
        if (results.Contains(null)) return DevBlockStatus.NotRun;
        return DevBlockStatus.Ok;
    }

    private string? FormatLocal(DateTime? utc) =>
        utc is null ? null : regional.Value.ToLocal(utc.Value).ToString("dd/MM/yyyy HH:mm:ss");
}
