namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>
/// Prueba rápida de una función de un bloque. El hub /dev (B1.2) descubre todas las implementaciones.
/// Ver 05_instrucciones §1.10.
/// </summary>
public interface IDevCheck
{
    /// <summary>Bloque al que pertenece, p. ej. "B1.1".</summary>
    string Block { get; }

    /// <summary>Nombre corto en español.</summary>
    string Name { get; }

    string Description { get; }

    Task<DevCheckResult> RunAsync(CancellationToken ct);
}

public enum DevCheckStatus
{
    Ok,
    Warning,
    Fail,
}

/// <summary>Resultado de un check: estado, mensaje, duración y detalle opcional.</summary>
public sealed record DevCheckResult(
    DevCheckStatus Status,
    string Message,
    TimeSpan Duration,
    string? Details = null)
{
    public static DevCheckResult Ok(string message, TimeSpan duration, string? details = null) =>
        new(DevCheckStatus.Ok, message, duration, details);

    public static DevCheckResult Warning(string message, TimeSpan duration, string? details = null) =>
        new(DevCheckStatus.Warning, message, duration, details);

    public static DevCheckResult Fail(string message, TimeSpan duration, string? details = null) =>
        new(DevCheckStatus.Fail, message, duration, details);
}
