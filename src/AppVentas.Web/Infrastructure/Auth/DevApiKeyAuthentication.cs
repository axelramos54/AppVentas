using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>
/// Clave X-Dev-Key para consultar /dev/api desde la terminal (decisión 2A). F1/B1.5.
/// Solo vale en rutas /dev/api y solo si Dev:ApiKey está configurada (user-secrets). Da únicamente Dev.Access.
/// </summary>
public static class DevApiKeyAuthentication
{
    public const string Scheme = "DevApiKey";
    public const string HeaderName = "X-Dev-Key";
    public const string ConfigKey = "Dev:ApiKey";

    /// <summary>Compara en tiempo constante. Falso si alguna está vacía.</summary>
    public static bool Matches(string? configured, string? provided)
    {
        if (string.IsNullOrEmpty(configured) || string.IsNullOrEmpty(provided))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(configured)),
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)));
    }
}

public sealed class DevApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Path.StartsWithSegments("/dev/api") ||
            !Request.Headers.TryGetValue(DevApiKeyAuthentication.HeaderName, out var provided))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var configured = configuration[DevApiKeyAuthentication.ConfigKey];
        if (string.IsNullOrEmpty(configured))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!DevApiKeyAuthentication.Matches(configured, provided.ToString()))
        {
            return Task.FromResult(AuthenticateResult.Fail("Clave X-Dev-Key no válida."));
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "dev-api-key"), new Claim(AuthClaims.Permission, Permissions.Dev.Access)],
            DevApiKeyAuthentication.Scheme);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), DevApiKeyAuthentication.Scheme)));
    }

    // El desafío y la prohibición los resuelve la cookie (401/403 en /dev/api): este esquema no escribe la respuesta.
    protected override Task HandleChallengeAsync(AuthenticationProperties properties) => Task.CompletedTask;

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) => Task.CompletedTask;
}
