using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Models.ViewModels;

/// <summary>Inicio (F2/B2.2): textos de dbo.SiteSettings y un estante por categoría con destacados.</summary>
public sealed record HomeViewModel(string Eyebrow, string Title, string Description, string ButtonText, IReadOnlyList<HomeShelf> Shelves);

/// <summary>Estante: categoría y sus destacados (por más pedidos y nombre).</summary>
public sealed record HomeShelf(CategoryDto Category, IReadOnlyList<ItemSummaryDto> Items);

/// <summary>Página provisional de /servicios/** hasta B2.3–B2.5 (decisión B2.2 4A).</summary>
public sealed record UnderConstructionViewModel(string Title, string Message, string Block);

/// <summary>Servicios (F2/B2.3): textos de dbo.SiteSettings y las categorías activas en su orden.
/// <paramref name="CatalogUnavailable"/> = no se pudo leer el catálogo (se muestra un aviso, no un error).</summary>
public sealed record ServicesViewModel(string Title, string Description, IReadOnlyList<AppVentas.Web.Infrastructure.Catalog.CategoryCardModel> Categories, bool CatalogUnavailable);

/// <summary>
/// Página de categoría (F2/B2.4): estado de la dirección, barra de botones y primeras páginas del grid.
/// <paramref name="HiddenActions"/> = botones activos que aún no se muestran (Promociones/Paquete hasta B2.6).
/// </summary>
public sealed record CategoryPageViewModel(
    CategoryDto Category,
    AppVentas.Web.Infrastructure.Catalog.CatalogState State,
    IReadOnlyList<AppVentas.Web.Infrastructure.Catalog.ToolbarAction> Toolbar,
    IReadOnlyList<ItemSummaryDto> Items,
    int Page,
    int TotalCount,
    bool HasMore,
    IReadOnlyList<string> HiddenActions)
{
    /// <summary>Detalle abierto al entrar directo por /servicios/{categoria}/{elemento} (B2.5 3A).</summary>
    public ItemDetailViewModel? OpenItem { get; init; }

    /// <summary>Botón «Promociones» activo y con promociones vigentes: tarjeta destacada que filtra (B2.6 4A).</summary>
    public CategoryActionDto? PromotionsAction { get; init; }

    /// <summary>Botón «Arma tu paquete» activo y con paquetes vigentes: una tarjeta por paquete (B2.6 6A).</summary>
    public CategoryActionDto? BundleAction { get; init; }

    public AppVentas.Web.Infrastructure.Catalog.CategoryOffers Offers { get; init; } = AppVentas.Web.Infrastructure.Catalog.CategoryOffers.None;

    /// <summary>Paquete en armado (?paquete=slug).</summary>
    public BundleDto? ActiveBundle { get; init; }

    /// <summary>Mayor descuento entre las promociones vigentes («Hasta −20 %»).</summary>
    public int MaxPromotionPercent => Offers.Promotions.Count == 0 ? 0 : Offers.Promotions.Max(p => p.MaxPercent);

    /// <summary>La promoción que termina antes (para «Termina el …»); null si ninguna tiene fin.</summary>
    public DateTime? NextPromotionEnd => Offers.Promotions.Where(p => p.EndsAt is not null).Select(p => p.EndsAt).Min();

    /// <summary>Variable CSS del tamaño mínimo de tarjeta según GridSize (S/M/L).</summary>
    public string CardMinVar => Category.GridSize switch { "S" => "var(--av-card-s)", "L" => "var(--av-card-l)", _ => "var(--av-card-m)" };

    /// <summary>La categoría no tiene ningún elemento activo (no es un «sin resultados»).</summary>
    public bool IsEmptyCategory => Category.ItemCount == 0;
}

/// <summary>Fragmento del grid devuelto por /api/catalogo/{categoria}/elementos.</summary>
public sealed record ItemGridFragment(string CategorySlug, IReadOnlyList<ItemSummaryDto> Items, bool BundleMode = false);

/// <summary>
/// Panel de detalle (F2/B2.5): elemento con sus atributos, enlaces que filtran (6A) y «Más de {creador}» (5A).
/// </summary>
public sealed record ItemDetailViewModel(
    AppVentas.Web.Infrastructure.Catalog.ItemDetail Detail,
    CategoryDto Category,
    IReadOnlyList<DetailAttribute> Attributes,
    IReadOnlyList<DetailFilterLink> CreatorLinks)
{
    public ItemDetailDto Item => Detail.Item;
    public string Url => AppVentas.Web.Infrastructure.Catalog.ItemCard.DetailUrl(Category.Slug, Item.Slug);
    public AppVentas.Web.Infrastructure.Catalog.ItemPricing Pricing => AppVentas.Web.Infrastructure.Catalog.ItemPricing.From(Item.Price, Item.IsPriceOnRequest, Item.PromoPrice);
    public string PriceText => Pricing.Text;

    /// <summary>«Promoción hasta el 31 de diciembre» (hora de México); null sin promoción o sin fin.</summary>
    public string? PromotionEndText => Pricing.HasPromotion && Item.PromoEndsAt is { } end ? $"Promoción hasta el {AppVentas.Web.Infrastructure.Catalog.ItemCard.ShortDate(end)}" : null;
    public bool CanAddToCart => !Item.IsPriceOnRequest && Item.Price is not null;
    public string Initials => AppVentas.Web.Infrastructure.Catalog.ItemCard.Initials(Item.Name);
    public int PlaceholderTone => AppVentas.Web.Infrastructure.Catalog.ItemCard.Tone(Item.Slug);

    /// <summary>Texto corto para buscadores y para compartir.</summary>
    public string Summary => string.IsNullOrWhiteSpace(Item.ShortDescription) ? $"{Item.Name} en {Category.Name}." : Item.ShortDescription!;

    /// <summary>Tipo de entrega con ícono y frase («Recibes una clave»).</summary>
    public (string Icon, string Text) Delivery => Item.DeliveryType switch
    {
        "File" => ("bi-file-earmark-arrow-down", "Recibes un archivo"),
        "Key" => ("bi-key", "Recibes una clave"),
        "Link" => ("bi-link-45deg", "Recibes un enlace"),
        _ => ("bi-box", "Entrega digital"),
    };
}

/// <summary>Un atributo en el detalle: etiqueta y valores; con <see cref="FilterKey"/> los valores filtran la categoría.</summary>
public sealed record DetailAttribute(string Label, string? FilterKey, IReadOnlyList<DetailFilterLink> Values);

/// <summary>Valor que filtra la categoría: enlace /servicios/{categoria}?{clave}={valor} (también sin JavaScript).</summary>
public sealed record DetailFilterLink(string Key, string Value, string Url);
