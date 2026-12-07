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
}
