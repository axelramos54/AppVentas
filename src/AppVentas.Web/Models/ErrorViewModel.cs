namespace AppVentas.Web.Models;

/// <summary>Página de error amigable (Views/Shared/Error.cshtml). F1/B1.3.</summary>
public sealed record ErrorViewModel(int StatusCode, string Title, string Message, string? RequestId)
{
    /// <summary>El código de referencia solo se muestra en errores del servidor (5xx).</summary>
    public bool ShowRequestId => StatusCode >= 500 && !string.IsNullOrEmpty(RequestId);

    public static ErrorViewModel For(int statusCode, string? requestId) => statusCode switch
    {
        404 => new(404, "No encontramos esta página",
            "Puede que el enlace esté mal escrito o que la página ya no exista.", requestId),
        403 => new(403, "No tienes acceso a esta página",
            "Si crees que es un error, inicia sesión con otra cuenta o contáctanos.", requestId),
        429 => new(429, "Demasiados intentos",
            "Espera un minuto antes de volver a intentarlo.", requestId),
        400 => new(400, "No pudimos procesar la solicitud",
            "Los datos enviados no son válidos o la página caducó. Recarga e intenta de nuevo.", requestId),
        >= 500 => new(statusCode, "Algo salió mal",
            "Tuvimos un problema al procesar tu solicitud. Ya quedó registrado; intenta de nuevo en un momento.", requestId),
        _ => new(statusCode, "No pudimos completar la solicitud",
            "Intenta de nuevo o vuelve al inicio.", requestId),
    };
}
