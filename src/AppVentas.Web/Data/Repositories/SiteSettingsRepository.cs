using AppVentas.Web.Infrastructure;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a dbo.SiteSettings. F2/B2.2.</summary>
public interface ISiteSettingsRepository
{
    Task<Result<IReadOnlyList<SiteSettingDto>>> GetAllAsync(CancellationToken ct);
    Task<Result<int>> SetValueAsync(string key, string? value, int? userId, CancellationToken ct);
}

public sealed class SiteSettingsRepository(ISqlConnectionFactory connectionFactory)
    : RepositoryBase(connectionFactory), ISiteSettingsRepository
{
    public Task<Result<IReadOnlyList<SiteSettingDto>>> GetAllAsync(CancellationToken ct) =>
        QueryAsync<SiteSettingDto>("dbo.usp_SiteSettings_GetAll", null, ct);

    public Task<Result<int>> SetValueAsync(string key, string? value, int? userId, CancellationToken ct) =>
        ExecuteAsync("dbo.usp_SiteSettings_SetValue", new { Key = key, Value = value, UserId = userId }, ct);
}
