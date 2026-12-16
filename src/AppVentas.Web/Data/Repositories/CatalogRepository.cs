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

    // B2.7 · administración de elementos, promociones y paquetes
    Task<Result<IReadOnlyList<AdminItemDto>>> GetAdminItemsAsync(AdminItemQuery query, CancellationToken ct);
    Task<Result<IReadOnlyList<ItemPickDto>>> GetItemPickListAsync(int categoryId, CancellationToken ct);
    Task<Result<IReadOnlyList<AttributeSuggestionDto>>> GetAttributeSuggestionsAsync(int categoryId, CancellationToken ct);
    Task<Result<IReadOnlyList<PromotionDto>>> GetAdminPromotionsAsync(int categoryId, CancellationToken ct);
    Task<Result<PromotionDto?>> GetPromotionByIdAsync(int id, CancellationToken ct);
    Task<Result<IReadOnlyList<BundleDto>>> GetAdminBundlesAsync(int categoryId, CancellationToken ct);
    Task<Result<BundleDto?>> GetBundleByIdAsync(int id, CancellationToken ct);

    // B2.7 · administración: mover y activar sin abrir el formulario
    Task<Result<bool>> MoveAsync(CatalogOrderable kind, int id, int direction, int? userId, CancellationToken ct);
    Task<Result<int>> SetActiveAsync(CatalogOrderable kind, int id, bool isActive, int? userId, CancellationToken ct);

    // B2.6 · promociones y paquetes
    Task<Result<IReadOnlyList<PromotionDto>>> GetActivePromotionsAsync(int categoryId, CancellationToken ct);
    Task<Result<PromotionDto?>> GetHighlightedPromotionAsync(CancellationToken ct);
    Task<Result<IReadOnlyList<BundleDto>>> GetActiveBundlesAsync(int categoryId, CancellationToken ct);
    Task<Result<BundleQuoteDto?>> QuoteBundleAsync(int categoryId, string bundleSlug, IReadOnlyList<string> itemSlugs, CancellationToken ct);
    Task<Result<IReadOnlyList<ItemPriceDto>>> GetItemPricesAsync(IReadOnlyList<int> itemIds, CancellationToken ct);
    Task<Result<int>> SavePromotionAsync(PromotionInput input, int? userId, CancellationToken ct);
    Task<Result<int>> SaveBundleAsync(BundleInput input, string slug, int? userId, CancellationToken ct);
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
            query.OnlyPromotions,
            BundleSlug = string.IsNullOrWhiteSpace(query.BundleSlug) ? null : query.BundleSlug,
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
            input.RowVersion,
            UserId = userId,
        }, ct);

    public Task<Result<bool>> MoveAsync(CatalogOrderable kind, int id, int direction, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<bool>(kind switch
        {
            CatalogOrderable.Category => "catalog.usp_Categories_Move",
            CatalogOrderable.Attribute => "catalog.usp_CategoryAttributes_Move",
            CatalogOrderable.Bundle => "catalog.usp_Bundles_Move",
            CatalogOrderable.Action => "catalog.usp_CategoryActions_Move",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No se puede mover."),
        }, new { Id = id, Direction = (short)Math.Sign(direction), UserId = userId }, ct);

    public Task<Result<int>> SetActiveAsync(CatalogOrderable kind, int id, bool isActive, int? userId, CancellationToken ct) => kind switch
    {
        CatalogOrderable.Action => QuerySingleOrDefaultAsync<int>("catalog.usp_CategoryActions_SetEnabled", new { Id = id, IsEnabled = isActive, UserId = userId }, ct),
        CatalogOrderable.Item => ExecuteAsync("catalog.usp_Items_SetActive", new { Id = id, IsActive = isActive, UserId = userId }, ct),
        _ => QuerySingleOrDefaultAsync<int>(kind switch
        {
            CatalogOrderable.Category => "catalog.usp_Categories_SetActive",
            CatalogOrderable.Attribute => "catalog.usp_CategoryAttributes_SetActive",
            CatalogOrderable.Promotion => "catalog.usp_Promotions_SetActive",
            _ => "catalog.usp_Bundles_SetActive",
        }, new { Id = id, IsActive = isActive, UserId = userId }, ct),
    };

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
            input.RowVersion,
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
            input.RowVersion,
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
            input.RowVersion,
            UserId = userId,
        }, ct);

    public Task<Result<string?>> SetItemImageAsync(int id, string? imagePath, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<string>("catalog.usp_Items_SetImage", new { Id = id, ImagePath = imagePath, UserId = userId }, ct);

    public Task<Result<int>> SetItemActiveAsync(int id, bool isActive, int? userId, CancellationToken ct) =>
        ExecuteAsync("catalog.usp_Items_SetActive", new { Id = id, IsActive = isActive, UserId = userId }, ct);

    public Task<Result<int>> DeleteDevCategoryAsync(int categoryId, CancellationToken ct) =>
        ExecuteAsync("catalog.usp_Catalog_DeleteDev", new { CategoryId = categoryId }, ct);
    /* ===== B2.6 · promociones y paquetes ===== */

    public Task<Result<IReadOnlyList<PromotionDto>>> GetActivePromotionsAsync(int categoryId, CancellationToken ct) =>
        QueryAsync<PromotionDto>("catalog.usp_Promotions_GetActiveByCategory", new { CategoryId = categoryId }, ct);

    public Task<Result<PromotionDto?>> GetHighlightedPromotionAsync(CancellationToken ct) =>
        QuerySingleOrDefaultAsync<PromotionDto>("catalog.usp_Promotions_GetHighlighted", null, ct);

    public Task<Result<IReadOnlyList<BundleDto>>> GetActiveBundlesAsync(int categoryId, CancellationToken ct) =>
        QueryAsync<BundleDto>("catalog.usp_Bundles_GetActiveByCategory", new { CategoryId = categoryId }, ct);

    public Task<Result<BundleQuoteDto?>> QuoteBundleAsync(int categoryId, string bundleSlug, IReadOnlyList<string> itemSlugs, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<BundleQuoteDto>("catalog.usp_Bundles_Quote", new
        {
            CategoryId = categoryId,
            BundleSlug = bundleSlug,
            ItemSlugs = JsonSerializer.Serialize(itemSlugs, Json),
        }, ct);

    public Task<Result<IReadOnlyList<ItemPriceDto>>> GetItemPricesAsync(IReadOnlyList<int> itemIds, CancellationToken ct) =>
        QueryAsync<ItemPriceDto>("catalog.usp_Items_GetPrices", new { ItemIds = JsonSerializer.Serialize(itemIds, Json) }, ct);

    public Task<Result<int>> SavePromotionAsync(PromotionInput input, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("catalog.usp_Promotions_Save", new
        {
            input.Id,
            input.CategoryId,
            Name = input.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            input.DiscountType,
            input.DiscountValue,
            input.Scope,
            input.StartsAt,
            input.EndsAt,
            input.ThemeKey,
            input.IsActive,
            ItemIds = input.Scope == "Items" ? JsonSerializer.Serialize(input.ItemIds, Json) : null,
            input.RowVersion,
            UserId = userId,
        }, ct);

    public Task<Result<int>> SaveBundleAsync(BundleInput input, string slug, int? userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("catalog.usp_Bundles_Save", new
        {
            input.Id,
            input.CategoryId,
            Name = input.Name.Trim(),
            Slug = slug,
            Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim(),
            input.ItemCount,
            input.Price,
            input.Scope,
            input.StartsAt,
            input.EndsAt,
            input.SortOrder,
            input.IsActive,
            ItemIds = input.Scope == "Items" ? JsonSerializer.Serialize(input.ItemIds, Json) : null,
            input.RowVersion,
            UserId = userId,
        }, ct);

    /* ===== B2.7 · administración de elementos, promociones y paquetes ===== */

    public Task<Result<IReadOnlyList<AdminItemDto>>> GetAdminItemsAsync(AdminItemQuery query, CancellationToken ct) =>
        QueryAsync<AdminItemDto>("catalog.usp_Items_GetAdminPaged", new
        {
            query.CategoryId,
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            query.Status,
            query.Filter,
            query.Page,
            query.PageSize,
        }, ct);

    public Task<Result<IReadOnlyList<ItemPickDto>>> GetItemPickListAsync(int categoryId, CancellationToken ct) =>
        QueryAsync<ItemPickDto>("catalog.usp_Items_GetPickList", new { CategoryId = categoryId }, ct);

    public Task<Result<IReadOnlyList<AttributeSuggestionDto>>> GetAttributeSuggestionsAsync(int categoryId, CancellationToken ct) =>
        QueryAsync<AttributeSuggestionDto>("catalog.usp_ItemAttributeValues_GetSuggestions", new { CategoryId = categoryId }, ct);

    public Task<Result<IReadOnlyList<PromotionDto>>> GetAdminPromotionsAsync(int categoryId, CancellationToken ct) =>
        QueryAsync<PromotionDto>("catalog.usp_Promotions_GetAdminByCategory", new { CategoryId = categoryId }, ct);

    public Task<Result<PromotionDto?>> GetPromotionByIdAsync(int id, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<PromotionDto>("catalog.usp_Promotions_GetById", new { Id = id }, ct);

    public Task<Result<IReadOnlyList<BundleDto>>> GetAdminBundlesAsync(int categoryId, CancellationToken ct) =>
        QueryAsync<BundleDto>("catalog.usp_Bundles_GetAdminByCategory", new { CategoryId = categoryId }, ct);

    public Task<Result<BundleDto?>> GetBundleByIdAsync(int id, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<BundleDto>("catalog.usp_Bundles_GetById", new { Id = id }, ct);
}
