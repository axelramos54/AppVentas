using AppVentas.Web.Infrastructure.Design;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.ViewComponents;

/// <summary>
/// Aside del sitio público (F1/B1.4). Por ahora lee SiteOptions; en B2.2 leerá la configuración en BD
/// y en B2.6 la promoción vigente. Sin promoción, la tarjeta no se muestra.
/// </summary>
public sealed class AsideViewComponent(IOptions<SiteOptions> site) : ViewComponent
{
    public IViewComponentResult Invoke()
    {
        var hours = string.IsNullOrWhiteSpace(site.Value.SupportHours) ? null : site.Value.SupportHours.Trim();
        return View(new AsideViewModel(hours, Promotion: null));
    }
}
