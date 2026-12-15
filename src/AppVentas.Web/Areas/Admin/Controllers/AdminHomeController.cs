using AppVentas.Web.Infrastructure.Admin;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>Panel provisional de /admin (F1/B1.6): una tarjeta vacía por módulo que el usuario podrá usar.</summary>
[Route("admin")]
public sealed class AdminHomeController : AdminControllerBase
{
    [HttpGet("")]
    public IActionResult Index()
    {
        SetActiveMenu(AdminMenu.PanelKey);
        ViewData["Title"] = "Panel";
        return View(AdminMenu.PendingModulesFor(User));
    }
}
