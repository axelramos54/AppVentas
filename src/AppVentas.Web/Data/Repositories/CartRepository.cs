using System.Text.Json;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;
using Dapper;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a datos del carrito (sales.usp_Cart_*), solo por SPs. F3/B3.2.</summary>
public interface ICartRepository
{
    Task<Result<CartContents>> GetAsync(CartOwner owner, CancellationToken ct);
    Task<Result<CartSummary>> GetSummaryAsync(CartOwner owner, CancellationToken ct);
    Task<Result<CartAddedRow?>> AddItemAsync(CartOwner owner, int itemId, CancellationToken ct);
    Task<Result<CartBundleAdded>> AddBundleAsync(CartOwner owner, int categoryId, string bundleSlug, IReadOnlyList<string> itemSlugs, int? replaceCartItemId, CancellationToken ct);
    Task<Result<int>> RemoveLineAsync(CartOwner owner, int cartItemId, CancellationToken ct);
    Task<Result<int?>> MergeAsync(Guid anonymousId, int userId, CancellationToken ct);
    Task<Result<int?>> RemoveLinesAsync(CartOwner owner, IReadOnlyList<int> cartItemIds, CancellationToken ct); // B3.3
}

public sealed class CartRepository(ISqlConnectionFactory connectionFactory) : RepositoryBase(connectionFactory), ICartRepository
{
    public Task<Result<CartContents>> GetAsync(CartOwner owner, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Cart_Get", Owner(owner), async grid =>
            new CartContents((await grid.ReadAsync<CartLineDto>()).AsList(), (await grid.ReadAsync<CartComponentDto>()).AsList()), ct);

    public Task<Result<CartSummary>> GetSummaryAsync(CartOwner owner, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Cart_GetSummary", Owner(owner), async grid =>
            CartSummary.From((await grid.ReadAsync<CartSummaryLineDto>()).AsList(), (await grid.ReadAsync<CartSummaryComponentDto>()).AsList()), ct);

    public Task<Result<CartAddedRow?>> AddItemAsync(CartOwner owner, int itemId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<CartAddedRow>("sales.usp_Cart_AddItem",
            new { owner.AnonymousId, owner.UserId, ItemId = itemId }, ct);

    public Task<Result<CartBundleAdded>> AddBundleAsync(CartOwner owner, int categoryId, string bundleSlug, IReadOnlyList<string> itemSlugs,
        int? replaceCartItemId, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Cart_AddBundle", new
        {
            owner.AnonymousId,
            owner.UserId,
            CategoryId = categoryId,
            BundleSlug = bundleSlug,
            ItemSlugs = JsonSerializer.Serialize(itemSlugs),
            ReplaceCartItemId = replaceCartItemId,
        }, async grid => new CartBundleAdded(await grid.ReadSingleAsync<int>(), (await grid.ReadAsync<string>()).AsList()), ct);

    public Task<Result<int>> RemoveLineAsync(CartOwner owner, int cartItemId, CancellationToken ct) =>
        ExecuteAsync("sales.usp_Cart_RemoveLine", new { owner.AnonymousId, owner.UserId, CartItemId = cartItemId }, ct);

    public Task<Result<int?>> MergeAsync(Guid anonymousId, int userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int?>("sales.usp_Cart_Merge", new { AnonymousId = anonymousId, UserId = userId }, ct);

    public Task<Result<int?>> RemoveLinesAsync(CartOwner owner, IReadOnlyList<int> cartItemIds, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int?>("sales.usp_Cart_RemoveLines",
            new { owner.AnonymousId, owner.UserId, CartItemIds = JsonSerializer.Serialize(cartItemIds) }, ct);

    private static object Owner(CartOwner owner) => new { owner.AnonymousId, owner.UserId };
}
