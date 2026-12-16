using System.Globalization;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>
/// Tarjeta de un elemento (Inicio en B2.2; grid de B2.4). Toda la tarjeta es un enlace al detalle.
/// Sin imagen, muestra un marcador con degradado frío e iniciales (decisión B2.1 6A).
/// Con promoción vigente: precio nuevo, anterior tachado e insignia «−15 %» (B2.6 4A).
/// </summary>
public sealed record ItemCardModel(ItemSummaryDto Item, string CategorySlug, string? TrackEvent = null)
{
    public string Url => ItemCard.DetailUrl(CategorySlug, Item.Slug);
    public string Initials => ItemCard.Initials(Item.Name);
    public int PlaceholderTone => ItemCard.Tone(Item.Slug);
    public ItemPricing Pricing => ItemPricing.From(Item.Price, Item.IsPriceOnRequest, Item.PromoPrice);
    public string PriceText => Pricing.Text;

    /// <summary>En el modo armado de un paquete (B2.6 6A) la celda lleva el botón para agregar o quitar.</summary>
    public bool CanJoinBundle => !Item.IsPriceOnRequest && Item.Price is not null;
}

/// <summary>Precio que se muestra: vigente, anterior (si hay promoción) y porcentaje de descuento.</summary>
public sealed record ItemPricing(decimal? Current, decimal? Original, int? Percent, bool OnRequest)
{
    public bool HasPromotion => Original is not null;
    public string Text => ItemCard.Price(Current, OnRequest);
    public string? OriginalText => Original is { } o ? ItemCard.Money(o) : null;
    public string? BadgeText => Percent is { } p ? $"−{p} %" : null;

    /// <summary>Promoción solo si su precio es menor que el normal (el SP ya lo garantiza).</summary>
    public static ItemPricing From(decimal? price, bool onRequest, decimal? promoPrice)
    {
        if (onRequest || price is null) return new ItemPricing(null, null, null, true);
        if (promoPrice is not { } promo || promo >= price.Value) return new ItemPricing(price, null, null, false);
        return new ItemPricing(promo, price, ItemCard.DiscountPercent(price.Value, promo), false);
    }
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

    /// <summary>Tipo de entrega con ícono y frase («Recibes una clave»). B2.5; también el carrito (B3.2).</summary>
    public static (string Icon, string Text) DeliveryOf(string? deliveryType) => deliveryType switch
    {
        "File" => ("bi-file-earmark-arrow-down", "Recibes un archivo"),
        "Key" => ("bi-key", "Recibes una clave"),
        "Link" => ("bi-link-45deg", "Recibes un enlace"),
        _ => ("bi-box", "Entrega digital"),
    };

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
        onRequest || price is null ? PriceOnRequestText : Money(price.Value);

    public static string Money(decimal value) => value.ToString("C2", Mx);

    /// <summary>Porcentaje de descuento redondeado (59 → 50 = 15 %). Igual que catalog.tvf_ActivePromotions.</summary>
    public static int DiscountPercent(decimal price, decimal promo) =>
        price <= 0 ? 0 : (int)Math.Round((price - promo) * 100 / price, 0, MidpointRounding.AwayFromZero);

    /// <summary>Fecha corta en hora de México («31 dic»). Las fechas de la BD están en UTC.</summary>
    public static string ShortDate(DateTime utc)
    {
        var zone = MexicoTime.Zone;
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        return local.ToString("d 'de' MMMM", Mx);
    }
}

/// <summary>Zona horaria del sitio (America/Mexico_City).</summary>
public static class MexicoTime
{
    public static TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");
}
