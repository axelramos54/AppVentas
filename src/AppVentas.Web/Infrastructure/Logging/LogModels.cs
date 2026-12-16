using System.Security.Claims;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>Nivel de un error guardado en logs.ErrorLogs. F1/B1.3.</summary>
public enum ErrorLevel
{
    Warning,
    Error,
    Critical,
}

/// <summary>
/// Error por registrar. Path, RequestId y UserId se completan con la petición en curso si vienen vacíos.
/// </summary>
public sealed record ErrorLogEntry
{
    public ErrorLevel Level { get; init; } = ErrorLevel.Error;
    public required string Source { get; init; }
    public required string Message { get; init; }
    public string? StackTrace { get; init; }
    public string? Path { get; init; }
    public int? UserId { get; init; }
    public string? RequestId { get; init; }

    /// <summary>Bloque relacionado (p. ej. "B2.4"), para la página del bloque en /dev.</summary>
    public string? Block { get; init; }

    /// <summary>Crea la entrada a partir de una excepción (mensaje y stack trace de toda la cadena interna).</summary>
    public static ErrorLogEntry FromException(Exception exception, string? source = null, string? block = null,
        ErrorLevel level = ErrorLevel.Error) => new()
    {
        Level = level,
        Source = source ?? exception.TargetSite?.DeclaringType?.FullName ?? exception.GetType().FullName ?? "Desconocido",
        Message = $"{exception.GetType().Name}: {exception.Message}",
        StackTrace = exception.ToString(),
        Block = block ?? BlockOf(exception),
    };

    /// <summary>Clave en <see cref="Exception.Data"/> para indicar el bloque de una excepción no controlada.</summary>
    public const string BlockDataKey = "AppVentas.Block";

    public static string? BlockOf(Exception exception) => exception.Data[BlockDataKey] as string;
}

/// <summary>Dónde quedó guardado un registro.</summary>
public enum LogStorage
{
    /// <summary>En la BD (Id disponible).</summary>
    Database,

    /// <summary>En el archivo alternativo (la BD falló).</summary>
    File,

    /// <summary>No se pudo guardar (solo quedó en el log del framework).</summary>
    None,
}

/// <summary>Resultado de registrar algo. Nunca representa una excepción: los loggers no lanzan.</summary>
public sealed record LogWriteResult(LogStorage Storage, long? Id, string? Error = null)
{
    public bool Saved => Storage != LogStorage.None;

    public static LogWriteResult InDatabase(long id) => new(LogStorage.Database, id);
}

/// <summary>Canal por el que llegó un evento de analítica.</summary>
public enum AnalyticsChannel
{
    Web,
    Telegram,
    WhatsApp,
}

/// <summary>Tipos de evento de analítica conocidos (05_instrucciones B1.3). Se pueden agregar más.</summary>
public static class AnalyticsEventTypes
{
    public const string PageView = "PageView";
    public const string Search = "Search";
    public const string SearchNoResults = "SearchNoResults";
    public const string ActionClick = "ActionClick";
    public const string ItemView = "ItemView";
    public const string AddToCart = "AddToCart";
    public const string OrderCreated = "OrderCreated";
    public const string ShelfItemClick = "ShelfItemClick";   // B2.2 · clic en una tarjeta de un estante del Inicio
    public const string ShelfViewAll = "ShelfViewAll";       // B2.2 · clic en «Ver todo» de un estante
    public const string CategoryClick = "CategoryClick";     // B2.3 · clic en una tarjeta de categoría de /servicios
    public const string BundleStart = "BundleStart";         // B2.6 · se abrió el modo armado de un paquete
    public const string BundleItemAdd = "BundleItemAdd";     // B2.6 · elemento agregado al paquete
    public const string BundleItemRemove = "BundleItemRemove"; // B2.6 · elemento quitado del paquete
    public const string BundleComplete = "BundleComplete";   // B2.6 · paquete completo y cotizado («Agregar paquete al carrito»)
}

/// <summary>Prefijo de los datos de prueba de los checks (05_instrucciones §1.10).</summary>
public static class DevData
{
    public const string Prefix = "__dev__";
}

/// <summary>Datos de la petición en curso que acompañan a los logs.</summary>
public static class RequestContext
{
    /// <summary>Id del usuario autenticado (claim NameIdentifier numérico). Null hasta B1.5 o si es invitado.</summary>
    public static int? UserIdOf(HttpContext? context)
    {
        var value = context?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : null;
    }

    /// <summary>Identificador de la petición: el mismo que ve el usuario en la página 500 y en X-Request-Id.</summary>
    public static string? RequestIdOf(HttpContext? context) => context?.TraceIdentifier;
}
