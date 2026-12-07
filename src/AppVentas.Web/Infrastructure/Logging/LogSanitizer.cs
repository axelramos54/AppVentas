using System.Text.Json;
using System.Text.Json.Nodes;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>
/// Limpia lo que se guarda en los logs: recorta textos a la medida de las columnas, quita la query string
/// de las rutas y oculta propiedades sensibles en los datos JSON (05_instrucciones §1.8). F1/B1.3.
/// </summary>
public static class LogSanitizer
{
    public const string Hidden = "[oculto]";

    // Columnas de logs.* (scripts_db/01_base_de_datos.sql).
    public const int SourceLength = 256;
    public const int MessageLength = 2000;
    public const int PathLength = 512;
    public const int RequestIdLength = 128;
    public const int BlockLength = 10;
    public const int EventTypeLength = 100;
    public const int AnalyticsEventTypeLength = 50;
    public const int EntityLength = 100;
    public const int DescriptionLength = 1000;
    public const int SessionIdLength = 64;

    /// <summary>Fragmentos de nombres de propiedad que nunca se guardan (en minúsculas, sin acentos).</summary>
    private static readonly string[] SensitiveNames =
    [
        "password", "contrasena", "contraseña", "pwd", "token", "secret", "secreto", "clave", "apikey", "api_key",
        "authorization", "cookie", "card", "tarjeta", "cvv", "cvc", "clabe", "connectionstring",
    ];

    public static string? Truncate(string? value, int maxLength)
    {
        if (value is null) return null;
        return value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, Math.Max(0, maxLength - 1)), "…");
    }

    /// <summary>Ruta sin query string ni fragmento: la query puede llevar tokens (p. ej. el de un ticket).</summary>
    public static string? PathOnly(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var cut = path.IndexOfAny(['?', '#']);
        return Truncate(cut >= 0 ? path[..cut] : path, PathLength);
    }

    public static bool IsSensitiveName(string name)
    {
        var lower = name.ToLowerInvariant();
        return SensitiveNames.Any(lower.Contains);
    }

    /// <summary>
    /// Serializa <paramref name="data"/> a JSON y reemplaza el valor de las propiedades sensibles por "[oculto]".
    /// Una cadena se toma como JSON si es válida; si no, se guarda como {"value": "..."}.
    /// </summary>
    public static string? ToSafeJson(object? data)
    {
        if (data is null) return null;

        JsonNode? node;
        if (data is string text)
        {
            try
            {
                node = JsonNode.Parse(text);
            }
            catch (JsonException)
            {
                node = new JsonObject { ["value"] = text };
            }
        }
        else
        {
            node = JsonSerializer.SerializeToNode(data, data.GetType(), JsonOptions);
        }

        if (node is null) return null;
        Redact(node);
        return node.ToJsonString(JsonOptions);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static void Redact(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var name in obj.Select(p => p.Key).ToList())
                {
                    if (IsSensitiveName(name))
                    {
                        obj[name] = Hidden;
                    }
                    else if (obj[name] is { } child)
                    {
                        Redact(child);
                    }
                }
                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    if (item is not null) Redact(item);
                }
                break;
        }
    }
}
