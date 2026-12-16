using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>Eventos del catálogo en logs.EventLogs. F2/B2.1.</summary>
public static class CatalogEvents
{
    public const string CategorySaved = "Catalog.CategorySaved";
    public const string AttributeSaved = "Catalog.AttributeSaved";
    public const string ActionSaved = "Catalog.ActionSaved";
    public const string ItemSaved = "Catalog.ItemSaved";
    public const string ItemActiveChanged = "Catalog.ItemActiveChanged";
    public const string ImageChanged = "Catalog.ImageChanged";
    public const string PromotionSaved = "Catalog.PromotionSaved";
    public const string BundleSaved = "Catalog.BundleSaved";
    public const string OrderChanged = "Catalog.OrderChanged";
    public const string ActiveChanged = "Catalog.ActiveChanged";
}

/// <summary>Categoría con sus atributos y botones (lo que necesita la página de categoría, B2.4).</summary>
public sealed record CategoryView(CategoryDto Category, IReadOnlyList<CategoryAttributeDto> Attributes, IReadOnlyList<CategoryActionDto> Actions);

/// <summary>Versión de la caché del catálogo: guardar cualquier cosa la incrementa y las claves anteriores dejan de usarse.</summary>
public sealed class CatalogCacheVersion
{
    private long _version;
    public long Current => Interlocked.Read(ref _version);
    public void Invalidate() => Interlocked.Increment(ref _version);
}

public interface ICatalogService
{
    Task<Result<IReadOnlyList<CategoryDto>>> GetCategoriesAsync(CancellationToken ct);
    Task<Result<CategoryView?>> GetCategoryAsync(string slug, CancellationToken ct);
    Task<Result<IReadOnlyList<ActionTypeDto>>> GetActionTypesAsync(CancellationToken ct);
    Task<Result<ItemPage>> GetItemsAsync(ItemQuery query, CancellationToken ct);
    Task<Result<IReadOnlyList<ItemSummaryDto>>> GetRecommendedAsync(int categoryId, int count, CancellationToken ct);

    /// <summary>Destacados de una categoría, por más pedidos y nombre (estantes del Inicio, B2.2). Caché.</summary>
    Task<Result<IReadOnlyList<ItemSummaryDto>>> GetFeaturedAsync(int categoryId, int max, CancellationToken ct);
    Task<Result<IReadOnlyList<AttributeValueCountDto>>> GetFilterValuesAsync(int categoryId, string attributeKey, CancellationToken ct);
    Task<Result<ItemDetail?>> GetItemAsync(string categorySlug, string itemSlug, CancellationToken ct);

    Task<Result<int>> SaveCategoryAsync(CategoryInput input, int? userId, CancellationToken ct);
    Task<Result<int>> SaveAttributeAsync(CategoryAttributeInput input, int? userId, CancellationToken ct);
    Task<Result<int>> SaveActionAsync(CategoryActionInput input, int? userId, CancellationToken ct);
    Task<Result<int>> SaveItemAsync(ItemInput input, int? userId, CancellationToken ct);
    Task<Result> SetItemActiveAsync(int itemId, bool isActive, int? userId, CancellationToken ct);
    Task<Result<string>> SetItemImageAsync(int itemId, Stream content, int? userId, CancellationToken ct);
    Task<Result<string>> SetCategoryImageAsync(int categoryId, Stream content, int? userId, CancellationToken ct);

    // B2.6 · promociones y paquetes

    /// <summary>Promociones y paquetes vigentes de una categoría. Caché corta (vigencias).</summary>
    Task<Result<CategoryOffers>> GetOffersAsync(int categoryId, CancellationToken ct);

    /// <summary>La promoción vigente para el aside del Inicio (o null). Caché corta.</summary>
    Task<Result<PromotionDto?>> GetHighlightedPromotionAsync(CancellationToken ct);

    /// <summary>Cotiza un paquete con los slugs elegidos (N exactos, elegibles). Sin ahorro → InvalidData.</summary>
    Task<Result<BundleQuoteDto>> QuoteBundleAsync(int categoryId, string bundleSlug, IReadOnlyList<string> itemSlugs, CancellationToken ct);

    /// <summary>Precio normal y vigente de varios elementos (F3 congela el precio del pedido con esto).</summary>
    Task<Result<IReadOnlyList<ItemPriceDto>>> GetItemPricesAsync(IReadOnlyList<int> itemIds, CancellationToken ct);

    Task<Result<int>> SavePromotionAsync(PromotionInput input, int? userId, CancellationToken ct);
    Task<Result<int>> SaveBundleAsync(BundleInput input, int? userId, CancellationToken ct);

    // B2.7 · administración (sin caché: siempre lo último guardado)

    /// <summary>Todas las categorías, activas o no.</summary>
    Task<Result<IReadOnlyList<CategoryDto>>> GetAdminCategoriesAsync(CancellationToken ct);

    /// <summary>Una categoría con todos sus atributos y botones (activos o no); null si no existe.</summary>
    Task<Result<CategoryView?>> GetAdminCategoryAsync(int categoryId, CancellationToken ct);

