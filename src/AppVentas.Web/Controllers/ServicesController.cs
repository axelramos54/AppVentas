using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.ViewModels;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>
/// /servicios (F2/B2.3), /servicios/{categoria} (F2/B2.4) y el detalle (B2.5, «En construcción» mientras tanto).
/// Una categoría inexistente o inactiva responde 404; si el catálogo no responde, 503.
/// </summary>
[Route("servicios")]
public sealed class ServicesController(ICategoryPageService categories, IAnalyticsTracker analytics) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index([FromServices] IServicesPageService page, CancellationToken ct)
    {
        var model = await page.BuildAsync(ct);
        await analytics.TrackAsync(AnalyticsEventTypes.PageView, new { page = "services" }, ct: ct); // nunca lanza
        ViewData["Title"] = model.Title;
        return View(model);
    }

    [HttpGet("{categoria}")]
    public async Task<IActionResult> Category(string categoria, CancellationToken ct)
    {
        var (lookup, view) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return LookupFailure(lookup);

        var model = await categories.BuildAsync(view!, Request.Query, ct);
        if (model.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);

        await analytics.TrackAsync(AnalyticsEventTypes.PageView, new { page = "category", category = view!.Category.Slug }, ct: ct);
        await categories.TrackSearchAsync(view, model.Value.State, model.Value.TotalCount, ct);
        ViewData["Title"] = view.Category.Name;
        ViewData["HideAside"] = true; // decisión B2.4 7A
        return View(model.Value);
    }

    [HttpGet("{categoria}/{elemento}")]
    public async Task<IActionResult> Item(string categoria, string elemento, CancellationToken ct)
    {
        if (!Slug.IsValid(elemento)) return NotFound();
        var (lookup, _) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return LookupFailure(lookup);

        ViewData["Title"] = "Detalle";
        ViewData["HideAside"] = true;
        Response.Headers["X-Robots-Tag"] = "noindex";
        return View("UnderConstruction", new UnderConstructionViewModel("Detalle", "Pronto podrás ver aquí el detalle de este servicio.", "B2.5"));
    }

    private IActionResult LookupFailure(CategoryLookup lookup) =>
        lookup == CategoryLookup.NotFound ? NotFound() : StatusCode(StatusCodes.Status503ServiceUnavailable);
}
