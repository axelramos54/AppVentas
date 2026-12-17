using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers;

/// <summary>
/// Ticket del cliente (F3/B3.3): /pedido/{código}?t={token}. Sin el token correcto, 404 (no se distingue de un código inexistente).
/// La página no se guarda en caché, no se indexa y no envía su dirección a otros sitios (Referrer-Policy: no-referrer).
/// Al abrirlo se recuerda en este navegador (4A).
/// B3.6: «Tus entregables» — descarga con enlace firmado de 5 minutos (2A) y claves que se muestran a petición (4A), con registro y límite por IP.
/// </summary>
[Route("pedido")]
public sealed class TicketController(
    IOrderService orders, ISiteSettingsService settings, RecentTickets recent, IAnalyticsTracker analytics, ICustomerDeliveryService deliveries) : Controller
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
        var snapshot = await settings.GetAsync(ct);
        return View(new TicketViewModel(detail, t!, PaymentInfo.From(snapshot), url, TempData["av-ticket-new"] is true)
        {
            Deliveries = deliveries.Build(detail, snapshot.OptionalText(SiteSettingKeys.SupportWhatsApp)),
            DeliveryMessage = TempData["av-delivery-error"] as string,
        });
    }

    /* ===== Entregables (B3.6) ===== */

    /// <summary>«Descargar»: el token viaja en el formulario (no en la dirección) y se responde con un enlace firmado de 5 minutos.</summary>
    [HttpPost("{codigo}/entregas/{id:int}/descargar")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.DeliveryRateLimitPolicy)]
    public async Task<IActionResult> Download(string codigo, int id, [FromForm(Name = TicketLinks.TokenParam)] string? t, CancellationToken ct)
    {
        NoStore();
        var signed = await deliveries.CreateDownloadAsync(codigo, t, id, ct);
        if (signed.IsSuccess) return Redirect($"/pedido/descarga/{signed.Value}");
        if (signed.Code == BusinessErrorCode.None) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (await orders.GetForCustomerAsync(codigo, t, ct) is not { IsSuccess: true, Value: { } detail }) return NotFound();
        TempData["av-delivery-error"] = signed.Message;
        return Redirect(TicketLinks.Url(detail.Order.Code, t!) + "#entregables");
    }

    /// <summary>Descarga con el enlace firmado: siempre como archivo adjunto, sin interpretar y sin guardarse en caché.</summary>
    [HttpGet("descarga/{firma}")]
    [EnableRateLimiting(SalesServiceCollectionExtensions.DeliveryRateLimitPolicy)]
    public async Task<IActionResult> DownloadFile(string firma, CancellationToken ct)
    {
        NoStore();
        var download = await deliveries.OpenDownloadAsync(firma, ct);
        if (download.IsSuccess)
        {
            Response.Headers.XContentTypeOptions = "nosniff";
            Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
            return PhysicalFile(download.Value.PhysicalPath, "application/octet-stream", download.Value.FileName);
        }
        if (download.Code == BusinessErrorCode.None) return StatusCode(StatusCodes.Status503ServiceUnavailable);
        ViewData["Title"] = "Descarga no disponible";
        ViewData["HideAside"] = true;
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("DownloadUnavailable", download.Message);
    }

    /// <summary>«Mostrar» una clave: JSON con el valor; queda registrado que el cliente la vio (nunca el valor).</summary>
    [HttpPost("{codigo}/entregas/{id:int}/clave")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SalesServiceCollectionExtensions.DeliveryRateLimitPolicy)]
    public async Task<IActionResult> ShowKey(string codigo, int id, [FromForm(Name = TicketLinks.TokenParam)] string? t, CancellationToken ct)
    {
        NoStore();
        var shown = await deliveries.ShowKeyAsync(codigo, t, id, ct);
        if (shown.IsSuccess) return Json(new { value = shown.Value });
        return StatusCode(shown.Code switch
        {
            BusinessErrorCode.NotFound or BusinessErrorCode.InvalidTransition => StatusCodes.Status404NotFound,
            BusinessErrorCode.InvalidData => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status503ServiceUnavailable,
        }, new { message = shown.Message ?? CustomerDeliveryService.NotAvailable });
    }

    private void NoStore()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
}