    /// <summary>Sube (-1) o baja (1) una categoría, o un atributo o botón de <paramref name="categoryId"/>. False si ya estaba en el extremo.</summary>
    Task<Result<bool>> MoveAsync(CatalogOrderable kind, int categoryId, int id, int direction, int? userId, CancellationToken ct);

    /// <summary>Activa o desactiva sin abrir el formulario. Un atributo que usa un botón activo no se desactiva.</summary>
    Task<Result> SetActiveAsync(CatalogOrderable kind, int categoryId, int id, bool isActive, int? userId, CancellationToken ct);

    // B2.7 · entrega 2 (sin caché)

    /// <summary>Elementos de una categoría, activos o no, con búsqueda, estado, filtro rápido y paginación.</summary>
    Task<Result<AdminItemPage>> GetAdminItemsAsync(AdminItemQuery query, CancellationToken ct);

    /// <summary>Un elemento de <paramref name="categoryId"/> con sus valores de atributo; null si no existe en esa categoría.</summary>
    Task<Result<AdminItemView?>> GetAdminItemAsync(int categoryId, int itemId, CancellationToken ct);

    /// <summary>Todos los elementos con su precio (selectores de promociones y paquetes).</summary>
    Task<Result<IReadOnlyList<ItemPickDto>>> GetItemPickListAsync(int categoryId, CancellationToken ct);

    /// <summary>Valores ya usados por atributo (autocompletar).</summary>
    Task<Result<IReadOnlyList<AttributeSuggestionDto>>> GetAttributeSuggestionsAsync(int categoryId, CancellationToken ct);

    Task<Result<IReadOnlyList<PromotionDto>>> GetAdminPromotionsAsync(int categoryId, CancellationToken ct);
    Task<Result<PromotionDto?>> GetAdminPromotionAsync(int categoryId, int id, CancellationToken ct);
    Task<Result<IReadOnlyList<BundleDto>>> GetAdminBundlesAsync(int categoryId, CancellationToken ct);
    Task<Result<BundleDto?>> GetAdminBundleAsync(int categoryId, int id, CancellationToken ct);
}

