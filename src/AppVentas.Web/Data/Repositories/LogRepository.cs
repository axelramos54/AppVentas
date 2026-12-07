using AppVentas.Web.Infrastructure;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a los SPs del esquema logs. F1/B1.3.</summary>
public interface ILogRepository
{
    Task<Result<long>> InsertErrorAsync(ErrorLogDto error, CancellationToken ct);
    Task<Result<IReadOnlyList<ErrorLogDto>>> GetLatestErrorsAsync(ErrorLogFilter filter, CancellationToken ct);
    Task<Result<ErrorLogDto?>> GetErrorByIdAsync(long id, CancellationToken ct);

    Task<Result<long>> InsertEventAsync(EventLogDto evt, CancellationToken ct);
    Task<Result<IReadOnlyList<EventLogDto>>> GetLatestEventsAsync(int top, string? eventType, CancellationToken ct);

    Task<Result<long>> InsertAnalyticsEventAsync(AnalyticsEventDto evt, CancellationToken ct);
    Task<Result<IReadOnlyList<AnalyticsEventDto>>> GetLatestAnalyticsEventsAsync(int top, string? eventType, string? channel, CancellationToken ct);

    /// <summary>Borra los registros de prueba "__dev__" de las tres tablas.</summary>
    Task<Result<DevRowsDeletedDto?>> DeleteDevRowsAsync(CancellationToken ct);
}

public sealed class LogRepository(ISqlConnectionFactory connectionFactory)
    : RepositoryBase(connectionFactory), ILogRepository
{
    public Task<Result<long>> InsertErrorAsync(ErrorLogDto error, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<long>("logs.usp_ErrorLogs_Insert", new
        {
            error.Level,
            error.Source,
            error.Message,
            error.StackTrace,
            error.Path,
            error.UserId,
            error.RequestId,
            error.Block,
        }, ct);

    public Task<Result<IReadOnlyList<ErrorLogDto>>> GetLatestErrorsAsync(ErrorLogFilter filter, CancellationToken ct) =>
        QueryAsync<ErrorLogDto>("logs.usp_ErrorLogs_GetLatest", new
        {
            filter.Top,
            Block = Empty(filter.Block),
            Level = Empty(filter.Level),
            Search = Empty(filter.Search),
            RequestId = Empty(filter.RequestId),
        }, ct);

    public Task<Result<ErrorLogDto?>> GetErrorByIdAsync(long id, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<ErrorLogDto>("logs.usp_ErrorLogs_GetById", new { Id = id }, ct);

    public Task<Result<long>> InsertEventAsync(EventLogDto evt, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<long>("logs.usp_EventLogs_Insert", new
        {
            evt.EventType,
            evt.Entity,
            evt.EntityId,
            evt.UserId,
            evt.Description,
            evt.Data,
        }, ct);

    public Task<Result<IReadOnlyList<EventLogDto>>> GetLatestEventsAsync(int top, string? eventType, CancellationToken ct) =>
        QueryAsync<EventLogDto>("logs.usp_EventLogs_GetLatest", new { Top = top, EventType = Empty(eventType) }, ct);

    public Task<Result<long>> InsertAnalyticsEventAsync(AnalyticsEventDto evt, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<long>("logs.usp_AnalyticsEvents_Insert", new
        {
            evt.EventType,
            evt.Channel,
            evt.SessionId,
            evt.UserId,
            evt.Data,
        }, ct);

    public Task<Result<IReadOnlyList<AnalyticsEventDto>>> GetLatestAnalyticsEventsAsync(
        int top, string? eventType, string? channel, CancellationToken ct) =>
        QueryAsync<AnalyticsEventDto>("logs.usp_AnalyticsEvents_GetLatest",
            new { Top = top, EventType = Empty(eventType), Channel = Empty(channel) }, ct);

    public Task<Result<DevRowsDeletedDto?>> DeleteDevRowsAsync(CancellationToken ct) =>
        QuerySingleOrDefaultAsync<DevRowsDeletedDto>("logs.usp_Logs_DeleteDevRows", null, ct);

    private static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
