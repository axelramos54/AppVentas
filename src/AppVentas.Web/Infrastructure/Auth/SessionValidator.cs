using System.Globalization;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>
/// Eventos de la cookie de sesión (F1/B1.5):
/// - cada <see cref="AuthOptions.SessionValidationMinutes"/> revisa el usuario en la BD: si cambió su SecurityStamp
///   (contraseña) o está inactivo, cierra la sesión; si no, recarga permisos y roles (decisión 7A).
///   El bloqueo por intentos NO cierra sesiones abiertas (evita que un tercero las tumbe a propósito).
/// - en /dev/api, /api y /hubs (SignalR, B3.5) responde 401/403 en vez de redirigir.
/// </summary>
public sealed class SessionValidator(
    IOptions<AuthOptions> options,
    TimeProvider time,
    ILogger<SessionValidator> logger) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (AuthClaims.UserIdOf(principal) is not { } userId)
        {
            await RejectAsync(context, null, "sin usuario");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(0, options.Value.SessionValidationMinutes));
        var validatedAt = long.TryParse(principal!.FindFirst(AuthClaims.ValidatedAt)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            ? new DateTimeOffset(ticks, TimeSpan.Zero)
            : DateTimeOffset.MinValue;
        if (time.GetUtcNow() - validatedAt < interval)
        {
            return;
        }

        var services = context.HttpContext.RequestServices;
        var repository = services.GetRequiredService<IAuthRepository>();
        try
        {
            var state = await repository.GetSessionStateAsync(userId, context.HttpContext.RequestAborted);
            if (state.IsFailure)
            {
                return; // error de negocio inesperado: se reintenta en la siguiente petición
            }

            var stamp = principal.FindFirst(AuthClaims.SecurityStamp)?.Value;
            if (state.Value is not { IsActive: true } s || !string.Equals(s.SecurityStamp.ToString("N"), stamp, StringComparison.Ordinal))
            {
                await RejectAsync(context, userId, state.Value is null ? "usuario eliminado" : !state.Value.IsActive ? "usuario inactivo" : "contraseña cambiada");
                return;
            }

            var fresh = await services.GetRequiredService<IAccountService>().BuildPrincipalAsync(userId, context.HttpContext.RequestAborted);
            if (fresh is null)
            {
                await RejectAsync(context, userId, "no se pudo recargar");
                return;
            }

            context.ReplacePrincipal(fresh);
            context.ShouldRenew = true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // BD no disponible: la sesión sigue y se revalida en la siguiente petición (no se expulsa a todos por una caída).
            logger.LogWarning(ex, "No se pudo revalidar la sesión del usuario {UserId}.", userId);
        }
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (IsApi(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        return base.RedirectToLogin(context);
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        // Sin redirección: 403 y la página amigable /error/403 (UseStatusCodePagesWithReExecute); en API, 403 sin página.
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    public static bool IsApi(HttpRequest request) =>
        request.Path.StartsWithSegments("/dev/api") || request.Path.StartsWithSegments("/api") || request.Path.StartsWithSegments("/hubs"); // B3.5: SignalR

    private static async Task RejectAsync(CookieValidatePrincipalContext context, int? userId, string reason)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var events = context.HttpContext.RequestServices.GetRequiredService<IEventLogger>();
        await events.LogAsync(AuthEvents.SessionRevoked, "User", userId?.ToString(CultureInfo.InvariantCulture),
            $"Sesión cerrada al revalidar: {reason}.", new { reason }, userId);
    }
}
