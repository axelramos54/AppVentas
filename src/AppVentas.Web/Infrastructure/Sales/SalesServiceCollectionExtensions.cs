using System.Threading.RateLimiting;
using AppVentas.Web.Data.Repositories;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Registro de ventas: repositorio, servicio de pedidos, cifrado de entregas y pasarela desactivada (F3/B3.1); carrito (B3.2); agendar (B3.3); gestión en el admin (B3.4); entrega al cliente (B3.6).</summary>
public static class SalesServiceCollectionExtensions
{
    /// <summary>Límite por IP de las acciones que modifican el carrito (B3.2): 60 por minuto.</summary>
    public const string CartRateLimitPolicy = "cart";
    public const int CartRateLimitPerMinute = 60;

    /// <summary>Envíos del formulario de agendar por IP (B3.3): 20 cada 10 minutos (los pedidos creados se limitan aparte, 5).</summary>
    public const string CheckoutRateLimitPolicy = "checkout";

    /// <summary>Descargas y claves del ticket por IP (B3.6): 30 por minuto.</summary>
    public const string DeliveryRateLimitPolicy = "deliveries";
    public const int DeliveryRateLimitPerMinute = 30;

    public static IServiceCollection AddSales(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddAppDataProtection(configuration, environment);
        services.Configure<PaymentGatewayOptions>(configuration.GetSection(PaymentGatewayOptions.SectionName));
        services.AddSingleton<IPaymentGateway, NotImplementedPaymentGateway>(); // F8 registrará la real según PaymentGateway:Provider
        services.AddMemoryCache();
        services.AddScoped<ISalesRepository, SalesRepository>();
        services.AddScoped<IOrderService, OrderService>();

        services.AddSingleton<CartIdentity>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<ICartService, CartService>();
        services.AddSingleton<RecentTickets>();
        services.AddSignalR(); // B3.5: avisos del panel en /hubs/admin
        services.AddSingleton<IOrderNotifier, Realtime.SignalROrderNotifier>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.Configure<OrderFileOptions>(configuration.GetSection(OrderFileOptions.SectionName)); // B3.4
        services.AddSingleton<IOrderFileStore, OrderFileStore>();
        services.AddScoped<IOrderAdminService, OrderAdminService>();
        services.Configure<DeliveryRetentionOptions>(configuration.GetSection(DeliveryRetentionOptions.SectionName)); // B3.6
        services.AddSingleton<DeliveryRetention>();
        services.AddScoped<ICustomerDeliveryService, CustomerDeliveryService>();
        services.AddSingleton<DeliveryFileCleanup>();
        services.AddHostedService<DeliveryFileCleanupService>();
        services.Configure<RateLimiterOptions>(options =>
            options.AddPolicy(CartRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = CartRateLimitPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })));
        services.Configure<RateLimiterOptions>(options =>
            options.AddPolicy(CheckoutRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 })));
        services.Configure<RateLimiterOptions>(options =>
            options.AddPolicy(DeliveryRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = DeliveryRateLimitPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })));
        return services;
    }
}
