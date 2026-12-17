using Dapper;
using System.Text.Json;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a datos de ventas (esquema sales), solo por SPs. F3/B3.1.</summary>
public interface ISalesRepository
{
    Task<Result<OrderStateMachine>> GetStateMachineAsync(CancellationToken ct);
    Task<Result<OrderCreatedRow?>> CreateOrderAsync(string code, byte[] accessTokenHash, OrderCreateInput input, string phone, CancellationToken ct);
    Task<Result<OrderDetail?>> GetOrderByIdAsync(int orderId, CancellationToken ct);
    Task<Result<OrderDetail?>> GetOrderByTokenAsync(string code, byte[] accessTokenHash, CancellationToken ct);
    Task<Result<string?>> ChangeStatusAsync(int orderId, string toStatus, string? comment, int? userId, string source, byte[]? rowVersion, CancellationToken ct);
    Task<Result<int>> AddReceiptAsync(int orderId, ReceiptInput receipt, int? userId, CancellationToken ct);
    Task<Result<int>> SaveDeliveryAsync(int orderItemId, string deliveryType, string value, bool isProtected, string? fileName, int? userId, CancellationToken ct, long? sizeBytes = null);
    Task<Result> SetAccessTokenAsync(int orderId, byte[] accessTokenHash, int? userId, CancellationToken ct);
    Task<Result<IReadOnlyList<RecentOrderDto>>> GetRecentAsync(IReadOnlyList<(string Code, byte[] Hash)> tickets, CancellationToken ct); // B3.3

    // B3.4: admin
    Task<Result<OrderSearchPage>> SearchAsync(OrderSearchQuery query, DateTime overdueUtc, CancellationToken ct);
    Task<Result<int?>> FindIdByCodeAsync(string code, CancellationToken ct);
    Task<Result<OrderAdminExtras>> GetAdminExtrasAsync(int orderId, CancellationToken ct);

    /// <summary>Datos del aviso de un pedido (por pedido o por línea) y el contador «Por atender» (B3.5).</summary>
    Task<Result<OrderNoticeData>> GetNoticeAsync(int? orderId, int? orderItemId, CancellationToken ct);

    // B3.6: entrega al cliente
    Task<Result<IReadOnlyList<DeliveryFileCandidateDto>>> GetFileCandidatesAsync(CancellationToken ct);
    Task<Result<bool>> MarkFileExpiredAsync(int deliveryId, CancellationToken ct);
    Task<Result<IReadOnlyList<CustomerActivityDto>>> GetCustomerActivityAsync(int orderId, CancellationToken ct);
}

public sealed class SalesRepository(ISqlConnectionFactory connectionFactory) : RepositoryBase(connectionFactory), ISalesRepository
{
    public Task<Result<OrderStateMachine>> GetStateMachineAsync(CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_OrderStatuses_GetAll", null, async grid =>
            new OrderStateMachine((await grid.ReadAsync<OrderStatusDto>()).AsList(), (await grid.ReadAsync<OrderTransitionDto>()).AsList()), ct);

    public Task<Result<OrderCreatedRow?>> CreateOrderAsync(string code, byte[] accessTokenHash, OrderCreateInput input, string phone, CancellationToken ct)
    {
        var lines = JsonSerializer.Serialize(input.Lines.Select(l => l.BundleId is { } bundleId
            ? (object)new { bundleId, itemIds = l.ItemIds ?? [] }
            : new { itemId = l.ItemId }));
        return QuerySingleOrDefaultAsync<OrderCreatedRow>("sales.usp_Orders_Create", new
        {
            Code = code,
            AccessTokenHash = accessTokenHash,
            input.UserId,
            input.CustomerName,
            Phone = phone,
            input.Email,
            input.Notes,
            Lines = lines,
            input.PaymentMethod,
            input.Channel,
        }, ct);
    }

