using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.ViewModels;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>
/// /servicios (F2/B2.3) y sus direcciones hijas. La categoría (B2.4) y el detalle (B2.5) muestran
/// «En construcción» mientras tanto; una categoría inexistente o inactiva responde 404 (decisión B2.3 6A).
/// </summary>
[Route("servicios")]
public sealed class ServicesController(ICatalogService catalog, IAnalyticsTracker analytics) : Controller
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
        var category = await FindCategoryAsync(categoria, ct);
        if (category.Result is { } fail) return fail;
        return Soon(category.Name!, $"Pronto podrás explorar {category.Name} con buscador y filtros.", "B2.4");
    }

    [HttpGet("{categoria}/{elemento}")]
    public async Task<IActionResult> Item(string categoria, string elemento, CancellationToken ct)
    {
        if (!Slug.IsValid(elemento)) return NotFound();
        var category = await FindCategoryAsync(categoria, ct);
        if (category.Result is { } fail) return fail;
        return Soon("Detalle", "Pronto podrás ver aquí el detalle de este servicio.", "B2.5");
    }

    /// <summary>Categoría activa por slug; 404 si no existe, 503 si el catálogo no responde.</summary>
    private async Task<(string? Name, IActionResult? Result)> FindCategoryAsync(string slug, CancellationToken ct)
    {
        if (!Slug.IsValid(slug)) return (null, NotFound());
        var found = await catalog.GetCategoryAsync(slug, ct);
        if (found.IsFailure) return (null, StatusCode(StatusCodes.Status503ServiceUnavailable));
        return found.Value is { } view ? (view.Category.Name, null) : (null, NotFound());
    }

    private ViewResult Soon(string title, string message, string block)
    {
        ViewData["Title"] = title;
        ViewData["HideAside"] = true;
        Response.Headers["X-Robots-Tag"] = "noindex";
        return View("UnderConstruction", new UnderConstructionViewModel(title, message, block));
    }
}
