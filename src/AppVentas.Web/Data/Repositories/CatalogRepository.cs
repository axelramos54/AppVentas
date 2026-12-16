using System.Text.Json;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a los SPs del esquema catalog. F2/B2.1.</summary>
public interface ICatalogRepository
{
    Task<Result<IReadOnlyList<ActionTypeDto>>> GetActionTypesAsync(CancellationToken ct);
    Task<Result<IReadOnlyList<CategoryDto>>> GetCategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<Result<IReadOnlyList<CategoryAttributeDto>>> GetAttributesAsync(int categoryId, bool includeInactive, CancellationToken ct);
    Task<Result<IReadOnlyList<AttributeValueCountDto>>> GetAttributeValuesAsync(int categoryId, string attributeKey, CancellationToken ct);
    Task<Result<IReadOnlyList<CategoryActionDto>>> GetActionsAsync(int categoryId, bool onlyEnabled, CancellationToken ct);
    Task<Result<IReadOnlyList<ItemSummaryDto>>> GetItemsPagedAsync(ItemQuery query, CancellationToken ct);
    Task<Result<IReadOnlyList<ItemSummaryDto>>> GetRecommendedAsync(int categoryId, int count, CancellationToken ct);
    Task<Result<ItemDetailDto?>> GetItemBySlugAsync(string categorySlug, string itemSlug, CancellationToken ct);
    Task<Result<ItemDetailDto?>> GetItemByIdAsync(int id, CancellationToken ct);
    Task<Result<IReadOnlyList<ItemAttributeValueDto>>> GetItemAttributesAsync(int itemId, CancellationToken ct);

    Task<Result<int>> SaveCategoryAsync(CategoryInput input, string slug, int? userId, CancellationToken ct);
    Task<Result<string?>> SetCategoryImageAsync(int id, string? imagePath, int? userId, CancellationToken ct);
    Task<Result<int>> SaveAttributeAsync(CategoryAttributeInput input, int? userId, CancellationToken ct);
    Task<Result<int>> SaveActionAsync(CategoryActionInput input, int actionTypeId, string label, string icon, int? userId, CancellationToken ct);
    Task<Result<int>> SaveItemAsync(ItemInput input, string slug, int? userId, CancellationToken ct);
    Task<Result<string?>> SetItemImageAsync(int id, string? imagePath, int? userId, CancellationToken ct);
    Task<Result<int>> SetItemActiveAsync(int id, bool isActive, int? userId, CancellationToken ct);
    Task<Result<int>> DeleteDevCategoryAsync(int categoryId, CancellationToken ct);
}

