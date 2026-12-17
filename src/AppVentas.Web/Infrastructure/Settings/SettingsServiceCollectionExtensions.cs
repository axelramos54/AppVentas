using AppVentas.Web.Data.Repositories;

namespace AppVentas.Web.Infrastructure.Settings;

/// <summary>Registro de la configuración del sitio (dbo.SiteSettings). F2/B2.2.</summary>
public static class SettingsServiceCollectionExtensions
{
    public static IServiceCollection AddSiteSettings(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddScoped<ISiteSettingsRepository, SiteSettingsRepository>();
        services.AddScoped<ISiteSettingsService, SiteSettingsService>();
        services.AddScoped<ISettingsEditor, SettingsEditor>(); // B4.1: /admin/configuracion
        services.AddScoped<Services.IHomePageService, Services.HomePageService>();
        services.AddScoped<Services.IServicesPageService, Services.ServicesPageService>(); // B2.3
        services.AddScoped<Services.ICategoryPageService, Services.CategoryPageService>(); // B2.4
        return services;
    }
}
