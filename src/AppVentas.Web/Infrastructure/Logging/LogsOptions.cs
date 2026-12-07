namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>Configuración de los logs (sección "Logs"). F1/B1.3.</summary>
public sealed class LogsOptions
{
    public const string SectionName = "Logs";

    /// <summary>Subcarpeta de Storage:RootPath para el archivo alternativo de errores (decisión 1A).</summary>
    public string FallbackFolder { get; set; } = "logs";

    /// <summary>Tamaño máximo del archivo de cada día; al llegar, se dejan de escribir errores ese día.</summary>
    public int MaxFallbackFileSizeMb { get; set; } = 5;

    /// <summary>Días que se conservan los archivos alternativos (se borran los más viejos al cambiar de día).</summary>
    public int FallbackRetentionDays { get; set; } = 14;

    /// <summary>Longitud máxima del stack trace guardado.</summary>
    public int MaxStackTraceLength { get; set; } = 16_000;
}
