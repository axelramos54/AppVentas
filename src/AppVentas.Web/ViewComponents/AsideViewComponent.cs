using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Settings;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.ViewComponents;

/// <summary>
/// Aside del sitio público (F1/B1.4). Desde B2.2 lee dbo.SiteSettings (grupo Aside);
/// la promoción vigente llega en B2.6. Sin promoción, la tarjeta no se muestra.
/// </summary>
public sealed class AsideViewComponent(ISiteSettingsService settings) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View(AsideViewModel.From(await settings.GetAsync(HttpContext.RequestAborted)));
}
