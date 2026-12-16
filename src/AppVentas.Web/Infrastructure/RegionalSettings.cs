namespace AppVentas.Web.Infrastructure;

/// <summary>Configuración regional (sección "Regional"). Fechas en UTC; se convierten solo al mostrar.</summary>
public sealed class RegionalSettings
{
    public const string SectionName = "Regional";

    public string Culture { get; set; } = "es-MX";
    public string TimeZone { get; set; } = "America/Mexico_City";
    public string Currency { get; set; } = "MXN";

    private TimeZoneInfo? _zone;

    public TimeZoneInfo Zone => _zone ??= TimeZoneInfo.FindSystemTimeZoneById(TimeZone);

    /// <summary>Convierte una fecha UTC a la hora local del negocio.</summary>
    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    /// <summary>Convierte una hora local del negocio (p. ej., de un campo datetime-local) a UTC. F2/B2.7.</summary>
    public DateTime ToUtc(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (Zone.IsInvalidTime(unspecified)) unspecified = unspecified.AddHours(1); // hora que no existe por cambio de horario
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, Zone);
    }
}
