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
        });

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
    private async Task<Result<T>> CachedAsync<T>(string key, Func<Task<Result<T>>> load)
    {
        if (cache.TryGetValue(key, out Result<T>? cached) && cached is not null) return cached;
        var result = await load();
        if (result.IsSuccess && CacheDuration > TimeSpan.Zero) cache.Set(key, result, CacheDuration);
        return result;
    }

    private static Result<T> Invalid<T>(string message) => Result<T>.Failure(BusinessErrorCode.InvalidData, message);
}
