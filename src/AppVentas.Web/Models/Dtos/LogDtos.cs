namespace AppVentas.Web.Models.Dtos;

/// <summary>Fila de logs.ErrorLogs (usp_ErrorLogs_GetLatest no trae StackTrace; usp_ErrorLogs_GetById sí). F1/B1.3.</summary>
public sealed record ErrorLogDto
{
    public long Id { get; init; }
    public DateTime OccurredAt { get; init; }
    public string Level { get; init; } = "";
    public string Source { get; init; } = "";
    public string Message { get; init; } = "";
    public string? StackTrace { get; init; }
    public string? Path { get; init; }
    public int? UserId { get; init; }
    public string? RequestId { get; init; }
    public string? Block { get; init; }
}

/// <summary>Filtros del visor de errores.</summary>
public sealed record ErrorLogFilter(
    int Top = 50,
    string? Block = null,
    string? Level = null,
    string? Search = null,
    string? RequestId = null);

/// <summary>Fila de logs.EventLogs.</summary>
public sealed record EventLogDto
{
    public long Id { get; init; }
    public DateTime OccurredAt { get; init; }
    public string EventType { get; init; } = "";
    public string? Entity { get; init; }
    public string? EntityId { get; init; }
    public int? UserId { get; init; }
    public string? Description { get; init; }
    public string? Data { get; init; }
}

/// <summary>Fila de logs.AnalyticsEvents.</summary>
public sealed record AnalyticsEventDto
{
    public long Id { get; init; }
    public DateTime OccurredAt { get; init; }
    public string EventType { get; init; } = "";
    public string Channel { get; init; } = "";
    public string? SessionId { get; init; }
    public int? UserId { get; init; }
    public string? Data { get; init; }
}

/// <summary>Filas borradas por logs.usp_Logs_DeleteDevRows.</summary>
public sealed record DevRowsDeletedDto
{
    public int ErrorLogs { get; init; }
    public int EventLogs { get; init; }
    public int AnalyticsEvents { get; init; }
}
