using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Web.Services;

/// <summary>Resultado de armar la página o un fragmento: encontrado, no existe (404) o catálogo sin respuesta (503).</summary>
public enum CategoryLookup { Found, NotFound, Unavailable }

/// <summary>Una o más páginas consecutivas del grid con el total de resultados.</summary>
public sealed record ItemPages(IReadOnlyList<ItemSummaryDto> Items, int LastPage, int TotalCount, bool HasMore);

/// <summary>Arma la página de categoría (F2/B2.4) y sus fragmentos; registra búsquedas (decisión 8A).</summary>
public interface ICategoryPageService
{
    Task<(CategoryLookup Lookup, CategoryView? View)> FindAsync(string slug, CancellationToken ct);
    Task<Result<CategoryPageViewModel>> BuildAsync(CategoryView view, IQueryCollection query, CancellationToken ct);

    /// <summary>Lee la dirección y descarta lo que no está vigente: «promociones» sin promociones y un paquete que no existe (B2.6).</summary>
    Task<(CatalogState State, CategoryOffers Offers)> ResolveStateAsync(CategoryView view, IQueryCollection query, CancellationToken ct);

    /// <summary>Páginas <paramref name="firstPage"/>…<paramref name="firstPage"/>+<paramref name="pages"/>-1 (restaurar, B2.4 7A).</summary>
    Task<Result<ItemPages>> GetPagesAsync(CategoryView view, CatalogState state, int firstPage, int pages, CancellationToken ct);

    /// <summary>Registra Search (y SearchNoResults si no hubo) cuando el texto normalizado tiene ≥ 2 caracteres.</summary>
    Task TrackSearchAsync(CategoryView view, CatalogState state, int total, CancellationToken ct);

    /// <summary>Detalle de un elemento activo (B2.5); Found con null = no existe (404).</summary>
    Task<(CategoryLookup Lookup, ItemDetailViewModel? Model)> GetDetailAsync(CategoryView view, string itemSlug, CancellationToken ct);

    /// <summary>Registra ItemView {category, item, source} (decisión B2.5 7A). source: "hoja" o "directa".</summary>
    Task TrackItemViewAsync(ItemDetailViewModel model, string source, CancellationToken ct);
}

public sealed class CategoryPageService(ICatalogService catalog, IAnalyticsTracker analytics) : ICategoryPageService
{
    /// <summary>Máximo de páginas que se recargan de una vez al volver a la categoría.</summary>
    public const int MaxRestorePages = 10;

    /// <summary>Tipos que aún no se muestran aunque estén activos. Vacío desde B2.6 (antes: Promociones y Paquete).</summary>
    public static readonly IReadOnlySet<string> DeferredTypes = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Tipos que se dibujan como tarjeta destacada sobre el grid y no en la barra (B2.6 4A y 6A).</summary>
    public static readonly IReadOnlySet<string> FeaturedTypes = new HashSet<string>(StringComparer.Ordinal)
        { CatalogCodes.ActionTypes.Promotions, CatalogCodes.ActionTypes.Bundle };

    public async Task<(CategoryLookup Lookup, CategoryView? View)> FindAsync(string slug, CancellationToken ct)
    {
        if (!Slug.IsValid(slug)) return (CategoryLookup.NotFound, null);
        var found = await catalog.GetCategoryAsync(slug, ct);
        if (found.IsFailure) return (CategoryLookup.Unavailable, null);
        return found.Value is { } view ? (CategoryLookup.Found, view) : (CategoryLookup.NotFound, null);
    }

    public async Task<Result<CategoryPageViewModel>> BuildAsync(CategoryView view, IQueryCollection query, CancellationToken ct)
    {
        var (state, offers) = await ResolveStateAsync(view, query, ct);
        var first = await GetPagesAsync(view, state, 1, 1, ct);
        if (first.IsFailure) return Result<CategoryPageViewModel>.Failure(first.Code, first.Message, first.Detail);

        var toolbar = new List<ToolbarAction>();
        foreach (var action in view.Actions.Where(a => !DeferredTypes.Contains(a.ActionTypeCode) && !FeaturedTypes.Contains(a.ActionTypeCode)))
        {
            ActionConfig.TryParse(action.Config, out var config);
            var key = CatalogCodes.ActionTypes.AttributeFilters.Contains(action.ActionTypeCode) ? config.Attribute : null;
            IReadOnlyList<AttributeValueCountDto> values = [];
            if (key is not null)
            {
                var read = await catalog.GetFilterValuesAsync(view.Category.Id, key, ct);
                values = read.IsSuccess ? read.Value : [];
            }

            var selected = key is null ? [] : state.ValuesFor(key);
            var active = action.ActionTypeCode switch
            {
                CatalogCodes.ActionTypes.Collections => state.OnlyCollections,
                CatalogCodes.ActionTypes.New => state.Sort == ItemSort.Newest,
                CatalogCodes.ActionTypes.Popular => state.Sort == ItemSort.Popular,
                _ => selected.Count > 0,
            };
            toolbar.Add(new ToolbarAction(action, key, values, selected, active, config.Count ?? ToolbarAction.DefaultRecommendCount));
        }

        var hidden = view.Actions.Where(a => DeferredTypes.Contains(a.ActionTypeCode)).Select(a => a.Label).ToList();
        var page = first.Value;
        bool Enabled(string type) => view.Actions.Any(a => a.ActionTypeCode == type);
        return Result<CategoryPageViewModel>.Success(new CategoryPageViewModel(
            view.Category, state, toolbar, page.Items, page.LastPage, page.TotalCount, page.HasMore, hidden)
        {
            PromotionsAction = Enabled(CatalogCodes.ActionTypes.Promotions) && offers.Promotions.Count > 0
                ? view.Actions.First(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Promotions) : null,
            BundleAction = Enabled(CatalogCodes.ActionTypes.Bundle) && offers.Bundles.Count > 0
                ? view.Actions.First(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Bundle) : null,
            Offers = offers,
            ActiveBundle = state.Bundle is { } b ? offers.Bundles.First(x => x.Slug == b) : null,
        });
    }

