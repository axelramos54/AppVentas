using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Settings;
using Dapper;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F4/B4.1 · Registro e inicio de sesión de clientes (un solo inicio de sesión, «Recordarme», fusión del carrito)
// y la página /admin/configuracion (decisión 1A).
[Collection(DatabaseCollection.Name)]
public partial class B4_1_CustomerAccountTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private static string NewPhone() => "55" + Random.Shared.Next(0, 100_000_000).ToString("D8");

    private static HttpClient NoRedirect(AppFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Publica el formulario de registro (con token). No sigue la redirección.</summary>
    private static async Task<HttpResponseMessage> RegisterAsync(HttpClient client, string name, string phone, string? email, string password, bool accepts = true, string? returnUrl = null)
    {
        var page = await client.GetStringAsync("/cuenta/registro");
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AppFactory.AntiforgeryToken(page),
            ["FullName"] = name,
            ["Phone"] = phone,
            ["Email"] = email ?? "",
            ["Password"] = password,
            ["ReturnUrl"] = returnUrl ?? "",
        };
        if (accepts) form["AcceptsPrivacy"] = "true";
        return await client.PostAsync("/cuenta/registro", new FormUrlEncodedContent(form));
    }

    /// <summary>Borra un cliente creado por el registro público: lo marca como __dev__ y usa el SP de limpieza (el carrito cae en cascada).</summary>
    private async Task DeleteCustomerAsync(AppFactory factory, string phone10)
    {
        await using (var connection = await _db.ConnectionFactory.OpenAsync(default))
        {
            await connection.ExecuteAsync("UPDATE auth.Users SET Email = N'__dev__' + CONVERT(NVARCHAR(36), NEWID()) + N'@pruebas' WHERE Phone = @Phone",
                new { Phone = "+52" + phone10 });
        }

        var id = await UserIdAsync(phone10);
        if (id is null) return;
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAuthRepository>().DeleteDevUserAsync(id.Value, default);
    }

    private async Task<int?> UserIdAsync(string phone10)
    {
        await using var connection = await _db.ConnectionFactory.OpenAsync(default);
        return await connection.QuerySingleOrDefaultAsync<int?>("SELECT Id FROM auth.Users WHERE Phone = @Phone", new { Phone = "+52" + phone10 });
    }

    [Fact]
    public async Task Registro_Valido_CreaClienteEntraYMuestraSuNombre()
    {
        await using var factory = new AppFactory();
        var client = NoRedirect(factory);
        var phone = NewPhone();
        try
        {
            using var response = await RegisterAsync(client, "  Ana   Prueba ", phone, " Ana.Prueba" + phone + "@Correo.MX ", "una frase larga de prueba");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/", response.Headers.Location?.OriginalString);
            var auth = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AuthServiceCollectionExtensions.CookieName + "="));
            Assert.Contains("expires=", auth, StringComparison.OrdinalIgnoreCase); // registro = «Recordarme»

            var home = await client.GetStringAsync("/");
            Assert.Contains("Hola, Ana", home);
            Assert.Contains("data-av-account", home);
            Assert.DoesNotContain("href=\"/admin\"", home); // un cliente no ve Administración

            await using var connection = await _db.ConnectionFactory.OpenAsync(default);
            var row = await connection.QuerySingleAsync<(string FullName, string Email, DateTime? PrivacyAcceptedAt, string Roles)>(
                """
                SELECT u.FullName, u.Email, u.PrivacyAcceptedAt,
                       (SELECT STRING_AGG(r.Code, ',') FROM auth.UserRoles ur JOIN auth.Roles r ON r.Id = ur.RoleId WHERE ur.UserId = u.Id) AS Roles
                FROM auth.Users u WHERE u.Phone = @Phone
                """, new { Phone = "+52" + phone });
            Assert.Equal("Ana Prueba", row.FullName);
            Assert.Equal($"ana.prueba{phone}@correo.mx", row.Email);
            Assert.NotNull(row.PrivacyAcceptedAt);
            Assert.Equal(Roles.Customer, row.Roles);

            using var admin = await client.GetAsync("/admin");
            Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        }
        finally
        {
            await DeleteCustomerAsync(factory, phone);
        }
    }

    [Fact]
    public async Task Registro_Invalido_NoCreaNadaYMarcaLosCampos()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateClient();
        var phone = NewPhone();

        using var response = await RegisterAsync(client, "", phone, "no-es-correo", "corta", accepts: false);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Escribe tu nombre.", html);
        Assert.Contains("Escribe un correo válido o déjalo vacío.", html);
        Assert.Contains("acepta el aviso de privacidad", html);
        Assert.Contains("Usa al menos", html);
        Assert.DoesNotContain("value=\"corta\"", html); // la contraseña no vuelve al formulario
        Assert.Null(await UserIdAsync(phone));
    }

    [Fact]
    public async Task Registro_TelefonoOCorreoRepetidos_ErrorEnSuCampo()
    {
        await using var factory = new AppFactory();
        var phone = NewPhone();
        var email = $"repetido{phone}@correo.mx";
        try
        {
            using (var first = await RegisterAsync(NoRedirect(factory), "Primero", phone, email, "una frase larga de prueba"))
            {
                Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
            }

            var samePhone = await (await RegisterAsync(factory.CreateClient(), "Segundo", phone, null, "una frase larga de prueba")).Content.ReadAsStringAsync();
            var otherPhone = NewPhone();
            var sameEmail = await (await RegisterAsync(factory.CreateClient(), "Tercero", otherPhone, email.ToUpperInvariant(), "una frase larga de prueba")).Content.ReadAsStringAsync();

            Assert.Contains("Ya existe una cuenta con ese teléfono", samePhone);
            Assert.Contains("Ese correo ya está en otra cuenta", sameEmail);
            Assert.Null(await UserIdAsync(otherPhone));
        }
        finally
        {
            await DeleteCustomerAsync(factory, phone);
        }
    }

    [Fact]
    public async Task Entrar_RecordarmeCreaCookiePersistente_SinElEsDeSesion()
    {
        await using var factory = new AppFactory();
        var phone = NewPhone();
        const string password = "una frase larga de prueba";
        try
        {
            using (await RegisterAsync(NoRedirect(factory), "Beto", phone, null, password)) { }

            async Task<string> LoginCookie(bool remember)
            {
                var client = NoRedirect(factory);
                var page = await client.GetStringAsync("/cuenta/entrar");
                var form = new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = AppFactory.AntiforgeryToken(page),
                    ["Phone"] = phone,
                    ["Password"] = password,
                };
                if (remember) form["RememberMe"] = "true";
                using var response = await client.PostAsync("/cuenta/entrar", new FormUrlEncodedContent(form));
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.Equal("/", response.Headers.Location?.OriginalString); // un cliente vuelve al inicio
                return response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AuthServiceCollectionExtensions.CookieName + "="));
            }

            var remembered = await LoginCookie(true);
            var session = await LoginCookie(false);

            var expires = ExpiresRegex().Match(remembered);
            Assert.True(expires.Success, remembered);
            var days = (DateTimeOffset.Parse(expires.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) - DateTimeOffset.UtcNow).TotalDays;
            Assert.InRange(days, 29, 30.1);
            Assert.DoesNotContain("expires=", session, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await DeleteCustomerAsync(factory, phone);
        }
    }

    [Fact]
    public async Task RutasViejas_RedirigenAlInicioDeSesionUnico()
    {
        await using var factory = new AppFactory();
        var client = NoRedirect(factory);

        using var legacy = await client.GetAsync("/admin/entrar?returnUrl=%2Fadmin");
        using var guarded = await client.GetAsync("/admin/pedidos");
        var page = await factory.CreateClient().GetStringAsync("/cuenta/entrar");

        Assert.Equal("/cuenta/entrar?returnUrl=%2Fadmin", legacy.Headers.Location?.OriginalString);
        Assert.StartsWith("/cuenta/entrar?returnUrl=", guarded.Headers.Location?.PathAndQuery ?? guarded.Headers.Location?.OriginalString);
        Assert.Contains("href=\"/cuenta/registro\"", page);
        Assert.Contains("name=\"RememberMe\"", page);
    }

    [Fact]
    public async Task Navegacion_SinSesion_MuestraEntrarConRegreso()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/servicios");

        Assert.Contains("href=\"/cuenta/entrar?returnUrl=%2Fservicios\"", html);
        Assert.DoesNotContain("data-av-account", html);
    }

    [Fact]
    public async Task Registro_FusionaElCarritoDeInvitado()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateClient();
        var phone = NewPhone();
        int itemId;
        await using (var connection = await _db.ConnectionFactory.OpenAsync(default))
        {
            itemId = await connection.QueryFirstAsync<int>(
                "SELECT TOP 1 i.Id FROM catalog.Items i JOIN catalog.Categories c ON c.Id = i.CategoryId WHERE i.IsActive = 1 AND c.IsActive = 1 AND i.Price IS NOT NULL ORDER BY i.Id");
        }

        try
        {
            var token = CsrfRegex().Match(await client.GetStringAsync("/")).Groups[1].Value;
            using var add = new HttpRequestMessage(HttpMethod.Post, "/api/carrito/elementos") { Content = JsonContent.Create(new { itemId }) };
            add.Headers.Add("RequestVerificationToken", token);
            using (var added = await client.SendAsync(add))
            {
                Assert.Equal(HttpStatusCode.OK, added.StatusCode);
            }

            using (await RegisterAsync(client, "Carla", phone, null, "una frase larga de prueba")) { }
            var summary = await client.GetFromJsonAsync<JsonElement>("/api/carrito/resumen");

            Assert.Equal(1, summary.GetProperty("count").GetInt32());
            await using var connection = await _db.ConnectionFactory.OpenAsync(default);
            Assert.Equal(1, await connection.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM sales.Carts c JOIN auth.Users u ON u.Id = c.UserId WHERE u.Phone = @Phone", new { Phone = "+52" + phone }));
        }
        finally
        {
            await DeleteCustomerAsync(factory, phone);
        }
    }

    [Fact]
    public async Task Configuracion_GuardaValidaYNoGuardaNadaSiHayErrores()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISiteSettingsService>();
        var before = await settings.GetAsync(default);
        var originalClabe = before.OptionalText(SiteSettingKeys.TransferClabe) ?? "";
        var originalBank = before.OptionalText(SiteSettingKeys.TransferBank) ?? "";
        var originalWa = before.OptionalText(SiteSettingKeys.SupportWhatsApp) ?? "";
        try
        {
            var page = await client.GetStringAsync("/admin/configuracion");
            Assert.Contains("name=\"s[Legal.PrivacyNotice]\"", page);
            Assert.Contains("name=\"s[Payment.TransferClabe]\"", page);
            Assert.Contains("name=\"s[Support.WhatsApp]\"", page);
            Assert.DoesNotContain("s[Home.HeroTitle]", page); // B5.3

            Task<HttpResponseMessage> Post(string bank, string clabe, string wa) => client.PostAsync("/admin/configuracion", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = AppFactory.AntiforgeryToken(page),
                ["s[Payment.TransferBank]"] = bank,
                ["s[Payment.TransferClabe]"] = clabe,
                ["s[Support.WhatsApp]"] = wa,
            }));

            var invalid = await (await Post("Banco de Prueba B4.1", "002010077777777772", "55 1234 5678")).Content.ReadAsStringAsync();
            Assert.Contains("La CLABE no es válida", invalid);
            Assert.Contains("No se guardó nada", invalid);
            Assert.Equal(originalBank, (await NoCache(scope)).OptionalText(SiteSettingKeys.TransferBank) ?? "");

            using var ok = await Post("Banco de Prueba B4.1", "002 010 07777777777 1", "+52 55 1234 5678");
            Assert.Equal("/admin/configuracion", ok.RequestMessage?.RequestUri?.AbsolutePath);
            var after = await NoCache(scope);
            Assert.Equal("Banco de Prueba B4.1", after.OptionalText(SiteSettingKeys.TransferBank));
            Assert.Equal("002010077777777771", after.OptionalText(SiteSettingKeys.TransferClabe));
            Assert.Equal("5512345678", after.OptionalText(SiteSettingKeys.SupportWhatsApp));
        }
        finally
        {
            await settings.SetAsync(SiteSettingKeys.TransferBank, originalBank, null, default);
            await settings.SetAsync(SiteSettingKeys.TransferClabe, originalClabe, null, default);
            await settings.SetAsync(SiteSettingKeys.SupportWhatsApp, originalWa, null, default);
        }

        static Task<SiteSettingsSnapshot> NoCache(IServiceScope scope)
        {
            scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>().Remove(SiteSettingsService.CacheKey);
            return scope.ServiceProvider.GetRequiredService<ISiteSettingsService>().GetAsync(default);
        }
    }

    [Fact]
    public async Task Configuracion_SinSettingsManage_Responde403()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Orders.View);

        using var response = await client.GetAsync("/admin/configuracion");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Privacidad_SubtitulosConDobleAlmohadilla()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISiteSettingsService>();
        var original = (await settings.GetAsync(default)).OptionalText(SiteSettingKeys.PrivacyNotice) ?? "";
        try
        {
            await settings.SetAsync(SiteSettingKeys.PrivacyNotice, "Primer párrafo.\n## Datos que recabamos\nSegundo párrafo.", null, default);
            var html = await factory.CreateClient().GetStringAsync("/privacidad");

            Assert.Contains("<h2>Datos que recabamos</h2>", html);
            Assert.Contains("<p>Segundo párrafo.</p>", html);
        }
        finally
        {
            await settings.SetAsync(SiteSettingKeys.PrivacyNotice, original, null, default);
        }
    }

    [Fact]
    public async Task Checks_B4_1_TodosEnOk()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var checks = scope.ServiceProvider.GetServices<IDevCheck>().Where(c => c.Block == "B4.1").ToList();

        Assert.Equal(4, checks.Count);
        foreach (var check in checks)
        {
            var result = await check.RunAsync(default);
            // «Ajustes capturados» avisa mientras falten el aviso o los datos de pago (A-009): en la BD de pruebas están vacíos.
            var allowed = check is SettingsCaptureCheck ? new[] { DevCheckStatus.Ok, DevCheckStatus.Warning } : [DevCheckStatus.Ok];
            Assert.True(allowed.Contains(result.Status), $"{check.Name}: {result.Status} · {result.Message} · {result.Details}");
        }
    }

    [GeneratedRegex("expires=([^;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExpiresRegex();

    [GeneratedRegex("data-av-csrf=\"([^\"]+)\"")]
    private static partial Regex CsrfRegex();
}
