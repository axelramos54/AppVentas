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
    /// <summary>Variable CSS del tamaño mínimo de tarjeta según GridSize (S/M/L).</summary>
    public string CardMinVar => Category.GridSize switch { "S" => "var(--av-card-s)", "L" => "var(--av-card-l)", _ => "var(--av-card-m)" };

    /// <summary>La categoría no tiene ningún elemento activo (no es un «sin resultados»).</summary>
    public bool IsEmptyCategory => Category.ItemCount == 0;
}

/// <summary>Fragmento del grid devuelto por /api/catalogo/{categoria}/elementos.</summary>
public sealed record ItemGridFragment(string CategorySlug, IReadOnlyList<ItemSummaryDto> Items);
