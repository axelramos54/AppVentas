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
        services.AddTransient<DevSelfAuthForwardingHandler>(); // B1.5
        services.AddHttpClient(SelfHttpClientName).AddHttpMessageHandler<DevSelfAuthForwardingHandler>();
        services.AddHttpClient(DevProtectionCheck.AnonymousClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

        // Descubrimiento automático: toda clase concreta que implemente IDevCheck en este ensamblado.
        foreach (var type in DiscoverCheckTypes(typeof(IDevCheck).Assembly))
        {
            services.AddScoped(typeof(IDevCheck), type);
        }

        return services;
    }

    /// <summary>
    /// Fuera de Development (y sin Dev:EnabledInProduction), /dev responde 404 antes de la autenticación: así no se
    /// revela la ruta con una redirección al inicio de sesión. Va antes de UseAppAuth (B1.5).
    /// </summary>
    public static WebApplication UseDevGate(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/dev") && !app.Environment.IsDevelopment()
                && !context.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<DevOptions>>().Value.EnabledInProduction)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return Task.CompletedTask;
            }

            return next(context);
        });
        return app;
    }

    public static IReadOnlyList<Type> DiscoverCheckTypes(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDevCheck).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();
}
