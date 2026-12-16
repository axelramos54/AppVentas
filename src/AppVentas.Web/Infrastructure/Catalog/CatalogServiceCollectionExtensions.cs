using AppVentas.Web.Data.Repositories;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>Registro del catálogo: repositorio, servicio, imágenes y caché. F2/B2.1.</summary>
public static class CatalogServiceCollectionExtensions
{
    public static IServiceCollection AddCatalog(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CatalogOptions>(configuration.GetSection(CatalogOptions.SectionName));
        services.AddMemoryCache();
        services.AddSingleton<CatalogCacheVersion>();
        services.AddSingleton<ICatalogImageService, CatalogImageService>();
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<ICatalogService, CatalogService>();
        return services;
    }
}
