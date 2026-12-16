using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.ViewModels;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers.Api;

/// <summary>
/// Fragmentos HTML de la página de categoría (F2/B2.4, decisión 1A): la misma tarjeta que el servidor ya pinta.
/// Totales en cabeceras X-Av-Total, X-Av-Page y X-Av-Has-More. 404 si la categoría no existe; 503 si el catálogo falla.
/// </summary>
[Route("api/catalogo/{categoria}")]
public sealed class CatalogApiController(ICategoryPageService categories, ICatalogService catalog, IAnalyticsTracker analytics) : Controller
{
    /// <summary>GET …/elementos?{estado}&amp;pagina=n[&amp;paginas=m]. Con «paginas» (restaurar) no se registra la búsqueda.</summary>
    [HttpGet("elementos")]
    public async Task<IActionResult> Items(string categoria, [FromQuery(Name = CatalogState.PageParam)] int pagina = 1,
        [FromQuery(Name = CatalogState.PagesParam)] int? paginas = null, CancellationToken ct = default)
    {
        if (pagina < 1 || paginas is < 1) return BadRequest();
        var (lookup, view) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return Failure(lookup);

        var category = view!;
        var (state, _) = await categories.ResolveStateAsync(category, Request.Query, ct);
        var pages = await categories.GetPagesAsync(category, state, pagina, paginas ?? 1, ct);
        if (pages.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (pagina == 1 && paginas is null) await categories.TrackSearchAsync(category, state, pages.Value.TotalCount, ct);

        Response.Headers["X-Av-Total"] = pages.Value.TotalCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Av-Page"] = pages.Value.LastPage.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Av-Has-More"] = pages.Value.HasMore ? "1" : "0";
        Response.Headers.CacheControl = "no-store";
        return PartialView("_ItemGridItems", new ItemGridFragment(category.Category.Slug, pages.Value.Items, state.Bundle is not null));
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

    /// <summary>
    /// GET …/paquetes/{paquete}/cotizar?elementos=a,b,c: valida la selección con catalog.usp_Bundles_Quote (N exactos, elegibles, con ahorro)
    /// y registra BundleComplete (B2.6). 200 {name, price, normalTotal, savings}; 400 {message}; 404 si el paquete no está vigente.
    /// </summary>
    [HttpGet("paquetes/{paquete}/cotizar")]
    public async Task<IActionResult> QuoteBundle(string categoria, string paquete, [FromQuery] string? elementos, CancellationToken ct)
    {
        var (lookup, view) = await categories.FindAsync(categoria, ct);
        if (lookup != CategoryLookup.Found) return Failure(lookup);
        if (!view!.Actions.Any(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Bundle)) return NotFound();

        var slugs = (elementos ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var quote = await catalog.QuoteBundleAsync(view.Category.Id, paquete, slugs, ct);
        Response.Headers.CacheControl = "no-store";
        if (quote.IsFailure)
        {
            return quote.Code switch
            {
                BusinessErrorCode.NotFound => NotFound(new { message = "Este paquete ya no está disponible." }),
                // El SP explica el motivo en Detail (p. ej., «Este paquete lleva exactamente 5 elementos.»).
                BusinessErrorCode.InvalidData => BadRequest(new { message = quote.Detail ?? quote.Message }),
                _ => StatusCode(StatusCodes.Status503ServiceUnavailable),
            };
        }

        var q = quote.Value;
        await analytics.TrackAsync(AnalyticsEventTypes.BundleComplete,
            new { category = view.Category.Slug, bundle = paquete, items = slugs.Length, savings = q.Savings }, ct: ct);
        return Ok(new { name = q.Name, itemCount = q.ItemCount, price = q.Price, normalTotal = q.NormalTotal, savings = q.Savings,
            priceText = ItemCard.Money(q.Price), savingsText = ItemCard.Money(q.Savings) });
    }

    private IActionResult Failure(CategoryLookup lookup) =>
        lookup == CategoryLookup.NotFound ? NotFound() : StatusCode(StatusCodes.Status503ServiceUnavailable);
}
