using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Controllers;

/// <summary>
/// Páginas de error amigables: /error/404, /error/500, etc. Las usan UseExceptionHandler y
/// UseStatusCodePagesWithReExecute (con cualquier método HTTP). F1/B1.3.
/// </summary>
[Route("error/{code:int}")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class ErrorController : Controller
{
    public IActionResult Index(int code)
    {
        var reExecuted = HttpContext.Features.Get<IStatusCodeReExecuteFeature>() is not null
            || HttpContext.Features.Get<IExceptionHandlerPathFeature>() is not null;

        if (code is < 400 or > 599)
        {
            code = StatusCodes.Status404NotFound;
        }

        if (!reExecuted)
        {
            // Acceso directo a /error/{código}: responde con ese código, sin registrar nada.
            Response.StatusCode = code;
        }

        return View("Error", ErrorViewModel.For(code, RequestContext.RequestIdOf(HttpContext)));
    }
}
