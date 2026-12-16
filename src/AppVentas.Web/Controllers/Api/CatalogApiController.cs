using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers.Api;

/// <summary>
/// Fragmentos HTML de la página de categoría (F2/B2.4, decisión 1A): la misma tarjeta que el servidor ya pinta.
/// Totales en cabeceras X-Av-Total, X-Av-Page y X-Av-Has-More. 404 si la categoría no existe; 503 si el catálogo falla.
/// </summary>
[Route("api/catalogo/{categoria}")]
public sealed class CatalogApiController(ICategoryPageService categories, ICatalogService catalog) : Controller
{
    /// <summary>GET …/elementos?{estado}&amp;pagina=n[&amp;paginas=m]. Con «paginas» (restaurar) no se registra la búsqueda.</summary>
    [HttpGet("elementos")]
    public async Task<IActionResult> Items(string categoria, [FromQuery(Name = CatalogState.PageParam)] int pagina = 1,
        [FromQuery(Name = CatalogState.PagesParam)] int? paginas = null, CancellationToken ct = default)
    {
        if (pagina < 1 || paginas is < 1) return BadRequest();
        var (lookup, view) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return Failure(lookup);

        var state = CatalogState.Parse(Request.Query, view!.Actions);
        var pages = await categories.GetPagesAsync(view, state, pagina, paginas ?? 1, ct);
        if (pages.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (pagina == 1 && paginas is null) await categories.TrackSearchAsync(view, state, pages.Value.TotalCount, ct);

        Response.Headers["X-Av-Total"] = pages.Value.TotalCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Av-Page"] = pages.Value.LastPage.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Av-Has-More"] = pages.Value.HasMore ? "1" : "0";
        Response.Headers.CacheControl = "no-store";
        return PartialView("_ItemGridItems", new ItemGridFragment(view.Category.Slug, pages.Value.Items));
    }

    /// <summary>GET …/recomendados: N destacados al azar según «Recomiéndame algo» (decisión 5A).</summary>
    [HttpGet("recomendados")]
    public async Task<IActionResult> Recommended(string categoria, CancellationToken ct)
    {
        var (lookup, view) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return Failure(lookup);
        var action = view!.Actions.FirstOrDefault(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Recommend);
        if (action is null) return NotFound();

        ActionConfig.TryParse(action.Config, out var config);
        var items = await catalog.GetRecommendedAsync(view.Category.Id, config.Count ?? ToolbarAction.DefaultRecommendCount, ct);
        if (items.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        Response.Headers.CacheControl = "no-store";
        return PartialView("_ItemGridItems", new ItemGridFragment(view.Category.Slug, items.Value));
    }

    /// <summary>GET …/detalle/{elemento}: contenido de la hoja de detalle (B2.5 2A). Registra ItemView (7A).</summary>
    [HttpGet("detalle/{elemento}")]
    public async Task<IActionResult> Detail(string categoria, string elemento, CancellationToken ct)
    {
        var (lookup, view) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return Failure(lookup);
        var (detailLookup, detail) = await categories.GetDetailAsync(view!, elemento, ct);
        if (detailLookup != CategoryLookup.Found) return Failure(detailLookup);
        if (detail is null) return NotFound();

        await categories.TrackItemViewAsync(detail, CategoryPageService.SourceSheet, ct);
        Response.Headers.CacheControl = "no-store";
        return PartialView("_ItemDetail", detail);
    }

    private IActionResult Failure(CategoryLookup lookup) =>
        lookup == CategoryLookup.NotFound ? NotFound() : StatusCode(StatusCodes.Status503ServiceUnavailable);
}
