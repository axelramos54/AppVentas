using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>
/// Ticket del cliente (F3/B3.3): /pedido/{código}?t={token}. Sin el token correcto, 404 (no se distingue de un código inexistente).
/// La página no se guarda en caché, no se indexa y no envía su dirección a otros sitios (Referrer-Policy: no-referrer).
/// Al abrirlo se recuerda en este navegador (4A).
/// </summary>
[Route("pedido")]
public sealed class TicketController(IOrderService orders, ISiteSettingsService settings, RecentTickets recent, IAnalyticsTracker analytics) : Controller
{
    [HttpGet("{codigo}")]
    public async Task<IActionResult> Index(string codigo, [FromQuery(Name = TicketLinks.TokenParam)] string? t, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

        var found = await orders.GetForCustomerAsync(codigo, t, ct);
        if (found.IsFailure) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (found.Value is not { } detail) return NotFound();

        recent.Remember(HttpContext, detail.Order.Code, t!);
        await analytics.TrackAsync(AnalyticsEventTypes.PageView, new { page = "ticket", status = detail.Order.Status }, ct: ct); // sin código ni token
        var url = $"{Request.Scheme}://{Request.Host}{Request.PathBase}{TicketLinks.Url(detail.Order.Code, t!)}";
        ViewData["Title"] = $"Pedido {detail.Order.Code}";
        ViewData["HideAside"] = true;
        return View(new TicketViewModel(detail, t!, PaymentInfo.From(await settings.GetAsync(ct)), url, TempData["av-ticket-new"] is true));
    }
}
