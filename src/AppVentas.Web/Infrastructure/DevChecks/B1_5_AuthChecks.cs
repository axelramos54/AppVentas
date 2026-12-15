using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B1.5 · Hash PBKDF2 (verifica y rechaza) y reglas de contraseña y teléfono. Sin BD.</summary>
public sealed class PasswordHashingCheck(IAccountService accounts, PasswordPolicy policy) : IDevCheck
{
    public string Block => "B1.5";
    public string Name => "Contraseñas y teléfonos";
    public string Description => "Genera un hash, lo verifica, rechaza una contraseña distinta, aplica la política (mínimo y comunes) y normaliza teléfonos a +52.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var password = "frase de prueba " + Guid.NewGuid().ToString("N")[..8];
        var hash = accounts.HashPassword(password);
        var problems = new List<string>();

        if (hash.Contains(password, StringComparison.Ordinal)) problems.Add("El hash contiene la contraseña.");
        if (!accounts.VerifyPassword(hash, password)) problems.Add("No verifica la contraseña correcta.");
        if (accounts.VerifyPassword(hash, password + "x")) problems.Add("Acepta una contraseña incorrecta.");
        if (policy.Validate("corta").Count == 0) problems.Add("Acepta una contraseña corta.");
        if (policy.Validate("1234567890").Count == 0) problems.Add("Acepta una contraseña común.");
        if (policy.Validate(password).Count != 0) problems.Add("Rechaza una frase válida.");
        if (!PhoneNumber.TryNormalize("55 1234 5678", out var phone) || phone != "+525512345678") problems.Add("No normaliza 10 dígitos a +52.");
        if (PhoneNumber.TryNormalize("12345", out _)) problems.Add("Acepta un teléfono inválido.");
        watch.Stop();

        return Task.FromResult(problems.Count == 0
            ? DevCheckResult.Ok($"Hash PBKDF2 correcto; mínimo {policy.MinLength} caracteres; teléfono → {phone}.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems)));
    }
}

/// <summary>B1.5 · Los permisos del código coinciden con auth.Permissions.</summary>
public sealed class PermissionCatalogCheck(IAuthRepository repository) : IDevCheck
{
    public string Block => "B1.5";
    public string Name => "Catálogo de permisos";
    public string Description => "Compara las constantes de Permissions con auth.Permissions (usp_Permissions_GetAll).";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var result = await repository.GetAllPermissionsAsync(ct);
        watch.Stop();
        if (result.IsFailure)
        {
            return DevCheckResult.Fail("No se pudo leer auth.Permissions.", watch.Elapsed, result.Message);
        }

        var inDb = result.Value.Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
        var missingInDb = Permissions.All.Where(c => !inDb.Contains(c)).ToList();
        var missingInCode = inDb.Where(c => !Permissions.All.Contains(c)).ToList();
        if (missingInDb.Count == 0 && missingInCode.Count == 0)
        {
            return DevCheckResult.Ok($"{inDb.Count} permisos en código y BD.", watch.Elapsed, string.Join(", ", Permissions.All));
        }

        return DevCheckResult.Fail("El código y la BD no coinciden.", watch.Elapsed,
            $"Faltan en BD: {string.Join(", ", missingInDb)}\nFaltan en código: {string.Join(", ", missingInCode)}");
    }
}

/// <summary>B1.5 · Crea un usuario __dev__, comprueba inicio de sesión, bloqueo tras N intentos y lo borra.</summary>
public sealed class LoginLockoutCheck(
    IAccountService accounts,
    IAuthRepository repository,
    IOptions<AuthOptions> options,
    DevWriteGuard guard) : IDevCheck
{
    public string Block => "B1.5";
    public string Name => "Inicio de sesión y bloqueo";
    public string Description => "Con un usuario __dev__ temporal: entra con la contraseña correcta, falla N veces, verifica que quede bloqueado y lo elimina.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var phone = "+52" + RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
        var password = "frase temporal " + Guid.NewGuid().ToString("N")[..10];
        var created = await accounts.CreateUserAsync(phone, $"{DevData.Prefix}{Guid.NewGuid():N}@check", password, false,
            [Roles.Customer], null, ct);
        if (created.IsFailure)
        {
            return DevCheckResult.Fail("No se pudo crear el usuario de prueba.", watch.Elapsed, created.Message);
        }

        try
        {
            var ok = await accounts.LoginAsync(phone, password, ct);
            if (!ok.Succeeded)
            {
                return DevCheckResult.Fail($"La contraseña correcta no entró ({ok.Status}).", watch.Elapsed);
            }

            var max = options.Value.MaxFailedAttempts;
            for (var i = 0; i < max; i++)
            {
                if ((await accounts.LoginAsync(phone, "incorrecta " + i, ct)).Status != LoginStatus.InvalidCredentials)
                {
                    return DevCheckResult.Fail($"El intento fallido {i + 1} no se rechazó.", watch.Elapsed);
                }
            }

            var locked = await accounts.LoginAsync(phone, password, ct);
            watch.Stop();
            return locked.Status == LoginStatus.InvalidCredentials
                ? DevCheckResult.Ok($"Entra con la contraseña correcta; tras {max} fallos queda bloqueado {options.Value.LockoutMinutes} min.", watch.Elapsed)
                : DevCheckResult.Fail($"Tras {max} fallos la cuenta no se bloqueó ({locked.Status}).", watch.Elapsed);
        }
        finally
        {
            await repository.DeleteDevUserAsync(created.Value, CancellationToken.None);
        }
    }
}

/// <summary>B1.5 · Sin sesión, /dev/api responde 401 y /dev redirige al inicio de sesión (A-004).</summary>
public sealed class DevProtectionCheck(
    IHttpClientFactory httpClientFactory,
    IHttpContextAccessor httpContextAccessor,
    IServer server) : IDevCheck
{
    public const string AnonymousClientName = "DevSelfAnonymous";

    public string Block => "B1.5";
    public string Name => "/dev protegido";
    public string Description => "Llama a /dev/api/checks y a /dev sin cookie ni clave: espera 401 y una redirección a /admin/entrar.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var request = httpContextAccessor.HttpContext?.Request;
        if (request is null)
        {
            return DevCheckResult.Warning("Sin petición HTTP en curso: no se puede calcular la dirección de la app.", watch.Elapsed);
        }

        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var baseUrl = (DevApiEndpointCheck.FindHttpAddress(addresses) ?? $"{request.Scheme}://{request.Host}").TrimEnd('/') + request.PathBase;
        var client = httpClientFactory.CreateClient(AnonymousClientName); // sin reenvío de sesión

        using var api = await client.GetAsync($"{baseUrl}/dev/api/checks?bloque=B1.1", ct);
        using var page = await client.GetAsync($"{baseUrl}/dev", ct);
        watch.Stop();

        var location = page.Headers.Location?.ToString() ?? "";
        var redirects = page.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found
            && location.Contains("/admin/entrar", StringComparison.OrdinalIgnoreCase);
        return api.StatusCode == HttpStatusCode.Unauthorized && redirects
            ? DevCheckResult.Ok("Sin sesión: /dev/api → 401 y /dev → /admin/entrar.", watch.Elapsed, baseUrl)
            : DevCheckResult.Fail($"Sin sesión: /dev/api → {(int)api.StatusCode}, /dev → {(int)page.StatusCode} {location}.", watch.Elapsed, baseUrl);
    }
}