public sealed class CatalogRepository(ISqlConnectionFactory connectionFactory)
    : RepositoryBase(connectionFactory), ICatalogRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>[{"key":"genre","values":["Drama"]}] o null si no hay filtros.</summary>
    public static string? FiltersJson(IReadOnlyList<AttributeFilter> filters) =>
        filters.Count == 0 ? null : JsonSerializer.Serialize(filters.Select(f => new { key = f.Key, values = f.Values }), Json);

    public Task<Result<IReadOnlyList<ActionTypeDto>>> GetActionTypesAsync(CancellationToken ct) =>
        QueryAsync<ActionTypeDto>("catalog.usp_ActionTypes_GetAll", null, ct);

    public Task<Result<IReadOnlyList<CategoryDto>>> GetCategoriesAsync(bool includeInactive, CancellationToken ct) =>
        QueryAsync<CategoryDto>("catalog.usp_Categories_GetAll", new { IncludeInactive = includeInactive }, ct);

    public Task<Result<IReadOnlyList<CategoryAttributeDto>>> GetAttributesAsync(int categoryId, bool includeInactive, CancellationToken ct) =>
        QueryAsync<CategoryAttributeDto>("catalog.usp_CategoryAttributes_GetByCategory",
            new { CategoryId = categoryId, IncludeInactive = includeInactive }, ct);

    public Task<Result<IReadOnlyList<AttributeValueCountDto>>> GetAttributeValuesAsync(int categoryId, string attributeKey, CancellationToken ct) =>
        QueryAsync<AttributeValueCountDto>("catalog.usp_CategoryAttributes_GetValues",
            new { CategoryId = categoryId, AttributeKey = attributeKey }, ct);

    public Task<Result<IReadOnlyList<CategoryActionDto>>> GetActionsAsync(int categoryId, bool onlyEnabled, CancellationToken ct) =>
        QueryAsync<CategoryActionDto>("catalog.usp_CategoryActions_GetByCategory",
            new { CategoryId = categoryId, OnlyEnabled = onlyEnabled }, ct);

    public Task<Result<IReadOnlyList<ItemSummaryDto>>> GetItemsPagedAsync(ItemQuery query, CancellationToken ct) =>
        QueryAsync<ItemSummaryDto>("catalog.usp_Items_GetPaged", new
        {
            query.CategoryId,
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            Filters = FiltersJson(query.Filters),
            query.OnlyCollections,
            query.OnlyFeatured,
            Sort = query.Sort.ToString(),
            query.SortAttributeKey,
            query.Page,
            query.PageSize,
        }, ct);

    public Task<Result<IReadOnlyList<ItemSummaryDto>>> GetRecommendedAsync(int categoryId, int count, CancellationToken ct) =>
        QueryAsync<ItemSummaryDto>("catalog.usp_Items_GetRecommended", new { CategoryId = categoryId, Count = count }, ct);

    public Task<Result<ItemDetailDto?>> GetItemBySlugAsync(string categorySlug, string itemSlug, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<ItemDetailDto>("catalog.usp_Items_GetBySlug",
            new { CategorySlug = categorySlug, ItemSlug = itemSlug }, ct);

    public Task<Result<ItemDetailDto?>> GetItemByIdAsync(int id, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<ItemDetailDto>("catalog.usp_Items_GetById", new { Id = id }, ct);

    public Task<Result<IReadOnlyList<ItemAttributeValueDto>>> GetItemAttributesAsync(int itemId, CancellationToken ct) =>
        QueryAsync<ItemAttributeValueDto>("catalog.usp_ItemAttributeValues_GetByItem", new { ItemId = itemId }, ct);

    public Task<Result<int>> SaveCategoryAsync(CategoryInput input, string slug, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("catalog.usp_Categories_Save", new
        {
            input.Id,
            Name = input.Name.Trim(),
            Slug = slug,
            input.Description,
            input.SortOrder,
            input.GridSize,
            input.IsActive,
            UserId = userId,
        }, ct);

    public Task<Result<string?>> SetCategoryImageAsync(int id, string? imagePath, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<string>("catalog.usp_Categories_SetImage", new { Id = id, ImagePath = imagePath, UserId = userId }, ct);

    public Task<Result<int>> SaveAttributeAsync(CategoryAttributeInput input, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("catalog.usp_CategoryAttributes_Save", new
        {
            input.Id,
            input.CategoryId,
            input.Key,
            input.Label,
            input.DataType,
            input.IsFilterable,
            input.IsMultiValue,
            input.SortOrder,
            input.IsActive,
            UserId = userId,
        }, ct);

    public Task<Result<int>> SaveActionAsync(CategoryActionInput input, int actionTypeId, string label, string icon, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("catalog.usp_CategoryActions_Save", new
        {
            input.Id,
            input.CategoryId,
            ActionTypeId = actionTypeId,
            Label = label,
            Icon = icon,
            input.IsEnabled,
            input.SortOrder,
            Config = string.IsNullOrWhiteSpace(input.Config) ? null : input.Config,
            UserId = userId,
        }, ct);

    public Task<Result<int>> SaveItemAsync(ItemInput input, string slug, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("catalog.usp_Items_Save", new
        {
            input.Id,
            input.CategoryId,
            Name = input.Name.Trim(),
            Slug = slug,
            input.ShortDescription,
            input.Description,
            Price = input.IsPriceOnRequest ? null : input.Price,
            input.IsPriceOnRequest,
            input.DeliveryType,
            input.IsCollection,
            input.IsFeatured,
            input.IsActive,
            AttributeValues = FiltersJson(input.AttributeValues),
            UserId = userId,
        }, ct);

    public Task<Result<string?>> SetItemImageAsync(int id, string? imagePath, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<string>("catalog.usp_Items_SetImage", new { Id = id, ImagePath = imagePath, UserId = userId }, ct);

    public Task<Result<int>> SetItemActiveAsync(int id, bool isActive, int? userId, CancellationToken ct) =>
        ExecuteAsync("catalog.usp_Items_SetActive", new { Id = id, IsActive = isActive, UserId = userId }, ct);

    public Task<Result<int>> DeleteDevCategoryAsync(int categoryId, CancellationToken ct) =>
        ExecuteAsync("catalog.usp_Catalog_DeleteDev", new { CategoryId = categoryId }, ct);
}
