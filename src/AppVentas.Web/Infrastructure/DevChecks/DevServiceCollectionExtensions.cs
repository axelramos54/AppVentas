using System.Reflection;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Registro en DI del hub /dev. F1/B1.2.</summary>
public static class DevServiceCollectionExtensions
{
    public const string SelfHttpClientName = "DevSelf";

    public static IServiceCollection AddDevHub(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DevOptions>(configuration.GetSection(DevOptions.SectionName));
        services.AddSingleton<DevCheckResultStore>();
        services.AddScoped<IDevCheckRunner, DevCheckRunner>();
        services.AddScoped<DevAccessFilter>();
        services.AddSingleton<DevWriteGuard>(); // B1.3 · A-017
        services.AddHttpContextAccessor();
        services.AddHttpClient(SelfHttpClientName);

        // Descubrimiento automático: toda clase concreta que implemente IDevCheck en este ensamblado.
        foreach (var type in DiscoverCheckTypes(typeof(IDevCheck).Assembly))
        {
            services.AddScoped(typeof(IDevCheck), type);
        }

        return services;
    }

    public static IReadOnlyList<Type> DiscoverCheckTypes(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDevCheck).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();
}
