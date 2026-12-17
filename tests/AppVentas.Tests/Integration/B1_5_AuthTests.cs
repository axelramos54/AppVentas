using System.Net;
using System.Net.Http.Json;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AppVentas.Tests.Integration;

// F1/B1.5 · Autenticación de punta a punta: entrar, bloqueo, permisos, cambio de contraseña, /dev protegido y clave de API.
[Collection(DatabaseCollection.Name)]
public class B1_5_AuthTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private static HttpClient NoRedirect(AppFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Crea un usuario __dev__ con los roles dados; devuelve (id, teléfono, contraseña).</summary>
    private static async Task<(int Id, string Phone, string Password)> CreateUserAsync(AppFactory factory, bool mustChange, params string[] roles)
    {
        var phone = "+5201" + Random.Shared.Next(0, 100_000_000).ToString("D8");
        var password = "frase de prueba " + Guid.NewGuid().ToString("N")[..8];
        using var scope = factory.Services.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<IAccountService>().CreateUserAsync(
            phone, $"{DevData.Prefix}{Guid.NewGuid():N}@pruebas", password, mustChange, roles, null, CancellationToken.None);
        Assert.True(created.IsSuccess, created.Message);
        return (created.Value, phone, password);
    }

    private static async Task DeleteUserAsync(AppFactory factory, int id)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAuthRepository>().DeleteDevUserAsync(id, CancellationToken.None);
    }

    [Theory]
    [InlineData("/dev")]
    [InlineData("/dev/bloque/B1.1")]
    [InlineData("/dev/diseno")]
    [InlineData("/dev/errores")]
    public async Task Dev_SinSesion_RedirigeAEntrar(string url)
    {
        await using var factory = new AppFactory();
        var response = await NoRedirect(factory).GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("http://localhost/cuenta/entrar?returnUrl=", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task DevApi_SinSesion_Responde401()
    {
        await using var factory = new AppFactory();
        var response = await NoRedirect(factory).GetAsync("/dev/api/checks?bloque=B1.1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DevApi_SinSesion_ConHttps_Responde401SinRedirigir()
    {
        // Corrección B1.5 (en B1.6): con HTTPS activo, el 401 ya no se re-ejecuta como /error/401 → 307 a HTTPS.
        await using var factory = new AppFactory { Overrides = { ["https_port"] = "5300" } };
        var response = await NoRedirect(factory).GetAsync("/dev/api/checks?bloque=B1.1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Dev_FueraDeDevelopment_404AunqueNoHayaSesion()
    {
        await using var factory = new AppFactory { Environment = "Production" };
        var response = await NoRedirect(factory).GetAsync("/dev");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Dev_EnProduccionHabilitado_PideSesion()
    {
        await using var factory = new AppFactory { Environment = "Production", Overrides = { ["Dev:EnabledInProduction"] = "true" } };
        var response = await NoRedirect(factory).GetAsync("http://localhost/dev");

        // Fuera de Development primero redirige a HTTPS; nunca muestra /dev sin sesión.
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Redirect, HttpStatusCode.TemporaryRedirect, HttpStatusCode.PermanentRedirect });
        Assert.DoesNotContain("Hub de desarrollador", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_Correcto_EntraAlHubYCreaCookieSegura()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var html = await client.GetStringAsync("/dev");

        Assert.Contains("Hub de desarrollador", html);
        Assert.Contains("data-av-account", html); // botón Salir
    }

    [Fact]
    public async Task Login_CookieHttpOnlyYSameSiteLax()
    {
        await using var factory = new AppFactory();
        await factory.CreateDevClientAsync();
        var response = await AppFactory.LoginAsync(NoRedirect(factory), factory.DevPhone, factory.DevPassword);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("av_auth=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires", cookie, StringComparison.OrdinalIgnoreCase); // sin «Recordarme»: cookie de sesión
    }

    [Fact]
    public async Task Login_TelefonoDesconocidoYContrasenaErronea_MismoMensaje()
    {
        await using var factory = new AppFactory();
        await factory.CreateDevClientAsync();

        var unknown = await (await AppFactory.LoginAsync(factory.CreateClient(), "5500000000", "lo que sea 12345")).Content.ReadAsStringAsync();
        var wrong = await (await AppFactory.LoginAsync(factory.CreateClient(), factory.DevPhone, "incorrecta 12345")).Content.ReadAsStringAsync();

        Assert.Contains(AccountService.GenericLoginError, unknown);
        Assert.Contains(AccountService.GenericLoginError, wrong);
        Assert.DoesNotContain("incorrecta 12345", wrong); // no se devuelve la contraseña
    }

    [Fact]
    public async Task Login_TelefonoInvalido_MuestraErrorDeCampo()
    {
        await using var factory = new AppFactory();
        var html = await (await AppFactory.LoginAsync(factory.CreateClient(), "123", "lo que sea 12345")).Content.ReadAsStringAsync();

        Assert.Contains("Escribe un teléfono de 10 dígitos.", html);
    }

    [Fact]
    public async Task Login_TrasCincoFallos_BloqueaAunqueLaContrasenaSeaCorrecta()
    {
        await using var factory = new AppFactory();
        var user = await CreateUserAsync(factory, false, Roles.Developer);
        try
        {
            for (var i = 0; i < 5; i++)
            {
                await AppFactory.LoginAsync(factory.CreateClient(), user.Phone, "incorrecta " + i);
            }

            var response = await AppFactory.LoginAsync(factory.CreateClient(), user.Phone, user.Password);
            Assert.Contains(AccountService.GenericLoginError, await response.Content.ReadAsStringAsync());
        }
        finally
        {
            await DeleteUserAsync(factory, user.Id);
        }
    }

    [Fact]
    public async Task Cliente_SinDevAccess_Recibe403()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateClient();
        var user = await CreateUserAsync(factory, false, Roles.Customer);
        try
        {
            var login = await AppFactory.LoginAsync(client, user.Phone, user.Password);
            Assert.Equal("/", login.RequestMessage!.RequestUri!.AbsolutePath); // sin Dev.Access, va al inicio

            var page = await client.GetAsync("/dev");
            var api = await client.GetAsync("/dev/api/checks?bloque=B1.1");

            Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
            Assert.Contains("No tienes acceso", await page.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.Forbidden, api.StatusCode);
        }
        finally
        {
            await DeleteUserAsync(factory, user.Id);
        }
    }

    [Fact]
    public async Task UsuarioConCambioObligatorio_SoloPuedeCambiarContrasena_YLuegoEntra()
    {
        await using var factory = new AppFactory();
        var user = await CreateUserAsync(factory, true, Roles.Developer);
        try
        {
            var client = factory.CreateClient();
            var login = await AppFactory.LoginAsync(client, user.Phone, user.Password);
            var form = await login.Content.ReadAsStringAsync();
            Assert.Equal("/cuenta/contrasena", login.RequestMessage!.RequestUri!.AbsolutePath);
            Assert.Contains("data-av-password-required", form);

            var blocked = await client.GetAsync("/dev/bloque/B1.1");
            Assert.Equal("/cuenta/contrasena", blocked.RequestMessage!.RequestUri!.AbsolutePath);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/dev/api/checks?bloque=B1.1")).StatusCode);

            // Contraseña común: se rechaza.
            var weak = await PostChangeAsync(client, form, user.Password, "1234567890");
            Assert.Contains("muy común", await weak.Content.ReadAsStringAsync());

            var page = await client.GetStringAsync("/cuenta/contrasena");
            var changed = await PostChangeAsync(client, page, user.Password, "nueva frase segura 2026");
            Assert.Equal("/admin", changed.RequestMessage!.RequestUri!.AbsolutePath); // B1.6 (4A): con Admin.Access, a /admin
            Assert.Contains("Contraseña actualizada", await changed.Content.ReadAsStringAsync());

            // La contraseña vieja ya no entra; la nueva sí.
            var old = await AppFactory.LoginAsync(factory.CreateClient(), user.Phone, user.Password);
            Assert.Contains(AccountService.GenericLoginError, await old.Content.ReadAsStringAsync());
            var fresh = await AppFactory.LoginAsync(factory.CreateClient(), user.Phone, "nueva frase segura 2026");
            Assert.Equal("/admin", fresh.RequestMessage!.RequestUri!.AbsolutePath);
        }
        finally
        {
            await DeleteUserAsync(factory, user.Id);
        }
    }

    private static Task<HttpResponseMessage> PostChangeAsync(HttpClient client, string html, string current, string next) =>
        client.PostAsync("/cuenta/contrasena", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AppFactory.AntiforgeryToken(html),
            ["CurrentPassword"] = current,
            ["NewPassword"] = next,
            ["ConfirmPassword"] = next,
        }));

    [Fact]
    public async Task CambioDeContrasena_CierraLasOtrasSesionesAlRevalidar()
    {
        await using var factory = new AppFactory { Overrides = { ["Auth:SessionValidationMinutes"] = "0" } };
        var user = await CreateUserAsync(factory, false, Roles.Developer);
        try
        {
            var other = factory.CreateClient();
            await AppFactory.LoginAsync(other, user.Phone, user.Password);
            Assert.Contains("Hub de desarrollador", await other.GetStringAsync("/dev"));

            var mine = factory.CreateClient();
            await AppFactory.LoginAsync(mine, user.Phone, user.Password);
            var page = await mine.GetStringAsync("/cuenta/contrasena");
            await PostChangeAsync(mine, page, user.Password, "otra frase segura 2026");

            Assert.Contains("Hub de desarrollador", await mine.GetStringAsync("/dev")); // la sesión que cambió sigue
            var kicked = await other.GetAsync("/dev");
            Assert.Equal("/cuenta/entrar", kicked.RequestMessage!.RequestUri!.AbsolutePath); // la otra se cerró
        }
        finally
        {
            await DeleteUserAsync(factory, user.Id);
        }
    }

    [Fact]
    public async Task Salir_CierraLaSesion()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var html = await client.GetStringAsync("/dev");

        var response = await client.PostAsync("/cuenta/salir", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AppFactory.AntiforgeryToken(html),
        }));

        Assert.Equal("/", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal("/cuenta/entrar", (await client.GetAsync("/dev")).RequestMessage!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Entrar_ReturnUrlExterno_SeIgnora()
    {
        await using var factory = new AppFactory();
        await factory.CreateDevClientAsync();
        var response = await AppFactory.LoginAsync(NoRedirect(factory), factory.DevPhone, factory.DevPassword, "https://evil.example/");

        Assert.Equal("/admin", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("clave-de-pruebas-123", HttpStatusCode.OK)]
    [InlineData("otra-clave", HttpStatusCode.Unauthorized)]
    public async Task DevApi_ConClaveXDevKey(string sent, HttpStatusCode expected)
    {
        await using var factory = new AppFactory { Overrides = { ["Dev:ApiKey"] = "clave-de-pruebas-123" } };
        var client = NoRedirect(factory);
        client.DefaultRequestHeaders.Add(DevApiKeyAuthentication.HeaderName, sent);

        var api = await client.GetAsync("/dev/api/checks?bloque=B1.1");
        var page = await client.GetAsync("/dev");

        Assert.Equal(expected, api.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode); // la clave no abre las páginas
    }

    [Fact]
    public async Task DevApi_SinClaveConfigurada_ElEncabezadoNoSirve()
    {
        await using var factory = new AppFactory { Overrides = { ["Dev:ApiKey"] = "" } };
        var client = NoRedirect(factory);
        client.DefaultRequestHeaders.Add(DevApiKeyAuthentication.HeaderName, "");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/dev/api/checks?bloque=B1.1")).StatusCode);
    }

    [Fact]
    public async Task Entrar_DemasiadosIntentos_Responde429()
    {
        await using var factory = new AppFactory { Overrides = { ["Auth:LoginRateLimitPerMinute"] = "2" } };
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            statuses.Add((await AppFactory.LoginAsync(factory.CreateClient(), "5500000000", "lo que sea 12345")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // con HTTPS activo (corrección B1.5 en B1.6)
    public async Task ChecksB15_TodosEnOk(bool https)
    {
        await using var factory = https ? new AppFactory { Overrides = { ["https_port"] = "5300" } } : new AppFactory();
        // Con HTTPS, la sesión se abrió en https (cookie Secure): la API se pide también por https, como en el navegador.
        var url = (https ? "https://localhost:5300" : "") + "/dev/api/checks?bloque=B1.5";
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>(url);

        Assert.NotNull(report);
        Assert.Equal(4, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }

    [Fact]
    public async Task Seeder_SinConfiguracion_NoHaceNada_YConConfiguracionInvalida_NoCrea()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;

        async Task<SeedOutcome> Run(SeedOptions seed) => await InitialAdminSeeder.SeedAsync(seed,
            sp.GetRequiredService<IAuthRepository>(), sp.GetRequiredService<IAccountService>(), sp.GetRequiredService<PasswordPolicy>(),
            sp.GetRequiredService<IEventLogger>(), NullLogger.Instance, CancellationToken.None);

        Assert.Equal(SeedOutcome.NotConfigured, await Run(new SeedOptions()));
        Assert.Equal(SeedOutcome.InvalidConfiguration, await Run(new SeedOptions { AdminPhone = "123", AdminPassword = "frase valida 2026" }));
        Assert.Equal(SeedOutcome.InvalidConfiguration, await Run(new SeedOptions { AdminPhone = "5512345678", AdminPassword = "corta" }));
    }
}