    public async Task<(CatalogState State, CategoryOffers Offers)> ResolveStateAsync(CategoryView view, IQueryCollection query, CancellationToken ct)
    {
        var state = CatalogState.Parse(query, view.Actions);
        var read = await catalog.GetOffersAsync(view.Category.Id, ct);
        var offers = read.IsSuccess ? read.Value : CategoryOffers.None; // sin ofertas la página sigue funcionando
        if (state.OnlyPromotions && offers.Promotions.Count == 0) state = state with { OnlyPromotions = false };
        if (state.Bundle is { } slug && !offers.Bundles.Any(b => b.Slug == slug)) state = state with { Bundle = null };
        return (state, offers);
    }

    public async Task<Result<ItemPages>> GetPagesAsync(CategoryView view, CatalogState state, int firstPage, int pages, CancellationToken ct)
    {
        pages = Math.Clamp(pages, 1, MaxRestorePages);
        var items = new List<ItemSummaryDto>();
        ItemPage? last = null;
        for (var p = firstPage; p < firstPage + pages; p++)
        {
            var page = await catalog.GetItemsAsync(state.ToItemQuery(view.Category.Id, view.Actions, p), ct);
            if (page.IsFailure) return Result<ItemPages>.Failure(page.Code, page.Message, page.Detail);
            items.AddRange(page.Value.Items);
            last = page.Value;
            if (!page.Value.HasMore) break;
        }

        // Más allá del final el SP no devuelve filas (total 0): el total real es el de la primera página pedida.
        var total = last!.TotalCount > 0 || items.Count == 0 ? last.TotalCount : items[0].TotalCount;
        return Result<ItemPages>.Success(new ItemPages(items, last.Page, total, last.HasMore));
    }

    public async Task TrackSearchAsync(CategoryView view, CatalogState state, int total, CancellationToken ct)
    {
        var q = SearchText.Normalize(state.Search);
        if (q.Length < SearchText.MinLength) return;
        var category = view.Category.Slug;
        await analytics.TrackAsync(AnalyticsEventTypes.Search, new { category, q, results = total }, ct: ct);
        if (total == 0) await analytics.TrackAsync(AnalyticsEventTypes.SearchNoResults, new { category, q }, ct: ct);
    }
    /// <summary>Máximo de botones «Más de {creador}» (decisión B2.5 5A).</summary>
    public const int MaxCreatorLinks = 2;

    public const string SourceSheet = "hoja";
    public const string SourceDirect = "directa";

    public async Task<(CategoryLookup Lookup, ItemDetailViewModel? Model)> GetDetailAsync(CategoryView view, string itemSlug, CancellationToken ct)
    {
        if (!Slug.IsValid(itemSlug)) return (CategoryLookup.Found, null);
        var found = await catalog.GetItemAsync(view.Category.Slug, itemSlug, ct);
        if (found.IsFailure) return (CategoryLookup.Unavailable, null);
        if (found.Value is not { } detail) return (CategoryLookup.Found, null);

        // Solo filtran los atributos que tienen un botón activo en la categoría (6A).
        var visible = view.Actions.Where(a => !DeferredTypes.Contains(a.ActionTypeCode)).ToList();
        var filterKeys = CatalogState.FilterKeys(visible).ToHashSet(StringComparer.Ordinal);
        DetailFilterLink Link(string key, string value) =>
            new(key, value, $"{ItemCard.CategoryUrl(view.Category.Slug)}?{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");

        var attributes = detail.Attributes
            .Select(g =>
            {
                var key = filterKeys.Contains(g.Key) ? g.Key : null;
                return new DetailAttribute(g.Label, key, g.Values.Select(v => key is null ? new DetailFilterLink(g.Key, v, "") : Link(key, v)).ToList());
            })
            .ToList();

        // «Más de {creador}»: primer botón Creador activo con valores en este elemento.
        var creators = new List<DetailFilterLink>();
        foreach (var action in visible.Where(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Creator))
        {
            if (!ActionConfig.TryParse(action.Config, out var config) || config.Attribute is not { } key || !filterKeys.Contains(key)) continue;
            var group = detail.Attributes.FirstOrDefault(g => g.Key == key);
            if (group is null || group.Values.Count == 0) continue;
            creators.AddRange(group.Values.Take(MaxCreatorLinks).Select(v => Link(key, v)));
            break;
        }

        return (CategoryLookup.Found, new ItemDetailViewModel(detail, view.Category, attributes, creators));
    }

    public Task TrackItemViewAsync(ItemDetailViewModel model, string source, CancellationToken ct) =>
        analytics.TrackAsync(AnalyticsEventTypes.ItemView, new { category = model.Category.Slug, item = model.Item.Slug, source }, ct: ct);
}
