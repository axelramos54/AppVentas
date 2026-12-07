using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Configuración del hub /dev (sección "Dev").</summary>
public sealed class DevOptions
{
    public const string SectionName = "Dev";

    /// <summary>
    /// Permite /dev fuera de Development. Se usa a partir de B1.5, junto con el permiso Dev.Access (A-004).
    /// Mientras tanto /dev solo responde en Development.
    /// </summary>
    public bool EnabledInProduction { get; set; }
}

/// <summary>
/// Restringe /dev: fuera de Development responde 404, como si no existiera (A-004, hasta B1.5).
/// </summary>
public sealed class DevAccessFilter(IWebHostEnvironment environment) : IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!environment.IsDevelopment())
        {
            context.Result = new NotFoundResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
