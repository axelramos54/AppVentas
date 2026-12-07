using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>
/// Manejador global de excepciones no controladas (en todos los entornos, decisión B1.3 2A):
/// registra el error con su RequestId y deja que UseExceptionHandler muestre la página 500 amigable.
/// Las rutas de API reciben JSON (ProblemDetails) con el mismo requestId. F1/B1.3.
/// </summary>
public sealed class AppExceptionHandler : IExceptionHandler
{
    public const string ErrorLogIdItemKey = "AppVentas.ErrorLogId";

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // El cliente cerró la conexión: no es un error de la app y no hay a quién responder.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        // El manejador es singleton (lo registra AddExceptionHandler); IErrorLogger es scoped: se toma de la petición.
        var errorLogger = context.RequestServices.GetRequiredService<IErrorLogger>();
        // UseExceptionHandler ya cambió Request.Path a /error/500: la ruta y el endpoint originales vienen en la feature.
        var feature = context.Features.Get<IExceptionHandlerPathFeature>();
        var source = (feature?.Endpoint ?? context.GetEndpoint())?.DisplayName;
        var entry = ErrorLogEntry.FromException(exception, source) with
        {
            Path = feature?.Path ?? $"{context.Request.PathBase}{context.Request.Path}",
        };
        var result = await errorLogger.LogAsync(entry, CancellationToken.None);
        context.Items[ErrorLogIdItemKey] = result.Id;

        if (!IsApiRequest(context.Request))
        {
            return false; // UseExceptionHandler vuelve a ejecutar /error/500.
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Ocurrió un error inesperado.",
            Detail = "El error quedó registrado. Comparte el requestId si necesitas ayuda.",
            Extensions = { ["requestId"] = RequestContext.RequestIdOf(context) },
        }, options: null, contentType: "application/problem+json", cancellationToken: CancellationToken.None);
        return true;
    }

    /// <summary>Rutas /api y /dev/api, o clientes que piden JSON y no HTML.</summary>
    public static bool IsApiRequest(HttpRequest request)
    {
        if (request.Path.StartsWithSegments("/api") || request.Path.StartsWithSegments("/dev/api"))
        {
            return true;
        }

        var accept = request.Headers.Accept.ToString();
        return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase)
            && !accept.Contains("text/html", StringComparison.OrdinalIgnoreCase);
    }
}
