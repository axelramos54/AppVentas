using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers;

/// <summary>
/// /carrito (F3/B3.2, decisión 2A): resumen, total en MXN y «Agendar pedido». Quitar funciona también sin JavaScript.
/// /carrito/agendar (B3.3, 1A): datos del cliente y creación del pedido; lleva al ticket.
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

    [HttpGet("agendar")]
    public async Task<IActionResult> Checkout(CancellationToken ct)
    {
        var cart = await carts.GetAsync(identity.Current(HttpContext), ct);
        if (cart.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (!cart.Value.CanCheckout) return RedirectToAction(nameof(Index));

        var form = new CheckoutFormModel { ExpectedTotal = cart.Value.Total, RequestId = Guid.NewGuid(), Phone = AccountPhone() };
        return CheckoutView(new CheckoutViewModel(cart.Value, form));
    }

    [HttpPost("agendar")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.CheckoutRateLimitPolicy)]
    public async Task<IActionResult> Checkout(CheckoutFormModel form, [FromServices] ICheckoutService checkout,
        [FromServices] RecentTickets recent, CancellationToken ct)
    {
        var owner = identity.Current(HttpContext);
        if (!string.IsNullOrEmpty(form.Website)) return RedirectToAction(nameof(Index)); // campo trampa: un bot

        ModelState.Clear();
        if (string.IsNullOrWhiteSpace(form.CustomerName)) ModelState.AddModelError(nameof(form.CustomerName), "Escribe tu nombre.");
        else if (form.CustomerName.Trim().Length > 120) ModelState.AddModelError(nameof(form.CustomerName), "Hasta 120 caracteres.");
        if (!PhoneNumber.TryNormalize(form.Phone, out _)) ModelState.AddModelError(nameof(form.Phone), "Escribe un teléfono de 10 dígitos.");
        if (!string.IsNullOrWhiteSpace(form.Email) && (form.Email.Trim() is var e && (e.Length > 256 || e.IndexOf('@') is <= 0 || e.EndsWith('@'))))
            ModelState.AddModelError(nameof(form.Email), "El correo no es válido.");
        if (form.Notes is { Length: > 500 }) ModelState.AddModelError(nameof(form.Notes), "Hasta 500 caracteres.");

        if (!ModelState.IsValid) return await RedisplayAsync(owner, form, null, null, ct);

        var placed = await checkout.PlaceAsync(owner, form.ToForm(), AuthClaims.UserIdOf(User), HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        if (placed.IsFailure) return await RedisplayAsync(owner, form, placed.Message, null, ct);
        if (placed.Value.PriceChanged) return await RedisplayAsync(owner, form, null, placed.Value.NewTotal, ct);

        var order = placed.Value.Order!;
        recent.Remember(HttpContext, order.Code, order.AccessToken);
        TempData["av-ticket-new"] = true;
        return Redirect(TicketLinks.Url(order.Code, order.AccessToken));
    }

    private async Task<IActionResult> RedisplayAsync(CartOwner? owner, CheckoutFormModel form, string? error, decimal? newTotal, CancellationToken ct)
    {
        var cart = await carts.GetAsync(owner, ct);
        if (cart.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (cart.Value.IsEmpty) return RedirectToAction(nameof(Index));
        if (newTotal is { } total) form.ExpectedTotal = total; // 3A: confirmar con el total nuevo
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return CheckoutView(new CheckoutViewModel(cart.Value, form, error, newTotal));
    }

    private ViewResult CheckoutView(CheckoutViewModel model)
    {
        Response.Headers.CacheControl = "no-store";
        ViewData["Title"] = "Agendar pedido";
        ViewData["HideAside"] = true;
        return View("Checkout", model);
    }

    /// <summary>Con sesión, el teléfono de la cuenta (10 dígitos de México) para no volver a escribirlo.</summary>
    private string? AccountPhone() =>
        User.Identity?.IsAuthenticated == true && User.Identity.Name is { } phone && phone.StartsWith("+52", StringComparison.Ordinal) && phone.Length == 13
            ? phone[3..]
            : null;
}