/// <summary>
/// Reglas del catálogo sobre los SPs: validación, slugs, caché de categorías/atributos/botones,
/// registro de eventos e imágenes. F2/B2.1.
/// </summary>
public sealed class CatalogService(
    ICatalogRepository repository,
    ICatalogImageService images,
    IEventLogger events,
    IMemoryCache cache,
    CatalogCacheVersion cacheVersion,
    IOptions<CatalogOptions> options) : ICatalogService
{
    private TimeSpan CacheDuration => TimeSpan.FromMinutes(Math.Max(0, options.Value.CacheMinutes));

    /// <summary>Las ofertas cambian con la hora (vigencias): caché de 1 minuto como máximo.</summary>
    private TimeSpan OffersCacheDuration => CacheDuration < OffersMaxCache ? CacheDuration : OffersMaxCache;
    private static readonly TimeSpan OffersMaxCache = TimeSpan.FromMinutes(1);

    private string Key(string name) => $"catalog:{cacheVersion.Current}:{name}";

    /* ===== Lectura ===== */

    public Task<Result<IReadOnlyList<CategoryDto>>> GetCategoriesAsync(CancellationToken ct) =>
        CachedAsync(Key("categories"), () => repository.GetCategoriesAsync(false, ct));

    public Task<Result<IReadOnlyList<ActionTypeDto>>> GetActionTypesAsync(CancellationToken ct) =>
        CachedAsync(Key("action-types"), () => repository.GetActionTypesAsync(ct));

    public Task<Result<CategoryView?>> GetCategoryAsync(string slug, CancellationToken ct) =>
        CachedAsync(Key($"category:{slug}"), async () =>
        {
            var categories = await GetCategoriesAsync(ct);
            if (categories.IsFailure) return Result<CategoryView?>.Failure(categories.Code, categories.Message, categories.Detail);
            var category = categories.Value.FirstOrDefault(c => string.Equals(c.Slug, slug, StringComparison.Ordinal));
            if (category is null) return Result<CategoryView?>.Success(null);

            var attributes = await repository.GetAttributesAsync(category.Id, false, ct);
            if (attributes.IsFailure) return Result<CategoryView?>.Failure(attributes.Code, attributes.Message, attributes.Detail);
            var actions = await repository.GetActionsAsync(category.Id, true, ct);
            if (actions.IsFailure) return Result<CategoryView?>.Failure(actions.Code, actions.Message, actions.Detail);
            return Result<CategoryView?>.Success(new CategoryView(category, attributes.Value, actions.Value));
        });

    public async Task<Result<ItemPage>> GetItemsAsync(ItemQuery query, CancellationToken ct)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > ItemQuery.MaxPageSize)
            return Result<ItemPage>.Failure(BusinessErrorCode.InvalidData, "Página no válida.");
        var search = query.Search?.Trim();
        if (search is { Length: > ItemQuery.MaxSearchLength }) search = search[..ItemQuery.MaxSearchLength];

        // Filtros: solo claves filtrables de la categoría; valores sin vacíos ni duplicados.
        // Sin filtros ni orden por atributo no hace falta leer los atributos (B2.2: una consulta menos).
        if (query.Filters.Count == 0 && query.SortAttributeKey is null)
        {
            return await PageAsync(query with { Search = string.IsNullOrEmpty(search) ? null : search }, ct);
        }

        var attributes = await repository.GetAttributesAsync(query.CategoryId, false, ct);
        if (attributes.IsFailure) return Result<ItemPage>.Failure(attributes.Code, attributes.Message, attributes.Detail);
        var filterable = attributes.Value.Where(a => a.IsFilterable).Select(a => a.Key).ToHashSet(StringComparer.Ordinal);
        var filters = new List<AttributeFilter>();
        foreach (var group in query.Filters.GroupBy(f => f.Key, StringComparer.Ordinal))
        {
            if (!filterable.Contains(group.Key))
                return Result<ItemPage>.Failure(BusinessErrorCode.InvalidData, $"No se puede filtrar por «{group.Key}».");
            var values = group.SelectMany(f => f.Values).Select(v => v.Trim()).Where(v => v.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (values.Count > 0) filters.Add(new AttributeFilter(group.Key, values));
        }

        if (query.SortAttributeKey is { } sortKey && !attributes.Value.Any(a => a.Key == sortKey && a.DataType is "Year" or "Number"))
            return Result<ItemPage>.Failure(BusinessErrorCode.InvalidData, "No se puede ordenar por ese atributo.");

        return await PageAsync(query with { Search = string.IsNullOrEmpty(search) ? null : search, Filters = filters }, ct);
    }

    private async Task<Result<ItemPage>> PageAsync(ItemQuery query, CancellationToken ct)
    {
        var rows = await repository.GetItemsPagedAsync(query, ct);
        if (rows.IsFailure) return Result<ItemPage>.Failure(rows.Code, rows.Message, rows.Detail);

        // En una página más allá del final no vienen filas: el total se deduce como 0 (el cliente ya lo conoce).
        var total = rows.Value.Count > 0 ? rows.Value[0].TotalCount : 0;
        return Result<ItemPage>.Success(new ItemPage(rows.Value, query.Page, query.PageSize, total));
    }

    public Task<Result<IReadOnlyList<ItemSummaryDto>>> GetRecommendedAsync(int categoryId, int count, CancellationToken ct) =>
        repository.GetRecommendedAsync(categoryId, Math.Clamp(count, 1, ActionConfig.MaxRecommendCount), ct);

    public Task<Result<IReadOnlyList<ItemSummaryDto>>> GetFeaturedAsync(int categoryId, int max, CancellationToken ct) =>
        CachedAsync(Key($"featured:{categoryId}:{max}"), async () =>
        {
            var page = await repository.GetItemsPagedAsync(new ItemQuery
            {
                CategoryId = categoryId,
                OnlyFeatured = true,
                Sort = ItemSort.Popular,
                PageSize = Math.Clamp(max, 1, ItemQuery.MaxPageSize),
            }, ct);
            return page;
        }, OffersCacheDuration); // llevan el precio de promoción (B2.6)

    public Task<Result<IReadOnlyList<AttributeValueCountDto>>> GetFilterValuesAsync(int categoryId, string attributeKey, CancellationToken ct) =>
        CachedAsync(Key($"values:{categoryId}:{attributeKey}"), () => repository.GetAttributeValuesAsync(categoryId, attributeKey, ct));

    public async Task<Result<ItemDetail?>> GetItemAsync(string categorySlug, string itemSlug, CancellationToken ct)
    {
        var item = await repository.GetItemBySlugAsync(categorySlug, itemSlug, ct);
        if (item.IsFailure) return Result<ItemDetail?>.Failure(item.Code, item.Message, item.Detail);
        if (item.Value is null) return Result<ItemDetail?>.Success(null);

        var values = await repository.GetItemAttributesAsync(item.Value.Id, ct);
        if (values.IsFailure) return Result<ItemDetail?>.Failure(values.Code, values.Message, values.Detail);
        var groups = values.Value
            .GroupBy(v => (v.AttributeId, v.Key, v.Label, v.DataType))
            .Select(g => new ItemAttributeGroup(g.Key.Key, g.Key.Label, g.Key.DataType, g.Select(v => v.Value).ToList()))
            .ToList();
        return Result<ItemDetail?>.Success(new ItemDetail(item.Value, groups));
    }

    /* ===== Escritura (B2.7 usará estos métodos) ===== */

    public async Task<Result<int>> SaveCategoryAsync(CategoryInput input, int? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return Invalid<int>("El nombre es obligatorio.");
        if (!CatalogCodes.GridSizes.Contains(input.GridSize)) return Invalid<int>("Tamaño de grid no válido.");
        var slug = string.IsNullOrWhiteSpace(input.Slug) ? Slug.From(input.Name, 100) : input.Slug.Trim();
        if (!Slug.IsValid(slug) || slug.Length > 100) return Invalid<int>("La dirección (slug) solo admite minúsculas, números y guiones.");

        var saved = await repository.SaveCategoryAsync(input, slug, userId, ct);
        return await AfterSaveAsync(saved, CatalogEvents.CategorySaved, "Category", $"Categoría «{input.Name.Trim()}» guardada.",
            new { input.Name, slug, input.GridSize, input.IsActive }, userId, ct);
    }

    public async Task<Result<int>> SaveAttributeAsync(CategoryAttributeInput input, int? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Label)) return Invalid<int>("La etiqueta es obligatoria.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(input.Key ?? "", "^[a-z0-9_]{1,50}$"))
            return Invalid<int>("La clave solo admite minúsculas, números y guion bajo.");
        if (!CatalogCodes.DataTypes.Contains(input.DataType)) return Invalid<int>("Tipo de dato no válido.");

        if (input.Id is { } id)
        {
            // B2.7: la clave no cambia (los botones la referencian) y no se rompe un botón activo que la usa.
            var attributes = await repository.GetAttributesAsync(input.CategoryId, true, ct);
            if (attributes.IsFailure) return Result<int>.Failure(attributes.Code, attributes.Message, attributes.Detail);
            var current = attributes.Value.FirstOrDefault(a => a.Id == id);
            if (current is null) return Result<int>.Failure(BusinessErrorCode.NotFound, "El atributo no existe en esta categoría.");
            if (current.Key != input.Key) return Invalid<int>("La clave de un atributo no se puede cambiar.");

            var actions = await repository.GetActionsAsync(input.CategoryId, false, ct);
            if (actions.IsFailure) return Result<int>.Failure(actions.Code, actions.Message, actions.Detail);
            var changed = new CategoryAttributeDto
            {
                Id = id, CategoryId = input.CategoryId, Key = input.Key, Label = input.Label, DataType = input.DataType,
                IsFilterable = input.IsFilterable, IsMultiValue = input.IsMultiValue, IsActive = input.IsActive,
            };
            if (AttributeConflict(current, changed, actions.Value, attributes.Value) is { } conflict) return Invalid<int>(conflict);
        }

        var saved = await repository.SaveAttributeAsync(input, userId, ct);
        return await AfterSaveAsync(saved, CatalogEvents.AttributeSaved, "CategoryAttribute", $"Atributo «{input.Label}» guardado.",
            new { input.CategoryId, input.Key, input.DataType, input.IsFilterable, input.IsMultiValue }, userId, ct);
    }

    public async Task<Result<int>> SaveActionAsync(CategoryActionInput input, int? userId, CancellationToken ct)
    {
        var types = await GetActionTypesAsync(ct);
        if (types.IsFailure) return Result<int>.Failure(types.Code, types.Message, types.Detail);
        var type = types.Value.FirstOrDefault(t => t.Code == input.ActionTypeCode);
        if (type is null) return Invalid<int>("Tipo de botón no válido.");

        var attributes = await repository.GetAttributesAsync(input.CategoryId, false, ct);
        if (attributes.IsFailure) return Result<int>.Failure(attributes.Code, attributes.Message, attributes.Detail);
        var problems = ActionConfig.Validate(type.Code, input.Config, attributes.Value);
        if (problems.Count > 0) return Invalid<int>(string.Join(" ", problems));

        var label = string.IsNullOrWhiteSpace(input.Label) ? type.DefaultLabel : input.Label.Trim();
        var icon = string.IsNullOrWhiteSpace(input.Icon) ? type.DefaultIcon : input.Icon.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(icon, "^bi-[a-z0-9-]{1,56}$")) return Invalid<int>("Ícono no válido.");

        var saved = await repository.SaveActionAsync(input, type.Id, label, icon, userId, ct);
        return await AfterSaveAsync(saved, CatalogEvents.ActionSaved, "CategoryAction", $"Botón «{label}» guardado.",
            new { input.CategoryId, type.Code, label, input.IsEnabled, input.Config }, userId, ct);
    }

    public async Task<Result<int>> SaveItemAsync(ItemInput input, int? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return Invalid<int>("El nombre es obligatorio.");
        if (!CatalogCodes.DeliveryTypes.Contains(input.DeliveryType)) return Invalid<int>("Tipo de entrega no válido.");
        if (!input.IsPriceOnRequest && input.Price is null) return Invalid<int>("Indica un precio o marca «Consultar precio».");
        if (input.Price is < 0 or > 99_999_999.99m) return Invalid<int>("El precio no es válido.");
        var slug = string.IsNullOrWhiteSpace(input.Slug) ? Slug.From(input.Name) : input.Slug.Trim();
        if (!Slug.IsValid(slug)) return Invalid<int>("La dirección (slug) solo admite minúsculas, números y guiones.");

        var saved = await repository.SaveItemAsync(input, slug, userId, ct);
        return await AfterSaveAsync(saved, CatalogEvents.ItemSaved, "Item", $"Elemento «{input.Name.Trim()}» guardado.",
            new { input.CategoryId, input.Name, slug, input.Price, input.IsPriceOnRequest, input.IsActive }, userId, ct);
    }

    public async Task<Result> SetItemActiveAsync(int itemId, bool isActive, int? userId, CancellationToken ct)
    {
        var result = await repository.SetItemActiveAsync(itemId, isActive, userId, ct);
        if (result.IsFailure) return result;
        cacheVersion.Invalidate();
        await events.LogAsync(CatalogEvents.ItemActiveChanged, "Item", itemId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            isActive ? "Elemento activado." : "Elemento desactivado.", new { isActive }, userId, ct);
        return Result.Success();
    }

    public Task<Result<string>> SetItemImageAsync(int itemId, Stream content, int? userId, CancellationToken ct) =>
        SetImageAsync(CatalogImageService.ItemsKind, itemId, content, userId,
            (path, c) => repository.SetItemImageAsync(itemId, path, userId, c), ct);

    public Task<Result<string>> SetCategoryImageAsync(int categoryId, Stream content, int? userId, CancellationToken ct) =>
        SetImageAsync(CatalogImageService.CategoriesKind, categoryId, content, userId,
            (path, c) => repository.SetCategoryImageAsync(categoryId, path, userId, c), ct);

    /* ===== Promociones y paquetes (B2.6) ===== */

    public const int MaxBundleSelection = 20;

    public Task<Result<CategoryOffers>> GetOffersAsync(int categoryId, CancellationToken ct) =>
        CachedAsync(Key($"offers:{categoryId}"), async () =>
        {
            var promotions = await repository.GetActivePromotionsAsync(categoryId, ct);
            if (promotions.IsFailure) return Result<CategoryOffers>.Failure(promotions.Code, promotions.Message, promotions.Detail);
            var bundles = await repository.GetActiveBundlesAsync(categoryId, ct);
            if (bundles.IsFailure) return Result<CategoryOffers>.Failure(bundles.Code, bundles.Message, bundles.Detail);
            return Result<CategoryOffers>.Success(new CategoryOffers(promotions.Value, bundles.Value));
        }, OffersCacheDuration);

    public Task<Result<PromotionDto?>> GetHighlightedPromotionAsync(CancellationToken ct) =>
        CachedAsync(Key("promotion:highlighted"), () => repository.GetHighlightedPromotionAsync(ct), OffersCacheDuration);

    public async Task<Result<BundleQuoteDto>> QuoteBundleAsync(int categoryId, string bundleSlug, IReadOnlyList<string> itemSlugs, CancellationToken ct)
    {
        if (!Slug.IsValid(bundleSlug)) return Result<BundleQuoteDto>.Failure(BusinessErrorCode.NotFound, "El paquete no existe.");
        if (itemSlugs.Count is 0 or > MaxBundleSelection || itemSlugs.Any(s => !Slug.IsValid(s)))
            return Invalid<BundleQuoteDto>("Selección no válida.");

        var quote = await repository.QuoteBundleAsync(categoryId, bundleSlug, itemSlugs, ct);
        if (quote.IsFailure) return Result<BundleQuoteDto>.Failure(quote.Code, quote.Message, quote.Detail);
        if (quote.Value is null) return Invalid<BundleQuoteDto>("Selección no válida.");
        return quote.Value.Savings > 0
            ? Result<BundleQuoteDto>.Success(quote.Value)
            : Invalid<BundleQuoteDto>("Con esta selección no ahorras: te conviene comprarlos por separado.");
    }

    public Task<Result<IReadOnlyList<ItemPriceDto>>> GetItemPricesAsync(IReadOnlyList<int> itemIds, CancellationToken ct) =>
        itemIds.Count == 0
            ? Task.FromResult(Result<IReadOnlyList<ItemPriceDto>>.Success([]))
            : repository.GetItemPricesAsync(itemIds.Distinct().ToList(), ct);

    public async Task<Result<int>> SavePromotionAsync(PromotionInput input, int? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return Invalid<int>("El nombre es obligatorio.");
        if (!CatalogCodes.DiscountTypes.Contains(input.DiscountType)) return Invalid<int>("Tipo de descuento no válido.");
        if (!CatalogCodes.OfferScopes.Contains(input.Scope)) return Invalid<int>("Alcance no válido.");
        if (input.DiscountValue <= 0 || (input.DiscountType == "Percent" && input.DiscountValue >= 100))
            return Invalid<int>("El descuento no es válido.");
        if (input.Scope == "Items" && input.ItemIds.Count == 0) return Invalid<int>("Elige los elementos de la promoción.");
        if (input.StartsAt is { } s && input.EndsAt is { } e && e <= s) return Invalid<int>("La vigencia termina antes de empezar.");

        var saved = await repository.SavePromotionAsync(input, userId, ct);
        return await AfterSaveAsync(saved, CatalogEvents.PromotionSaved, "Promotion", $"Promoción «{input.Name.Trim()}» guardada.",
            new { input.CategoryId, input.DiscountType, input.DiscountValue, input.Scope, items = input.ItemIds.Count, input.StartsAt, input.EndsAt, input.IsActive },
            userId, ct);
    }

    public async Task<Result<int>> SaveBundleAsync(BundleInput input, int? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return Invalid<int>("El nombre es obligatorio.");
        if (input.ItemCount is < 2 or > MaxBundleSelection) return Invalid<int>($"Un paquete lleva de 2 a {MaxBundleSelection} elementos.");
        if (input.Price <= 0) return Invalid<int>("El precio no es válido.");
        if (!CatalogCodes.OfferScopes.Contains(input.Scope)) return Invalid<int>("Alcance no válido.");
        if (input.Scope == "Items" && input.ItemIds.Count < input.ItemCount)
            return Invalid<int>("Elige al menos tantos elementos como los que lleva el paquete.");
        if (input.StartsAt is { } s && input.EndsAt is { } e && e <= s) return Invalid<int>("La vigencia termina antes de empezar.");
        var slug = string.IsNullOrWhiteSpace(input.Slug) ? Slug.From(input.Name, 100) : input.Slug.Trim();
        if (!Slug.IsValid(slug) || slug.Length > 100) return Invalid<int>("La dirección (slug) solo admite minúsculas, números y guiones.");

        var saved = await repository.SaveBundleAsync(input, slug, userId, ct);
        return await AfterSaveAsync(saved, CatalogEvents.BundleSaved, "Bundle", $"Paquete «{input.Name.Trim()}» guardado.",
            new { input.CategoryId, slug, input.ItemCount, input.Price, input.Scope, items = input.ItemIds.Count, input.IsActive }, userId, ct);
    }

    /* ===== Administración (B2.7) ===== */

    public Task<Result<IReadOnlyList<CategoryDto>>> GetAdminCategoriesAsync(CancellationToken ct) =>
        repository.GetCategoriesAsync(true, ct);

    public async Task<Result<CategoryView?>> GetAdminCategoryAsync(int categoryId, CancellationToken ct)
    {
        var categories = await repository.GetCategoriesAsync(true, ct);
        if (categories.IsFailure) return Result<CategoryView?>.Failure(categories.Code, categories.Message, categories.Detail);
        var category = categories.Value.FirstOrDefault(c => c.Id == categoryId);
        if (category is null) return Result<CategoryView?>.Success(null);

        var attributes = await repository.GetAttributesAsync(categoryId, true, ct);
        if (attributes.IsFailure) return Result<CategoryView?>.Failure(attributes.Code, attributes.Message, attributes.Detail);
        var actions = await repository.GetActionsAsync(categoryId, false, ct);
        if (actions.IsFailure) return Result<CategoryView?>.Failure(actions.Code, actions.Message, actions.Detail);
        return Result<CategoryView?>.Success(new CategoryView(category, attributes.Value, actions.Value));
    }

    public async Task<Result<bool>> MoveAsync(CatalogOrderable kind, int categoryId, int id, int direction, int? userId, CancellationToken ct)
    {
        if (direction is not (-1 or 1)) return Invalid<bool>("Dirección no válida.");
        if (kind is CatalogOrderable.Item or CatalogOrderable.Promotion) return Invalid<bool>("Los elementos y las promociones no tienen orden propio.");
        if (kind != CatalogOrderable.Category && await BelongsAsync(kind, categoryId, id, ct) is { } missing)
            return Result<bool>.Failure(missing.Code, missing.Message, missing.Detail);

        var moved = await repository.MoveAsync(kind, id, direction, userId, ct);
        if (moved.IsFailure || !moved.Value) return moved;
        cacheVersion.Invalidate();
        await events.LogAsync(CatalogEvents.OrderChanged, kind.ToString(), id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            direction < 0 ? "Subió en el orden." : "Bajó en el orden.", new { categoryId, direction }, userId, ct);
        return moved;
    }

    public async Task<Result> SetActiveAsync(CatalogOrderable kind, int categoryId, int id, bool isActive, int? userId, CancellationToken ct)
    {
        if (kind == CatalogOrderable.Category) categoryId = id;
        var view = await GetAdminCategoryAsync(categoryId, ct);
        if (view.IsFailure) return Result.Failure(view.Code, view.Message, view.Detail);
        if (view.Value is null) return Result.Failure(BusinessErrorCode.NotFound, "La categoría no existe.");

        string name;
        switch (kind)
        {
            case CatalogOrderable.Attribute:
                var attribute = view.Value.Attributes.FirstOrDefault(a => a.Id == id);
                if (attribute is null) return Result.Failure(BusinessErrorCode.NotFound, "El atributo no existe en esta categoría.");
                if (!isActive && AttributeConflict(attribute, null, view.Value.Actions, view.Value.Attributes) is { } conflict)
                    return Result.Failure(BusinessErrorCode.InvalidData, conflict);
                name = $"Atributo «{attribute.Label}»";
                break;
            case CatalogOrderable.Action:
                var action = view.Value.Actions.FirstOrDefault(a => a.Id == id);
                if (action is null) return Result.Failure(BusinessErrorCode.NotFound, "El botón no existe en esta categoría.");
                if (isActive && ActionConfig.Validate(action.ActionTypeCode, action.Config, view.Value.Attributes) is { Count: > 0 } problems)
                    return Result.Failure(BusinessErrorCode.InvalidData, $"Configura el botón «{action.Label}» antes de activarlo: {string.Join(" ", problems)}");
                name = $"Botón «{action.Label}»";
                break;
            case CatalogOrderable.Item:
                var item = await repository.GetItemByIdAsync(id, ct);
                if (item.IsFailure) return Result.Failure(item.Code, item.Message, item.Detail);
                if (item.Value is null || item.Value.CategoryId != categoryId) return Result.Failure(BusinessErrorCode.NotFound, "El elemento no existe en esta categoría.");
                name = $"Elemento «{item.Value.Name}»";
                break;
            case CatalogOrderable.Promotion:
                var promotion = await GetAdminPromotionAsync(categoryId, id, ct);
                if (promotion.IsFailure) return Result.Failure(promotion.Code, promotion.Message, promotion.Detail);
                if (promotion.Value is null) return Result.Failure(BusinessErrorCode.NotFound, "La promoción no existe en esta categoría.");
                name = $"Promoción «{promotion.Value.Name}»";
                break;
            case CatalogOrderable.Bundle:
                var bundle = await GetAdminBundleAsync(categoryId, id, ct);
                if (bundle.IsFailure) return Result.Failure(bundle.Code, bundle.Message, bundle.Detail);
                if (bundle.Value is null) return Result.Failure(BusinessErrorCode.NotFound, "El paquete no existe en esta categoría.");
                name = $"Paquete «{bundle.Value.Name}»";
                break;
            default:
                name = $"Categoría «{view.Value.Category.Name}»";
                break;
        }

        var saved = await repository.SetActiveAsync(kind, id, isActive, userId, ct);
        if (saved.IsFailure) return Result.Failure(saved.Code, saved.Message, saved.Detail);
        cacheVersion.Invalidate();
        await events.LogAsync(CatalogEvents.ActiveChanged, kind.ToString(), id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            $"{name} {(kind is CatalogOrderable.Category or CatalogOrderable.Promotion ? (isActive ? "activada" : "desactivada") : (isActive ? "activado" : "desactivado"))}.",
            new { categoryId, isActive }, userId, ct);
        return Result.Success();
    }

    /// <summary>
    /// Si cambiar (<paramref name="changed"/>) o desactivar (changed null) un atributo deja inválido un botón activo que lo usa,
    /// devuelve el motivo; si no, null.
    /// </summary>
    public static string? AttributeConflict(CategoryAttributeDto current, CategoryAttributeDto? changed,
        IReadOnlyList<CategoryActionDto> actions, IReadOnlyList<CategoryAttributeDto> attributes)
    {
        var after = attributes.Where(a => a.Id != current.Id).ToList();
        if (changed is { IsActive: true }) after.Add(changed);
        foreach (var action in actions.Where(a => a.IsEnabled))
        {
            if (!ActionConfig.TryParse(action.Config, out var config) || config.Attribute != current.Key) continue;
            if (ActionConfig.Validate(action.ActionTypeCode, action.Config, after).Count > 0)
                return $"El botón «{action.Label}» usa este atributo. Desactiva o cambia ese botón primero.";
        }

        return null;
    }

    private async Task<Result?> BelongsAsync(CatalogOrderable kind, int categoryId, int id, CancellationToken ct)
    {
        if (kind == CatalogOrderable.Bundle)
        {
            var bundle = await GetAdminBundleAsync(categoryId, id, ct);
            if (bundle.IsFailure) return Result.Failure(bundle.Code, bundle.Message, bundle.Detail);
            return bundle.Value is null ? Result.Failure(BusinessErrorCode.NotFound, "El paquete no existe en esta categoría.") : null;
        }

        if (kind == CatalogOrderable.Attribute)
        {
            var attributes = await repository.GetAttributesAsync(categoryId, true, ct);
            if (attributes.IsFailure) return Result.Failure(attributes.Code, attributes.Message, attributes.Detail);
            return attributes.Value.Any(a => a.Id == id) ? null : Result.Failure(BusinessErrorCode.NotFound, "El atributo no existe en esta categoría.");
        }

        var actions = await repository.GetActionsAsync(categoryId, false, ct);
        if (actions.IsFailure) return Result.Failure(actions.Code, actions.Message, actions.Detail);
        return actions.Value.Any(a => a.Id == id) ? null : Result.Failure(BusinessErrorCode.NotFound, "El botón no existe en esta categoría.");
    }

    /* ===== Administración: elementos, promociones y paquetes (B2.7, entrega 2) ===== */

    public async Task<Result<AdminItemPage>> GetAdminItemsAsync(AdminItemQuery query, CancellationToken ct)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > ItemQuery.MaxPageSize || !AdminItemQuery.Statuses.Contains(query.Status)
            || (query.Filter is not null && !AdminItemQuery.Filters.Contains(query.Filter)))
            return Invalid<AdminItemPage>("Parámetros de la lista no válidos.");
        var search = query.Search?.Trim();
        if (search is { Length: > ItemQuery.MaxSearchLength }) search = search[..ItemQuery.MaxSearchLength];

        var rows = await repository.GetAdminItemsAsync(query with { Search = string.IsNullOrEmpty(search) ? null : search }, ct);
        if (rows.IsFailure) return Result<AdminItemPage>.Failure(rows.Code, rows.Message, rows.Detail);
        var total = rows.Value.Count > 0 ? rows.Value[0].TotalCount : 0;
        return Result<AdminItemPage>.Success(new AdminItemPage(rows.Value, total, query.Page, query.PageSize));
    }

    public async Task<Result<AdminItemView?>> GetAdminItemAsync(int categoryId, int itemId, CancellationToken ct)
    {
        var item = await repository.GetItemByIdAsync(itemId, ct);
        if (item.IsFailure) return Result<AdminItemView?>.Failure(item.Code, item.Message, item.Detail);
        if (item.Value is null || item.Value.CategoryId != categoryId) return Result<AdminItemView?>.Success(null);
        var values = await repository.GetItemAttributesAsync(itemId, ct);
        if (values.IsFailure) return Result<AdminItemView?>.Failure(values.Code, values.Message, values.Detail);
        return Result<AdminItemView?>.Success(new AdminItemView(item.Value, values.Value));
    }

    public Task<Result<IReadOnlyList<ItemPickDto>>> GetItemPickListAsync(int categoryId, CancellationToken ct) =>
        repository.GetItemPickListAsync(categoryId, ct);

    public Task<Result<IReadOnlyList<AttributeSuggestionDto>>> GetAttributeSuggestionsAsync(int categoryId, CancellationToken ct) =>
        repository.GetAttributeSuggestionsAsync(categoryId, ct);

    public Task<Result<IReadOnlyList<PromotionDto>>> GetAdminPromotionsAsync(int categoryId, CancellationToken ct) =>
        repository.GetAdminPromotionsAsync(categoryId, ct);

    public async Task<Result<PromotionDto?>> GetAdminPromotionAsync(int categoryId, int id, CancellationToken ct)
    {
        var promotion = await repository.GetPromotionByIdAsync(id, ct);
        if (promotion.IsFailure) return promotion;
        return Result<PromotionDto?>.Success(promotion.Value?.CategoryId == categoryId ? promotion.Value : null);
    }

    public Task<Result<IReadOnlyList<BundleDto>>> GetAdminBundlesAsync(int categoryId, CancellationToken ct) =>
        repository.GetAdminBundlesAsync(categoryId, ct);

    public async Task<Result<BundleDto?>> GetAdminBundleAsync(int categoryId, int id, CancellationToken ct)
    {
        var bundle = await repository.GetBundleByIdAsync(id, ct);
        if (bundle.IsFailure) return bundle;
        return Result<BundleDto?>.Success(bundle.Value?.CategoryId == categoryId ? bundle.Value : null);
    }

    /* ===== Apoyo ===== */

    private async Task<Result<string>> SetImageAsync(string kind, int ownerId, Stream content, int? userId,
        Func<string?, CancellationToken, Task<Result<string?>>> assign, CancellationToken ct)
    {
        var saved = await images.SaveAsync(content, kind, ownerId, ct);
        if (saved.IsFailure) return saved;

        var previous = await assign(saved.Value, ct);
        if (previous.IsFailure)
        {
            images.Delete(saved.Value); // no existe el dueño: no dejar archivos huérfanos
            return Result<string>.Failure(previous.Code, previous.Message, previous.Detail);
        }

        images.Delete(previous.Value);
        cacheVersion.Invalidate();
        await events.LogAsync(CatalogEvents.ImageChanged, kind, ownerId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "Imagen actualizada.", new { imagePath = saved.Value, previous = previous.Value }, userId, ct);
        return saved;
    }

    private async Task<Result<int>> AfterSaveAsync(Result<int> saved, string eventType, string entity, string description,
        object data, int? userId, CancellationToken ct)
    {
        if (saved.IsFailure) return saved;
        cacheVersion.Invalidate();
        await events.LogAsync(eventType, entity, saved.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), description, data, userId, ct);
        return saved;
    }

    /// <summary>Cachea solo resultados correctos (un error de BD no se queda en caché).</summary>
    private async Task<Result<T>> CachedAsync<T>(string key, Func<Task<Result<T>>> load, TimeSpan? duration = null)
    {
        if (cache.TryGetValue(key, out Result<T>? cached) && cached is not null) return cached;
        var result = await load();
        var keep = duration ?? CacheDuration;
        if (result.IsSuccess && keep > TimeSpan.Zero) cache.Set(key, result, keep);
        return result;
    }

    private static Result<T> Invalid<T>(string message) => Result<T>.Failure(BusinessErrorCode.InvalidData, message);
}
