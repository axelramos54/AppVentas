using System.Threading.RateLimiting;
using AppVentas.Web.Data.Repositories;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>Registro de autenticación, permisos y límite de intentos. F1/B1.5.</summary>
public static class AuthServiceCollectionExtensions
{
    public const string CookieName = "av_auth";
    public const string LoginRateLimitPolicy = "login";

    public static IServiceCollection AddAppAuth(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IAuthRepository, AuthRepository>();
        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddSingleton<PasswordPolicy>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<SessionValidator>();
        services.AddHostedService<InitialAdminSeeder>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                // §1.8: Secure fuera de local. En Development se permite http (perfil http y el check que se llama a sí mismo).
                options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                options.SlidingExpiration = true;
                options.LoginPath = Controllers.AccountController.LoginPath; // B4.1 (2A): un solo inicio de sesión
                options.LogoutPath = MustChangePasswordMiddleware.LogoutPath;
                options.ReturnUrlParameter = "returnUrl";
                options.EventsType = typeof(SessionValidator);
            })
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, DevApiKeyAuthenticationHandler>(DevApiKeyAuthentication.Scheme, null);

        // Duración desde AuthOptions al resolverse (así respeta toda la configuración, incluida la de pruebas).
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<Microsoft.Extensions.Options.IOptions<AuthOptions>>((cookie, auth) =>
                cookie.ExpireTimeSpan = TimeSpan.FromHours(Math.Max(1, auth.Value.SessionHours)));

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddAuthorization();

        // Límite por IP en el inicio de sesión (además del bloqueo por cuenta).
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(1, context.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthOptions>>().Value.LoginRateLimitPerMinute),
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }

    /// <summary>Orden: rate limiter → autenticación → cambio de contraseña obligatorio → autorización.</summary>
    public static WebApplication UseAppAuth(this WebApplication app)
    {
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseMiddleware<MustChangePasswordMiddleware>();
        app.UseAuthorization();
        return app;
    }
}
