using System.Globalization;

namespace AppVentas.Web.Infrastructure.Design;

/// <summary>
/// Estilo de una insignia de estado de pedido (B1.4, propuesta A «Serena»).
/// Los colores repiten los de wwwroot/css/tokens.css (--av-status-*) para calcular su contraste en C#.
/// </summary>
public sealed record OrderStatusStyle(
    string Code,
    string Label,
    string Modifier,
    string Icon,
    string LightFg,
    string LightBg,
    string DarkFg,
    string DarkBg)
{
    public string CssClass => $"av-status av-status--{Modifier}";
}

/// <summary>Par de colores (texto sobre fondo) que debe cumplir un contraste mínimo.</summary>
public sealed record ContrastPair(string Name, string Theme, string Foreground, string Background, double Minimum = 4.5)
{
    public double Ratio => Contrast.Ratio(Foreground, Background);
    public bool Passes => Ratio >= Minimum;
}

/// <summary>Catálogo del sistema de diseño (F1/B1.4): estados de pedido y pares de contraste verificados.</summary>
public static class DesignCatalog
{
    public const string LightBg = "#FFFFFF";
    public const string DarkBg = "#0F0F10";
    public const string DarkSurface = "#1C1C1E";

    /// <summary>Estados de pedido de §5.1 (los códigos definitivos llegan con el modelo de ventas en B3.1).</summary>
    public static IReadOnlyList<OrderStatusStyle> OrderStatuses { get; } =
    [
        new("PendingPayment", "Pendiente de pago", "pending", "bi-hourglass-split", "#475569", "#F1F5F9", "#CBD5E1", "#273142"),
        new("ProofReceived", "Comprobante recibido", "proof", "bi-receipt", "#1D4ED8", "#EFF6FF", "#93C5FD", "#172554"),
        new("ToDo", "Por realizar", "todo", "bi-list-check", "#4338CA", "#EEF2FF", "#A5B4FC", "#1E1B4B"),
        new("Sent", "Enviada", "sent", "bi-send", "#0E7490", "#ECFEFF", "#67E8F9", "#083344"),
        new("Completed", "Terminada", "done", "bi-check-circle", "#0F766E", "#F0FDFA", "#5EEAD4", "#042F2E"),
        new("Rejected", "Rechazada", "rejected", "bi-x-circle", "#7E22CE", "#FAF5FF", "#D8B4FE", "#3B0764"),
        new("Cancelled", "Cancelada", "cancelled", "bi-slash-circle", "#52525B", "#F4F4F5", "#D4D4D8", "#27272A"),
    ];

    public static OrderStatusStyle? FindStatus(string? code) =>
        OrderStatuses.FirstOrDefault(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>Pares de texto/fondo de los tokens (§1.4) y de los estados; todos deben pasar AA (4.5:1).</summary>
    public static IReadOnlyList<ContrastPair> ContrastPairs { get; } = BuildPairs();

    private static List<ContrastPair> BuildPairs()
    {
        List<ContrastPair> pairs =
        [
            new("Texto principal", "Claro", "#1D1D1F", LightBg),
            new("Texto secundario", "Claro", "#6E6E73", LightBg),
            new("Texto secundario sobre superficie", "Claro", "#6E6E73", "#F5F5F7"),
            new("Acento frío", "Claro", "#5B6B7F", LightBg),
            new("Enlace coral", "Claro", "#C8432F", LightBg),
            new("Texto sobre botón coral", "Claro", "#FFFFFF", "#C8432F"),
            new("Texto principal", "Oscuro", "#F5F5F7", DarkBg),
            new("Texto secundario", "Oscuro", "#A1A1A6", DarkBg),
            new("Texto secundario sobre superficie", "Oscuro", "#A1A1A6", DarkSurface),
            new("Acento frío", "Oscuro", "#8FA9C4", DarkBg),
            new("Enlace coral", "Oscuro", "#FF6F61", DarkBg),
            new("Enlace coral (hover) sobre superficie", "Oscuro", "#FF8A7A", DarkSurface),
            new("Texto sobre botón coral", "Oscuro", "#1D1D1F", "#FF6F61"),
        ];

        foreach (var s in OrderStatuses)
        {
            pairs.Add(new($"Estado «{s.Label}»", "Claro", s.LightFg, s.LightBg));
            pairs.Add(new($"Estado «{s.Label}»", "Oscuro", s.DarkFg, s.DarkBg));
        }

        return pairs;
    }
}

/// <summary>Contraste WCAG 2.x entre dos colores hexadecimales (#RRGGBB).</summary>
public static class Contrast
{
    public static double Ratio(string foreground, string background)
    {
        var l1 = RelativeLuminance(foreground);
        var l2 = RelativeLuminance(background);
        var (hi, lo) = l1 >= l2 ? (l1, l2) : (l2, l1);
        return Math.Round((hi + 0.05) / (lo + 0.05), 2);
    }

    public static double RelativeLuminance(string hex)
    {
        var (r, g, b) = Parse(hex);
        return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
    }

    private static double Channel(int value)
    {
        var c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static (int R, int G, int B) Parse(string hex)
    {
        var h = hex.Trim().TrimStart('#');
        if (h.Length == 3)
        {
            h = string.Concat(h.Select(ch => $"{ch}{ch}"));
        }

        if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException($"Color no válido: «{hex}». Usa #RRGGBB.");
        }

        return ((value >> 16) & 0xFF, (value >> 8) & 0xFF, value & 0xFF);
    }
}
