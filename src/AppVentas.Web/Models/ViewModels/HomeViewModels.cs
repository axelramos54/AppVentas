using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Models.ViewModels;

/// <summary>Inicio (F2/B2.2): textos de dbo.SiteSettings y un estante por categoría con destacados.</summary>
public sealed record HomeViewModel(string Eyebrow, string Title, string Description, string ButtonText, IReadOnlyList<HomeShelf> Shelves);

/// <summary>Estante: categoría y sus destacados (por más pedidos y nombre).</summary>
public sealed record HomeShelf(CategoryDto Category, IReadOnlyList<ItemSummaryDto> Items);

/// <summary>Página provisional de /servicios/** hasta B2.3–B2.5 (decisión B2.2 4A).</summary>
public sealed record UnderConstructionViewModel(string Title, string Message, string Block);
