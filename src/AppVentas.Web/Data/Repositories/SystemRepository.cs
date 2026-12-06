using AppVentas.Web.Infrastructure;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a los SPs de sistema (esquema dbo). F1/B1.1.</summary>
public interface ISystemRepository
{
    Task<Result<DatabasePingDto?>> PingAsync(CancellationToken ct);
    Task<Result<IReadOnlyList<SchemaVersionDto>>> GetLatestSchemaVersionsAsync(int top, CancellationToken ct);
}

public sealed class SystemRepository(ISqlConnectionFactory connectionFactory)
    : RepositoryBase(connectionFactory), ISystemRepository
{
    public Task<Result<DatabasePingDto?>> PingAsync(CancellationToken ct) =>
        QuerySingleOrDefaultAsync<DatabasePingDto>("dbo.usp_System_Ping", null, ct);

    public Task<Result<IReadOnlyList<SchemaVersionDto>>> GetLatestSchemaVersionsAsync(int top, CancellationToken ct) =>
        QueryAsync<SchemaVersionDto>("dbo.usp_SchemaVersions_GetLatest", new { Top = top }, ct);
}
