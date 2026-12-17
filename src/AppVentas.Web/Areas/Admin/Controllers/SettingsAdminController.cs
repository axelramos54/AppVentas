using AppVentas.Web.Infrastructure.Admin;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Configuración del sitio (F4/B4.1, decisión 1A): datos para transferir, aviso de privacidad y WhatsApp de soporte.
/// Exige Settings.Manage. B5.3 suma los demás grupos (Inicio, aside, Servicios) y las herramientas.
/// </summary>
[Route("admin/configuracion")]
[HasPermission(Permissions.Settings.Manage)]
public sealed class SettingsAdminController(ISettingsEditor editor) : AdminControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        SetActiveMenu("configuracion");
        var groups = await editor.GetEditableAsync(ct);
        return View(AdminSettingsViewModel.From(groups, values: null, errors: null, unavailable: groups.Count == 0));
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([FromForm(Name = "s")] Dictionary<string, string?>? values, CancellationToken ct)
    {
        SetActiveMenu("configuracion");
        values ??= [];
        var result = await editor.SaveAsync(values, AuthClaims.UserIdOf(User), ct);
        if (result.Succeeded)
        {
            TempData["av-toast"] = result.Saved.Count switch
            {
                0 => "No había cambios por guardar",
                1 => $"Guardado: {result.Saved[0].Label}",
                var n => $"Guardados {n} ajustes",
            };
            return Redirect("/admin/configuracion");
        }

        if (result.Failed)
        {
            ModelState.AddModelError(string.Empty, result.Saved.Count == 0
                ? "No pudimos guardar los cambios. Intenta de nuevo en un rato."
                : $"Se guardaron {result.Saved.Count} ajustes, pero los demás no. Revisa e intenta de nuevo.");
        }

        var groups = await editor.GetEditableAsync(ct);
        return View(nameof(Index), AdminSettingsViewModel.From(groups, values, result.Errors, unavailable: groups.Count == 0));
    }
}
