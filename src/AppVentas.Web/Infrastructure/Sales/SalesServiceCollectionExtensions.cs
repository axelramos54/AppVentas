using AppVentas.Web.Data.Repositories;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Registro de ventas: repositorio, servicio de pedidos, cifrado de entregas y pasarela desactivada. F3/B3.1.</summary>
public static class SalesServiceCollectionExtensions
{
    public static IServiceCollection AddSales(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddAppDataProtection(configuration, environment);
        services.Configure<PaymentGatewayOptions>(configuration.GetSection(PaymentGatewayOptions.SectionName));
        services.AddSingleton<IPaymentGateway, NotImplementedPaymentGateway>(); // F8 registrará la real según PaymentGateway:Provider
        services.AddMemoryCache();
        services.AddScoped<ISalesRepository, SalesRepository>();
        services.AddScoped<IOrderService, OrderService>();
        return services;
    }
}
