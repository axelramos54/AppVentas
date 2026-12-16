using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers.Api;

/// <summary>
/// API del carrito (F3/B3.2) para el detalle, el armador de paquetes, el indicador y la página /carrito.
/// Las acciones que modifican exigen el token antifalsificación en la cabecera RequestVerificationToken y tienen límite por IP.
/// Respuesta: {message, changed, summary:{count, label, itemIds, bundledItemIds}}; error: {message} con 400, 404 o 409.
/// </summary>
[Route("api/carrito")]
public sealed class CartApiController(ICartService carts, CartIdentity identity, ICategoryPageService categories) : Controller
{
    public sealed record AddItemRequest(int ItemId);

    public sealed record AddBundleRequest(string? Category, string? Bundle, IReadOnlyList<string>? Items, int? Replace);

    [HttpGet("resumen")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var summary = await carts.GetSummaryAsync(identity.Current(HttpContext), ct);
        Response.Headers.CacheControl = "no-store";
        return summary.IsSuccess ? Ok(SummaryJson(summary.Value)) : StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    [HttpPost("elementos")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.CartRateLimitPolicy)]
    public async Task<IActionResult> AddItem([FromBody] AddItemRequest request, CancellationToken ct) =>
        Respond(await carts.AddItemAsync(identity.ForWrite(HttpContext), request.ItemId, ct));

    [HttpPost("paquetes")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.CartRateLimitPolicy)]
    public async Task<IActionResult> AddBundle([FromBody] AddBundleRequest request, CancellationToken ct)
    {
        if (request.Category is not { } slug || !Slug.IsValid(slug) || request.Bundle is null || request.Items is null)
            return BadRequest(new { message = "Selección no válida." });

        var (lookup, view) = await categories.FindAsync(slug, ct);
        if (lookup == CategoryLookup.Unavailable) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (lookup != CategoryLookup.Found || !view!.Actions.Any(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Bundle))
            return NotFound(new { message = "Este paquete ya no está disponible." });

        return Respond(await carts.AddBundleAsync(identity.ForWrite(HttpContext), view.Category.Id, view.Category.Slug,
            request.Bundle, request.Items, request.Replace, ct));
    }

    [HttpDelete("lineas/{id:int}")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.CartRateLimitPolicy)]
    public async Task<IActionResult> Remove(int id, CancellationToken ct)
    {
        if (identity.Current(HttpContext) is not { } owner) return NotFound(new { message = "Ese servicio ya no está en tu carrito." });
        return Respond(await carts.RemoveAsync(owner, id, ct));
    }

    public static object SummaryJson(CartSummary summary) =>
        new { count = summary.Count, label = summary.Label, itemIds = summary.ItemIds, bundledItemIds = summary.BundledItemIds };

    private IActionResult Respond(Result<CartActionResult> result)
    {
        Response.Headers.CacheControl = "no-store";
        if (result.IsSuccess)
            return Ok(new { message = result.Value.Message, changed = result.Value.Changed, summary = SummaryJson(result.Value.Summary) });

        var body = new { message = result.Message };
        return result.Code switch
        {
            BusinessErrorCode.NotFound => NotFound(body),
            BusinessErrorCode.Conflict => Conflict(body),
            _ => BadRequest(body),
        };
    }
}
