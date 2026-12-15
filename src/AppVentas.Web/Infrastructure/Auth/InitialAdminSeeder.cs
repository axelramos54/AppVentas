using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Auth;

public enum SeedOutcome
{
    NotConfigured,
    UsersExist,
    InvalidConfiguration,
    Created,
    Failed,
}

/// <summary>
/// Crea el usuario inicial al arrancar (decisión 6A): solo si no hay usuarios reales y existen
/// Seed:AdminPhone y Seed:AdminPassword. Roles Administrador + Desarrollador; cambio de contraseña obligatorio.
/// Corre en segundo plano y nunca detiene la app (si la BD falla, se registra y se intenta en el próximo arranque). F1/B1.5.
/// </summary>
public sealed class InitialAdminSeeder(IServiceScopeFactory scopes, ILogger<InitialAdminSeeder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var outcome = await SeedAsync(
                services.GetRequiredService<IOptions<SeedOptions>>().Value,
                services.GetRequiredService<IAuthRepository>(),
                services.GetRequiredService<IAccountService>(),
                services.GetRequiredService<PasswordPolicy>(),
                services.GetRequiredService<IEventLogger>(),
                logger,
                stoppingToken);
            logger.LogInformation("Usuario inicial: {Outcome}.", outcome);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "No se pudo crear el usuario inicial.");
        }
    }

    public static async Task<SeedOutcome> SeedAsync(SeedOptions seed, IAuthRepository repository, IAccountService accounts,
        PasswordPolicy policy, IEventLogger events, ILogger logger, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(seed.AdminPhone) || string.IsNullOrEmpty(seed.AdminPassword))
        {
            return SeedOutcome.NotConfigured;
        }

        var count = await repository.CountRealUsersAsync(ct);
        if (count.IsFailure)
        {
            return SeedOutcome.Failed;
        }

        if (count.Value > 0)
        {
            return SeedOutcome.UsersExist;
        }

        if (!PhoneNumber.TryNormalize(seed.AdminPhone, out var phone))
        {
            logger.LogWarning("Seed:AdminPhone no es un teléfono válido (usa 10 dígitos o formato +52…).");
            return SeedOutcome.InvalidConfiguration;
        }

        var errors = policy.Validate(seed.AdminPassword, phone);
        if (errors.Count > 0)
        {
            logger.LogWarning("Seed:AdminPassword no cumple la política: {Errors}", string.Join(" ", errors));
            return SeedOutcome.InvalidConfiguration;
        }

        var created = await accounts.CreateUserAsync(phone, null, seed.AdminPassword, mustChangePassword: true,
            [Roles.Administrator, Roles.Developer], createdBy: null, ct);
        if (created.IsFailure)
        {
            logger.LogWarning("No se creó el usuario inicial: {Message}", created.Detail ?? created.Message);
            return SeedOutcome.Failed;
        }

        await events.LogAsync(AuthEvents.InitialAdminCreated, "User", created.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "Usuario inicial creado desde Seed:* (cambio de contraseña obligatorio).", new { phone = PhoneNumber.Mask(phone) }, created.Value, ct);
        return SeedOutcome.Created;
    }
}
