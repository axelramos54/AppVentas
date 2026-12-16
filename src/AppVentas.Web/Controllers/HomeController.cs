using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>Inicio (F2/B2.2). La acción Error de la plantilla se reemplazó por ErrorController en F1/B1.3.</summary>
public class HomeController(IHomePageService home, IAnalyticsTracker analytics) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await home.BuildAsync(ct);
        await analytics.TrackAsync(AnalyticsEventTypes.PageView, new { page = "home" }, ct: ct); // nunca lanza
        return View(model);
    }
}
