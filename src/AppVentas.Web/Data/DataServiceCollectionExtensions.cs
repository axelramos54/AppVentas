using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Services;

namespace AppVentas.Web.Data;

/// <summary>Registro en DI del acceso a datos. F1/B1.1.</summary>
public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services)
    {
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<ISystemRepository, SystemRepository>();
        services.AddScoped<IDatabaseHealthService, DatabaseHealthService>();
        return services;
    }
}
