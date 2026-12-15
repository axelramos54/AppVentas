using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Areas.Dev.Controllers;

/// <summary>Visor básico de errores en /dev (lista, filtros, detalle) y error provocado de prueba. F1/B1.3.</summary>
[Area("Dev")]
[Route("dev/errores")]
[ServiceFilter(typeof(DevAccessFilter), Order = DevAccessFilter.FilterOrder)]
[HasPermission(Permissions.Dev.Access)] // B1.5 · A-004
public sealed class DevErrorsController(
    ILogRepository repository,
    FallbackLogWriter fallback,
    IOptions<RegionalSettings> regional) : Controller
{
    public const int DefaultTop = 100;
    public const int FallbackTop = 20;

    /// <summary>Mensaje del error de prueba (lo usan las pruebas y el check).</summary>
    public const string ProvokedMessage = "Error de prueba provocado desde /dev (B1.3).";

    public static readonly string[] Levels = ["Warning", "Error", "Critical"];

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? nivel, [FromQuery] string? bloque, [FromQuery] string? texto, [FromQuery] string? requestId,
        CancellationToken ct)
    {
        var filter = new ErrorLogFilter(
            DefaultTop,
            Block: bloque,
            Level: Levels.Contains(nivel) ? nivel : null,
            Search: texto,
            RequestId: requestId);

        var (rows, error) = await LoadAsync(repository, filter, regional.Value, ct);
        var fallbackRows = fallback.ReadLatest(FallbackTop)
            .Select(r => new DevFallbackRowViewModel(
                Local(r.OccurredAt), r.Level, r.Source, r.Message, r.Path, r.RequestId, r.Block, r.StackTrace, r.DatabaseError))
            .ToList();

        return View(new DevErrorsViewModel(filter, rows, error, fallbackRows, fallback.Folder));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct)
    {
        var result = await repository.GetErrorByIdAsync(id, ct);
        if (result.IsFailure && result.Code == BusinessErrorCode.NotFound)
        {
            return NotFound();
        }

        if (result.IsFailure || result.Value is null)
        {
            return Problem(result.Detail ?? result.Message);
        }

        return View(new DevErrorDetailViewModel(result.Value, Local(result.Value.OccurredAt)));
    }

    /// <summary>Lanza una excepción no controlada: el usuario ve la página 500 y el error queda en el visor (criterio de B1.3).</summary>
    [HttpPost("provocar")]
    [ValidateAntiForgeryToken]
    public IActionResult Provoke() =>
        throw new InvalidOperationException(ProvokedMessage) { Data = { [ErrorLogEntry.BlockDataKey] = "B1.3" } };

    /// <summary>Carga errores para el visor o la página de bloque sin romper la página si la BD falla.</summary>
    public static async Task<(IReadOnlyList<DevErrorRowViewModel> Rows, string? Error)> LoadAsync(
        ILogRepository repository, ErrorLogFilter filter, RegionalSettings regional, CancellationToken ct)
    {
        try
        {
            var result = await repository.GetLatestErrorsAsync(filter, ct);
            if (result.IsFailure)
            {
                return ([], result.Detail ?? result.Message);
            }

            return (result.Value.Select(e => new DevErrorRowViewModel(
                e.Id,
                regional.ToLocal(e.OccurredAt).ToString("dd/MM/yyyy HH:mm:ss"),
                e.Level, e.Source, e.Message, e.Path, e.RequestId, e.Block)).ToList(), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ([], $"No se pudieron leer los errores de la BD: {ex.Message}");
        }
    }

    private string Local(DateTime utc) => regional.Value.ToLocal(utc).ToString("dd/MM/yyyy HH:mm:ss");
}
