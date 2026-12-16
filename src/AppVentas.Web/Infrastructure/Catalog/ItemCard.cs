using System.Globalization;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>
/// Tarjeta de un elemento (Inicio en B2.2; grid de B2.4). Toda la tarjeta es un enlace al detalle.
/// Sin imagen, muestra un marcador con degradado frío e iniciales (decisión B2.1 6A).
/// </summary>
public sealed record ItemCardModel(ItemSummaryDto Item, string CategorySlug, string? TrackEvent = null)
{
    public string Url => ItemCard.DetailUrl(CategorySlug, Item.Slug);
    public string Initials => ItemCard.Initials(Item.Name);
    public int PlaceholderTone => ItemCard.Tone(Item.Slug);
    public string PriceText => ItemCard.Price(Item.Price, Item.IsPriceOnRequest);
}

public static class ItemCard
{
    /// <summary>Número de tonos fríos del marcador (clases .av-ph-0 … .av-ph-5 en site.css).</summary>
    public const int ToneCount = 6;

    public const string PriceOnRequestText = "Consultar precio";

    private static readonly HashSet<string> Connectors = new(StringComparer.OrdinalIgnoreCase)
        { "de", "del", "la", "las", "el", "los", "y", "e", "en", "a", "the", "of" };

    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");

    public static string DetailUrl(string categorySlug, string itemSlug) => $"/servicios/{categorySlug}/{itemSlug}";

    public static string CategoryUrl(string categorySlug) => $"/servicios/{categorySlug}";

    /// <summary>Hasta dos iniciales de las palabras con contenido («Sombras de Ámbar» → «SÁ»).</summary>
    public static string Initials(string? name)
    {
        var words = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => !Connectors.Contains(w) && char.IsLetterOrDigit(w[0]))
            .ToList();
        if (words.Count == 0) return "·";
        var letters = words.Take(2).Select(w => char.ToUpper(w[0], Mx));
        return string.Concat(letters);
    }

    /// <summary>Tono estable por slug (siempre el mismo para el mismo elemento).</summary>
    public static int Tone(string? slug)
    {
        unchecked
        {
            var hash = 17;
            foreach (var c in slug ?? "") hash = hash * 31 + c;
            return (int)((uint)hash % ToneCount);
        }
    }

    /// <summary>Precio en MXN con formato es-MX («$1,299.00»), o «Consultar precio».</summary>
    public static string Price(decimal? price, bool onRequest) =>
        onRequest || price is null ? PriceOnRequestText : price.Value.ToString("C2", Mx);
}
