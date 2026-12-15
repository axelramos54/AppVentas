using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Dev.Controllers;

/// <summary>
/// /dev/api/checks?bloque={id}: ejecuta los checks y devuelve JSON (para consultarlos desde la terminal).
/// Sin "bloque" ejecuta todos. F1/B1.2.
/// </summary>
[Area("Dev")]
[Route("dev/api")]
[ApiController]
[ServiceFilter(typeof(DevAccessFilter), Order = DevAccessFilter.FilterOrder)]
[HasPermission(Permissions.Dev.Access)] // B1.5 · A-004
public sealed class DevApiController(IDevCheckRunner runner) : ControllerBase
{
    [HttpGet("checks")]
    public async Task<ActionResult<DevCheckReportDto>> GetChecks([FromQuery] string? bloque, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(bloque) && !DevCatalog.ContainsBlock(bloque))
        {
            return NotFound(new { message = $"El bloque '{bloque}' no existe." });
        }

        var runs = await runner.RunAsync(bloque, null, ct);
        return Ok(DevCheckReportDto.From(bloque, runs));
    }
}
