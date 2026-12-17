using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AppVentas.Tests.Integration;

/// <summary>
/// Levanta la app en memoria para pruebas de punta a punta (F1/B1.2).
/// Usa AppVentas_Test (appsettings.Test.json) y el entorno indicado (Development por defecto).
/// Desde B1.5, /dev exige sesión: <see cref="CreateDevClientAsync"/> crea un usuario __dev__ Desarrollador
/// propio de esta instancia, entra por el formulario real y lo borra al desechar la fábrica.
/// </summary>
public sealed partial class AppFactory : WebApplicationFactory<Program>
{
    public string Environment { get; init; } = "Development";

    /// <summary>Valores de configuración que se aplican al final (p. ej., una cadena vacía).</summary>
    public Dictionary<string, string?> Overrides { get; init; } = [];

    /// <summary>
    /// Storage:RootPath de esta instancia (B1.3): una carpeta temporal propia, para que el archivo
    /// alternativo de errores de las pruebas no llegue a src/AppVentas.Web/almacen.
    /// </summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "AppVentas.Tests", Guid.NewGuid().ToString("N"));

    /// <summary>Teléfono y contraseña del usuario __dev__ de esta instancia (B1.5).</summary>
    public string DevPhone { get; } = "+5200" + RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8");

    public string DevPassword { get; } = "frase de pruebas " + Guid.NewGuid().ToString("N")[..12];

    private int? _devUserId;
    private readonly SemaphoreSlim _devUserLock = new(1, 1);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.Test.json"), optional: false);
            config.AddEnvironmentVariables(prefix: "APPVENTAS_");
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:RootPath"] = StorageRoot });
            config.AddInMemoryCollection(Overrides);
        });

        builder.ConfigureTestServices(services =>
        {
            // Los checks que se llaman a sí mismos: en pruebas, por el servidor en memoria.
            services.AddHttpClient(DevServiceCollectionExtensions.SelfHttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
            services.AddHttpClient(DevProtectionCheck.AnonymousClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
        });
    }

    /// <summary>Cliente con sesión de Desarrollador (todos los permisos). Sigue redirecciones y guarda cookies.</summary>
    public async Task<HttpClient> CreateDevClientAsync(IEnumerable<string>? roles = null)
    {
        await EnsureDevUserAsync(roles ?? [Roles.Developer]);
        var client = CreateClient();
        using var response = await LoginAsync(client, DevPhone, DevPassword);
        // Con éxito, la redirección sale de /cuenta/entrar (B1.6: a /admin, /dev o el inicio según permisos);
        // con error, el formulario se vuelve a mostrar ahí mismo.
        if (response.RequestMessage?.RequestUri?.AbsolutePath is null or "/cuenta/entrar")
        {
            throw new InvalidOperationException($"No se pudo iniciar sesión con el usuario __dev__ ({(int)response.StatusCode}).");
        }

        return client;
    }

    /// <summary>
    /// Cliente con una cookie de sesión firmada por la propia app, sin pasar por la BD: para las pruebas que
    /// simulan la BD caída (no se puede iniciar sesión, pero /dev debe seguir mostrando el error).
    /// La sesión no se revalida durante los primeros minutos (AuthClaims.ValidatedAt = ahora).
    /// </summary>
    public HttpClient CreateSignedInClient(params string[] permissions)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "0"),
            new(ClaimTypes.Name, DevPhone),
            new(AuthClaims.SecurityStamp, Guid.Empty.ToString("N")),
            new(AuthClaims.ValidatedAt, DateTimeOffset.UtcNow.UtcTicks.ToString(CultureInfo.InvariantCulture)),
        };
        claims.AddRange((permissions.Length == 0 ? [Permissions.Dev.Access] : permissions).Select(p => new Claim(AuthClaims.Permission, p)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

        var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var value = options.TicketDataFormat.Protect(new AuthenticationTicket(principal, CookieAuthenticationDefaults.AuthenticationScheme));

        var container = new CookieContainer();
        var client = CreateDefaultClient(new RedirectHandler(), new CookieContainerHandler(container));
        container.Add(client.BaseAddress!, new Cookie(AuthServiceCollectionExtensions.CookieName, value));
        return client;
    }

    /// <summary>Publica el formulario /cuenta/entrar (con token antiforgery). No sigue la redirección final.</summary>
    public static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string phone, string password, string? returnUrl = null)
    {
        var page = await client.GetStringAsync("/cuenta/entrar");
        var token = TokenRegex().Match(page).Groups[1].Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/cuenta/entrar")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Phone"] = phone,
                ["Password"] = password,
                ["ReturnUrl"] = returnUrl ?? "",
            }),
        };
        return await client.SendAsync(request);
    }

    public static string AntiforgeryToken(string html) => TokenRegex().Match(html).Groups[1].Value;

    /// <summary>Id del usuario __dev__ con esos roles, sin iniciar sesión (B3.1: acciones de una persona del equipo).</summary>
    public async Task<int> EnsureDevUserIdAsync(params string[] roles)
    {
        await EnsureDevUserAsync(roles.Length == 0 ? [Roles.Developer] : roles);
        return _devUserId!.Value;
    }

    private async Task EnsureDevUserAsync(IEnumerable<string> roles)
    {
        await _devUserLock.WaitAsync();
        try
        {
            using var scope = Services.CreateScope();
            if (_devUserId is { } existing)
            {
                await scope.ServiceProvider.GetRequiredService<IAuthRepository>().SetRolesAsync(existing, roles, null, CancellationToken.None);
                return;
            }

            var created = await scope.ServiceProvider.GetRequiredService<IAccountService>().CreateUserAsync(
                DevPhone, $"{DevData.Prefix}tests-{Guid.NewGuid():N}@pruebas", DevPassword, false, roles, null, CancellationToken.None);
            if (created.IsFailure)
            {
                throw new InvalidOperationException("No se pudo crear el usuario __dev__: " + created.Message);
            }

            _devUserId = created.Value;
        }
        finally
        {
            _devUserLock.Release();
        }
    }

    public override async ValueTask DisposeAsync()
    {
        if (_devUserId is { } id)
        {
            try
            {
                using var scope = Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IAuthRepository>().DeleteDevUserAsync(id, CancellationToken.None);
            }
            catch (Exception)
            {
                // Si la BD no está, el usuario __dev__ queda y se limpia en la siguiente recreación.
            }
        }

        await base.DisposeAsync();
        try
        {
            if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, recursive: true);
        }
        catch (IOException)
        {
            // Carpeta temporal: si algo la tiene abierta, se queda en %TEMP%.
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