    public Task<Result<OrderDetail?>> GetOrderByIdAsync(int orderId, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Orders_GetDetail", new { Id = orderId }, ReadDetailAsync, ct);

    public Task<Result<OrderDetail?>> GetOrderByTokenAsync(string code, byte[] accessTokenHash, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Orders_GetDetail", new { Code = code, AccessTokenHash = accessTokenHash }, ReadDetailAsync, ct);

    private static async Task<OrderDetail?> ReadDetailAsync(Dapper.SqlMapper.GridReader grid)
    {
        var order = await grid.ReadSingleOrDefaultAsync<OrderDto>();
        var items = (await grid.ReadAsync<OrderItemDto>()).AsList();
        var history = (await grid.ReadAsync<OrderHistoryDto>()).AsList();
        var receipts = (await grid.ReadAsync<PaymentReceiptDto>()).AsList();
        var deliveries = (await grid.ReadAsync<DeliveryDto>()).AsList();
        return order is null ? null : new OrderDetail(order, items, history, receipts, deliveries);
    }

    public Task<Result<string?>> ChangeStatusAsync(int orderId, string toStatus, string? comment, int? userId, string source, byte[]? rowVersion, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<string>("sales.usp_Orders_ChangeStatus", new
        {
            OrderId = orderId,
            ToStatus = toStatus,
            Comment = comment,
            UserId = userId,
            Source = source,
            RowVersion = rowVersion,
        }, ct);

    public async Task<Result<int>> AddReceiptAsync(int orderId, ReceiptInput receipt, int? userId, CancellationToken ct)
    {
        var id = await QuerySingleOrDefaultAsync<int>("sales.usp_PaymentReceipts_Add", new
        {
            OrderId = orderId,
            receipt.FilePath,
            receipt.OriginalName,
            receipt.ContentType,
            receipt.SizeBytes,
            receipt.Source,
            UserId = userId,
        }, ct);
        return id.IsSuccess ? Result<int>.Success(id.Value) : Result<int>.Failure(id.Code, id.Message, id.Detail);
    }

    public async Task<Result<int>> SaveDeliveryAsync(int orderItemId, string deliveryType, string value, bool isProtected, string? fileName, int? userId, CancellationToken ct, long? sizeBytes = null)
    {
        var id = await QuerySingleOrDefaultAsync<int>("sales.usp_Deliveries_Save", new
        {
            OrderItemId = orderItemId,
            DeliveryType = deliveryType,
            Value = value,
            IsProtected = isProtected,
            FileName = fileName,
            UserId = userId,
            SizeBytes = sizeBytes, // B3.6
        }, ct);
        return id.IsSuccess ? Result<int>.Success(id.Value) : Result<int>.Failure(id.Code, id.Message, id.Detail);
    }

    public async Task<Result> SetAccessTokenAsync(int orderId, byte[] accessTokenHash, int? userId, CancellationToken ct) =>
        await QuerySingleOrDefaultAsync<int>("sales.usp_Orders_SetAccessToken", new { OrderId = orderId, AccessTokenHash = accessTokenHash, UserId = userId }, ct);

    public Task<Result<IReadOnlyList<RecentOrderDto>>> GetRecentAsync(IReadOnlyList<(string Code, byte[] Hash)> tickets, CancellationToken ct) =>
        QueryAsync<RecentOrderDto>("sales.usp_Orders_GetRecent", new
        {
            Tickets = JsonSerializer.Serialize(tickets.Select(t => new { code = t.Code, hash = Convert.ToHexString(t.Hash) })),
        }, ct);

    /* ===== Admin (B3.4) ===== */

    public Task<Result<OrderSearchPage>> SearchAsync(OrderSearchQuery query, DateTime overdueUtc, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Orders_Search", new
        {
            query.Tab,
            query.Search,
            PhoneDigits = query.PhoneDigits,
            query.Status,
            query.Channel,
            query.FromUtc,
            query.ToUtc,
            OverdueUtc = overdueUtc,
            query.Page,
            query.PageSize,
        }, async grid => new OrderSearchPage(
            (await grid.ReadAsync<AdminOrderRowDto>()).AsList(),
            await grid.ReadSingleAsync<int>(),
            await grid.ReadSingleAsync<AdminOrderTabCountsDto>(),
            query.Page,
            query.PageSize), ct);

    public Task<Result<int?>> FindIdByCodeAsync(string code, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int?>("sales.usp_Orders_FindByCode", new { Code = code }, ct);

    public Task<Result<OrderAdminExtras>> GetAdminExtrasAsync(int orderId, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Orders_GetAdminExtras", new { OrderId = orderId }, async grid => new OrderAdminExtras(
            (await grid.ReadAsync<OrderActorDto>()).AsList(),
            (await grid.ReadAsync<KeyRevealDto>()).AsList(),
            await grid.ReadSingleAsync<int>()), ct);

    public Task<Result<OrderNoticeData>> GetNoticeAsync(int? orderId, int? orderItemId, CancellationToken ct) =>
        QueryMultipleAsync("sales.usp_Orders_GetNotice", new { OrderId = orderId, OrderItemId = orderItemId }, async grid => new OrderNoticeData(
            await grid.ReadSingleOrDefaultAsync<OrderNoticeDto>(),
            await grid.ReadSingleAsync<int>()), ct);

    public Task<Result<IReadOnlyList<DeliveryFileCandidateDto>>> GetFileCandidatesAsync(CancellationToken ct) =>
        QueryAsync<DeliveryFileCandidateDto>("sales.usp_Deliveries_GetFileCandidates", null, ct);

    public async Task<Result<bool>> MarkFileExpiredAsync(int deliveryId, CancellationToken ct)
    {
        var marked = await QuerySingleOrDefaultAsync<int>("sales.usp_Deliveries_MarkFileExpired", new { DeliveryId = deliveryId }, ct);
        return marked.IsSuccess ? Result<bool>.Success(marked.Value > 0) : Result<bool>.Failure(marked.Code, marked.Message, marked.Detail);
    }

    public Task<Result<IReadOnlyList<CustomerActivityDto>>> GetCustomerActivityAsync(int orderId, CancellationToken ct) =>
        QueryAsync<CustomerActivityDto>("sales.usp_Orders_GetCustomerActivity", new { OrderId = orderId }, ct);
}
