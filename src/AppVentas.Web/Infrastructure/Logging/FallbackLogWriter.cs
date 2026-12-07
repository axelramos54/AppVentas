using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>Línea del archivo alternativo de errores (JSON por línea).</summary>
public sealed record FallbackLogRecord
{
    public DateTime OccurredAt { get; init; }
    public string Level { get; init; } = "";
    public string Source { get; init; } = "";
    public string Message { get; init; } = "";
    public string? StackTrace { get; init; }
    public string? Path { get; init; }
    public int? UserId { get; init; }
    public string? RequestId { get; init; }
    public string? Block { get; init; }

    /// <summary>Por qué no se guardó en la BD.</summary>
    public string? DatabaseError { get; init; }
}

/// <summary>
/// Ruta alternativa de los errores cuando la BD falla (decisión B1.3 1A, sin paquetes):
/// una línea JSON por error en {Storage:RootPath}/{Logs:FallbackFolder}/errores-AAAA-MM-DD.log (fecha UTC).
/// Tiene tope por archivo y conserva N días. Nunca lanza excepciones.
/// </summary>
public sealed class FallbackLogWriter
{
    public const string FilePrefix = "errores-";
    public const string FileExtension = ".log";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly object _sync = new();
    private readonly LogsOptions _options;
    private readonly ILogger _logger;
    private DateOnly? _lastCleanup;

    public FallbackLogWriter(string folder, LogsOptions options, ILogger<FallbackLogWriter>? logger = null)
    {
        Folder = folder;
        _options = options;
        _logger = logger ?? NullLogger<FallbackLogWriter>.Instance;
    }

    /// <summary>Carpeta absoluta de los archivos.</summary>
    public string Folder { get; }

    public static string ResolveFolder(string contentRoot, IConfiguration configuration, LogsOptions options)
    {
        var storageRoot = configuration["Storage:RootPath"];
        if (string.IsNullOrWhiteSpace(storageRoot)) storageRoot = "almacen";
        return System.IO.Path.GetFullPath(System.IO.Path.Combine(contentRoot, storageRoot, options.FallbackFolder));
    }

    public string FilePathFor(DateOnly day) =>
        System.IO.Path.Combine(Folder, $"{FilePrefix}{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}{FileExtension}");

    /// <summary>Agrega el registro al archivo del día. Devuelve false si no se pudo (nunca lanza).</summary>
    public bool TryWrite(FallbackLogRecord record)
    {
        try
        {
            var day = DateOnly.FromDateTime(record.OccurredAt);
            var line = JsonSerializer.Serialize(record, JsonOptions) + Environment.NewLine;
            var maxBytes = Math.Max(1, _options.MaxFallbackFileSizeMb) * 1024L * 1024L;

            lock (_sync)
            {
                Directory.CreateDirectory(Folder);
                CleanupIfNewDay(day);

                var path = FilePathFor(day);
                var info = new FileInfo(path);
                if (info.Exists && info.Length + Encoding.UTF8.GetByteCount(line) > maxBytes)
                {
                    _logger.LogWarning("El archivo alternativo de errores {Path} llegó a su tope de {Max} MB; el error no se guardó en archivo.",
                        path, _options.MaxFallbackFileSizeMb);
                    return false;
                }

                using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                var bytes = Encoding.UTF8.GetBytes(line);
                stream.Write(bytes, 0, bytes.Length);
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo escribir el archivo alternativo de errores en {Folder}.", Folder);
            return false;
        }
    }

    /// <summary>Últimos <paramref name="top"/> registros, del más reciente al más antiguo (nunca lanza).</summary>
    public IReadOnlyList<FallbackLogRecord> ReadLatest(int top)
    {
        var result = new List<FallbackLogRecord>();
        try
        {
            if (!Directory.Exists(Folder)) return result;

            var files = Directory.GetFiles(Folder, $"{FilePrefix}*{FileExtension}")
                .OrderByDescending(f => f, StringComparer.Ordinal);

            foreach (var file in files)
            {
                var lines = ReadLines(file);
                for (var i = lines.Count - 1; i >= 0; i--)
                {
                    var line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        if (JsonSerializer.Deserialize<FallbackLogRecord>(line, JsonOptions) is { } record)
                        {
                            result.Add(record);
                            if (result.Count >= top) return result;
                        }
                    }
                    catch (JsonException)
                    {
                        // Línea dañada (p. ej., escritura interrumpida): se ignora.
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo leer el archivo alternativo de errores en {Folder}.", Folder);
        }

        return result;
    }

    private static List<string> ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        return lines;
    }

    /// <summary>Al cambiar de día, borra los archivos más viejos que la retención (sin tareas programadas, A-001).</summary>
    private void CleanupIfNewDay(DateOnly today)
    {
        if (_lastCleanup == today) return;
        _lastCleanup = today;

        var oldest = today.AddDays(-Math.Max(1, _options.FallbackRetentionDays) + 1);
        foreach (var file in Directory.GetFiles(Folder, $"{FilePrefix}*{FileExtension}"))
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(file)[FilePrefix.Length..];
            if (DateOnly.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && day < oldest)
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException ex)
                {
                    _logger.LogWarning(ex, "No se pudo borrar el archivo alternativo viejo {File}.", file);
                }
            }
        }
    }
}
