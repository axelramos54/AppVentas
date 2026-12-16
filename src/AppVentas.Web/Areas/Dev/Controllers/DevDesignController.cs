using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.DevChecks;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Dev.Controllers;

/// <summary>/dev/diseno: todos los componentes del sistema de diseño en ambos temas y la tabla de contrastes. F1/B1.4.</summary>
[Area("Dev")]
[Route("dev/diseno")]
[ServiceFilter(typeof(DevAccessFilter), Order = DevAccessFilter.FilterOrder)]
[HasPermission(Permissions.Dev.Access)] // B1.5 · A-004
public sealed class DevDesignController : Controller
{
    /// <summary>Contenido de ejemplo del aside (solo para esta página).</summary>
    public static AsideViewModel SampleAside { get; } = new(
        AsideViewModel.DefaultStepsTitle,
        AsideViewModel.DefaultSteps,
        "Lunes a sábado, de 10:00 a 20:00 (ejemplo)",
        new AsidePromotion("Paquete de bienvenida (ejemplo)", "15 % en tu primer pedido, válido hasta fin de mes.", "#"));

    [HttpGet("")]
    public IActionResult Index() => View(new DevDesignViewModel(DesignCatalog.OrderStatuses, DesignCatalog.ContrastPairs, SampleAside));

    /// <summary>
    /// Muestra de la página pública con su layout, servida bajo /dev/api (sin redirección a HTTPS en Development)
    /// para que el check «Layout y script de tema» la lea por HTTP. Mismo HTML que el Inicio.
    /// </summary>
    [HttpGet("~/dev/api/diseno/layout")]
    public async Task<IActionResult> LayoutProbe([FromServices] AppVentas.Web.Services.IHomePageService home, CancellationToken ct) =>
        View("~/Views/Home/Index.cshtml", await home.BuildAsync(ct)); // B2.2: el Inicio ahora necesita su modelo
}

public sealed record DevDesignViewModel(
    IReadOnlyList<OrderStatusStyle> Statuses,
    IReadOnlyList<ContrastPair> Contrasts,
    AsideViewModel Aside);

/// <summary>Un panel de la vitrina forzado a un tema (ids únicos por panel).</summary>
public sealed record DevThemePanelModel(string Theme, string Title, DevDesignViewModel Design)
{
    public string Id(string name) => $"{Theme}-{name}";
}
