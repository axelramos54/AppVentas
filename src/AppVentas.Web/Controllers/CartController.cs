using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers;

/// <summary>
/// /carrito (F3/B3.2, decisión 2A): resumen, total en MXN y «Agendar pedido» (B3.3). Quitar funciona también sin JavaScript.
/// </summary>
[Route("carrito")]
public sealed class CartController(ICartService carts, CartIdentity identity, IAnalyticsTracker analytics) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var cart = await carts.GetAsync(identity.Current(HttpContext), ct);
        if (cart.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);

        await analytics.TrackAsync(AnalyticsEventTypes.PageView, new { page = "cart", lines = cart.Value.Count }, ct: ct);
        Response.Headers.CacheControl = "no-store";
        ViewData["Title"] = "Carrito";
        ViewData["HideAside"] = true;
        return View(cart.Value);
    }

    [HttpPost("quitar/{id:int}")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.CartRateLimitPolicy)]
    public async Task<IActionResult> Remove(int id, CancellationToken ct)
    {
        if (identity.Current(HttpContext) is { } owner)
        {
            var removed = await carts.RemoveAsync(owner, id, ct);
            TempData["av-toast"] = removed.IsSuccess ? removed.Value.Message : $"bi-exclamation-circle|{removed.Message}";
        }

        return RedirectToAction(nameof(Index));
    }
}
