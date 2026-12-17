using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>/privacidad (F3/B3.3, 7A; A-009): texto configurable en /admin/configuracion (B4.1). El usuario lo revisa y lo aprueba.</summary>
[Route("privacidad")]
public sealed class PrivacyController(ISiteSettingsService settings) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var text = (await settings.GetAsync(ct)).OptionalText(SiteSettingKeys.PrivacyNotice) ?? "";
        ViewData["Title"] = "Aviso de privacidad";
        return View(new PrivacyViewModel(text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
    }
}
