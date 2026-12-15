using AppVentas.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Base de todos los controladores de /admin (F1/B1.6): exige sesión y Admin.Access.
/// Sin sesión → /admin/entrar; sin el permiso → 403. Cada módulo agrega su propio [HasPermission].
/// </summary>
[Area("Admin")]
[HasPermission(Permissions.Admin.Access)]
public abstract class AdminControllerBase : Controller
{
    /// <summary>Clave del elemento activo de la barra lateral (AdminMenuItem.Key).</summary>
    protected void SetActiveMenu(string key) => ViewData["AdminMenuKey"] = key;
}
