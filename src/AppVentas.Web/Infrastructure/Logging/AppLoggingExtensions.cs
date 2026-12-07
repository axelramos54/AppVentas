using AppVentas.Web.Data.Repositories;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Logging;

/// <summary>Registro en DI y en el pipeline de los logs y el manejo de errores. F1/B1.3.</summary>
public static class AppLoggingExtensions
{
    public const string RequestIdHeader = "X-Request-Id";

    public static IServiceCollection AddAppLogging(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LogsOptions>(configuration.GetSection(LogsOptions.SectionName));
        services.AddHttpContextAccessor();
        services.AddScoped<ILogRepository, LogRepository>();

        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<LogsOptions>>().Value;
            var environment = sp.GetRequiredService<IWebHostEnvironment>();
            var folder = FallbackLogWriter.ResolveFolder(environment.ContentRootPath, configuration, options);
            return new FallbackLogWriter(folder, options, sp.GetRequiredService<ILogger<FallbackLogWriter>>());
        });

        services.AddScoped<IErrorLogger, ErrorLogger>();
        services.AddScoped<IEventLogger, EventLogger>();
        services.AddScoped<IAnalyticsTracker, AnalyticsTracker>();

        services.AddExceptionHandler<AppExceptionHandler>();
        return services;
    }

    /// <summary>
    /// Manejo de errores en todos los entornos: excepciones → registro + /error/500;
    /// respuestas 4xx/5xx sin contenido → /error/{código}. Agrega X-Request-Id a cada respuesta.
    /// </summary>
    public static WebApplication UseAppErrorHandling(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[RequestIdHeader] = RequestContext.RequestIdOf(context);
                return Task.CompletedTask;
            });
            return next(context);
        });

        app.UseExceptionHandler("/error/500");
        app.UseStatusCodePagesWithReExecute("/error/{0}");
        return app;
    }
}
