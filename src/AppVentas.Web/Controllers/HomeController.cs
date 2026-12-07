using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // La acción Error de la plantilla se reemplazó por ErrorController (/error/{código}) en F1/B1.3.
}
