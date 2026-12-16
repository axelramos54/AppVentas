using System.Globalization;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>
/// Tarjeta de categoría en /servicios (F2/B2.3). Con elementos activos es un enlace; sin ellos se muestra
/// apagada con «Próximamente» (decisión 4B). Sin imagen usa el marcador de los elementos (2A).
/// </summary>
public sealed record CategoryCardModel(CategoryDto Category)
{
    public const string ComingSoonText = "Próximamente";

    public bool IsAvailable => Category.ItemCount > 0;
    public string Url => ItemCard.CategoryUrl(Category.Slug);
    public string Initials => ItemCard.Initials(Category.Name);
    public int PlaceholderTone => ItemCard.Tone(Category.Slug);
    public string CountText => CountLabel(Category.ItemCount);

    /// <summary>«1 servicio», «48 servicios», «1,200 servicios».</summary>
    public static string CountLabel(int count) =>
        count == 1 ? "1 servicio" : $"{count.ToString("N0", CultureInfo.GetCultureInfo("es-MX"))} servicios";
}
