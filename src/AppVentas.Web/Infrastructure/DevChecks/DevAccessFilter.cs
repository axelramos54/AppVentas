using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Configuración del hub /dev (sección "Dev").</summary>
public sealed class DevOptions
{
    public const string SectionName = "Dev";

    /// <summary>
    /// Permite /dev fuera de Development (B1.5, decisión 1A). Aun así exige sesión con el permiso Dev.Access.
    /// </summary>
    public bool EnabledInProduction { get; set; }
}

/// <summary>
/// Primera barrera de /dev: fuera de Development, y sin Dev:EnabledInProduction, responde 404 como si no existiera.
/// Corre antes que [HasPermission] (Order = int.MinValue en los controladores) para no revelar la ruta con un
/// redireccionamiento al inicio de sesión. La segunda barrera es el permiso Dev.Access (A-004, B1.5).
/// </summary>
public sealed class DevAccessFilter(IWebHostEnvironment environment, IOptions<DevOptions> options) : IAuthorizationFilter
{
    public const int FilterOrder = int.MinValue;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!environment.IsDevelopment() && !options.Value.EnabledInProduction)
        {
            context.Result = new NotFoundResult();
        }
    }
}
