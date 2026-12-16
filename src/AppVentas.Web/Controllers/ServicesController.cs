using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>
/// /servicios/** provisional (F2/B2.2, decisión 4A): las direcciones definitivas ya existen y muestran
/// «En construcción» hasta B2.3 (Servicios), B2.4 (categoría) y B2.5 (detalle).
/// </summary>
[Route("servicios")]
public sealed class ServicesController : Controller
{
    [HttpGet("")]
    public IActionResult Index() =>
        Soon("Servicios", "Pronto podrás ver aquí todas las categorías.", "B2.3");

    [HttpGet("{categoria}")]
    public IActionResult Category(string categoria) =>
        Slug.IsValid(categoria) ? Soon("Categoría", "Pronto podrás explorar esta categoría con buscador y filtros.", "B2.4") : NotFound();

    [HttpGet("{categoria}/{elemento}")]
    public IActionResult Item(string categoria, string elemento) =>
        Slug.IsValid(categoria) && Slug.IsValid(elemento)
            ? Soon("Detalle", "Pronto podrás ver aquí el detalle de este servicio.", "B2.5")
            : NotFound();

    private ViewResult Soon(string title, string message, string block)
    {
        ViewData["Title"] = title;
        ViewData["HideAside"] = true;
        Response.Headers["X-Robots-Tag"] = "noindex";
        return View("UnderConstruction", new UnderConstructionViewModel(title, message, block));
    }
}
