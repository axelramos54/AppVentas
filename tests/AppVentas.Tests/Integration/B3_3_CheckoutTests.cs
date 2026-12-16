using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F3/B3.3 · Agendar pedido y ticket por HTTP: formulario (validación, trampa, total cambiado, doble envío), ticket con token,
// pedidos recientes, aviso de privacidad y datos para transferir.
[Collection(DatabaseCollection.Name)]
public partial class B3_3_CheckoutTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    /// <summary>Categoría dev- con Alfa 120 y Beta 80 (total 200).</summary>
    private sealed class Scenario(AppFactory factory, int categoryId, int alfa, int beta) : IAsyncDisposable
    {
        public int Alfa => alfa;
        public int Beta => beta;

        public static async Task<Scenario> CreateAsync(AppFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Agendar " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, default);
            Assert.True(category.IsSuccess, category.Detail);
            var a = await catalog.SaveItemAsync(new ItemInput(null, category.Value, "Alfa", null, null, null, 120m, false, "Link", false, false, true, []), null, default);
            var b = await catalog.SaveItemAsync(new ItemInput(null, category.Value, "Beta", null, null, null, 80m, false, "Key", false, false, true, []), null, default);
            Assert.True(a.IsSuccess && b.IsSuccess);
            return new Scenario(factory, category.Value, a.Value, b.Value);
        }

        public async ValueTask DisposeAsync()
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [GeneratedRegex("data-av-csrf=\"([^\"]+)\"")]
    private static partial Regex CsrfRegex();

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex FormTokenRegex();

    [GeneratedRegex("name=\"RequestId\" value=\"([^\"]+)\"")]
    private static partial Regex RequestIdRegex();

    [GeneratedRegex("name=\"ExpectedTotal\" value=\"([^\"]+)\"")]
    private static partial Regex ExpectedTotalRegex();

    private static HttpClient NoRedirect(AppFactory factory) => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task AddAsync(HttpClient client, params int[] itemIds)
    {
        var token = CsrfRegex().Match(await client.GetStringAsync("/")).Groups[1].Value;
        foreach (var id in itemIds)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/carrito/elementos") { Content = JsonContent.Create(new { itemId = id }) };
            request.Headers.Add("RequestVerificationToken", token);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    /// <summary>Abre /carrito/agendar y devuelve los campos ocultos del formulario.</summary>
    private static async Task<Dictionary<string, string>> OpenFormAsync(HttpClient client)
    {
        var page = await client.GetStringAsync("/carrito/agendar");
        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = FormTokenRegex().Match(page).Groups[1].Value,
            ["RequestId"] = RequestIdRegex().Match(page).Groups[1].Value,
            ["ExpectedTotal"] = ExpectedTotalRegex().Match(page).Groups[1].Value,
        };
    }

    private static Dictionary<string, string> Valid(Dictionary<string, string> hidden, string name = "Ana Prueba") => new(hidden)
    {
        ["CustomerName"] = name,
        ["Phone"] = "55 1234 5678",
        ["Email"] = "ana@ejemplo.test",
        ["Notes"] = "Por la tarde",
    };

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Dictionary<string, string> fields) =>
        client.PostAsync("/carrito/agendar", new FormUrlEncodedContent(fields));

    [Fact]
    public async Task Agendar_CreaElPedidoVaciaElCarritoYAbreElTicket()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = NoRedirect(factory);
        await AddAsync(client, s.Alfa, s.Beta);

        var form = await OpenFormAsync(client);
        using var posted = await PostAsync(client, Valid(form));
        var location = posted.Headers.Location?.OriginalString ?? "";
        var ticketCookie = posted.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(RecentTickets.CookieName + "="));
        using var ticket = await client.GetAsync(location);
        var html = await ticket.Content.ReadAsStringAsync();
        var cart = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/carrito/resumen");
        var home = await client.GetStringAsync("/");
        var code = Regex.Match(location, "^/pedido/(AV-\\d{4}-[A-Z0-9]{4})\\?t=[A-Za-z0-9_-]{43}$").Groups[1].Value;

        Assert.Equal("200.00", form["ExpectedTotal"]);
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.NotEmpty(code);
        Assert.Contains("httponly", ticketCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, ticket.StatusCode);
        Assert.Equal("no-referrer", ticket.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("no-store", ticket.Headers.CacheControl?.ToString());
        Assert.Contains(code, html);
        Assert.Contains("Agendamos tu pedido", html);                                         // solo justo después de agendar
        Assert.Contains("Pendiente de pago", html);
        Assert.Contains("$200.00", html);
        Assert.Contains("Guarda este enlace para consultar tu pedido", html);
        Assert.Contains("•••• 5678", html);
        Assert.DoesNotContain("+525512345678", html);
        Assert.Contains("Recibir en Telegram", html);
        Assert.Contains("Próximamente", html);
        Assert.Equal(0, cart.GetProperty("count").GetInt32());
        Assert.Contains("Tus pedidos recientes", home);
        Assert.Contains(location, WebUtility.HtmlDecode(home));

        var again = await client.GetStringAsync(location);
        Assert.DoesNotContain("Agendamos tu pedido", again);                                  // al volver ya no se repite
    }

    [Theory]
    [InlineData("")]
    [InlineData("?t=abc")]
    [InlineData("?t=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task Ticket_SinElTokenCorrecto404(string query)
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = NoRedirect(factory);
        await AddAsync(client, s.Alfa);
        using var posted = await PostAsync(client, Valid(await OpenFormAsync(client)));
        var parts = posted.Headers.Location!.OriginalString.Split('?');
        var code = parts[0];

        var stranger = factory.CreateClient();
        using var response = await stranger.GetAsync(code + query);
        using var missing = await stranger.GetAsync("/pedido/AV-0000-ZZZZ?" + parts[1]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Agendar_ValidaCamposYNoCreaNada()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = NoRedirect(factory);
        await AddAsync(client, s.Alfa);
        var form = await OpenFormAsync(client);

        using var invalid = await PostAsync(client, new Dictionary<string, string>(form) { ["Phone"] = "123", ["Email"] = "sin-arroba" });
        var html = await invalid.Content.ReadAsStringAsync();
        using var noToken = await client.PostAsync("/carrito/agendar", new FormUrlEncodedContent(Valid(form).Where(kv => kv.Key != "__RequestVerificationToken")));
        using var trap = await PostAsync(client, new Dictionary<string, string>(Valid(form)) { ["Website"] = "http://spam.test" });
        var cart = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/carrito/resumen");

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("Escribe tu nombre.", html);
        Assert.Contains("Escribe un teléfono de 10 dígitos.", html);
        Assert.Contains("El correo no es válido.", html);
        Assert.Contains("value=\"sin-arroba\"", html);                                        // conserva lo capturado
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, trap.StatusCode);
        Assert.Equal("/carrito", trap.Headers.Location?.OriginalString);
        Assert.Equal(1, cart.GetProperty("count").GetInt32());                               // nada se agendó
    }

    [Fact]
    public async Task Agendar_ConTotalViejoPideConfirmarYDobleEnvioDaElMismoPedido()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = NoRedirect(factory);
        await AddAsync(client, s.Alfa);
        var form = await OpenFormAsync(client);                                               // total 120
        await AddAsync(client, s.Beta);                                                       // en otra pestaña: ahora 200

        using var stale = await PostAsync(client, Valid(form));
        var html = await stale.Content.ReadAsStringAsync();
        var confirm = new Dictionary<string, string>(Valid(form)) { ["ExpectedTotal"] = ExpectedTotalRegex().Match(html).Groups[1].Value };
        var first = PostAsync(client, confirm);
        var second = PostAsync(client, confirm);                                              // doble clic
        using var a = await first;
        using var b = await second;

        Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode);
        Assert.Contains("Los precios de tu carrito cambiaron.", html);
        Assert.Contains("$200.00", html);
        Assert.Contains("Confirmar con el total nuevo", html);
        Assert.Equal("200.00", confirm["ExpectedTotal"]);
        Assert.Equal(HttpStatusCode.Redirect, a.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, b.StatusCode);
        Assert.Equal(a.Headers.Location, b.Headers.Location);
    }

    [Fact]
    public async Task Agendar_SinCarritoRegresaAlCarrito()
    {
        await using var factory = new AppFactory();
        var client = NoRedirect(factory);

        using var response = await client.GetAsync("/carrito/agendar");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/carrito", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Agendar_ConSesionAsociaElPedidoALaCuentaYPrellenaElTelefono()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var userId = await factory.EnsureDevUserIdAsync(Roles.Administrator);
        var client = NoRedirect(factory);
        using (await AppFactory.LoginAsync(client, factory.DevPhone, factory.DevPassword)) { }
        await AddAsync(client, s.Alfa);

        var page = await client.GetStringAsync("/carrito/agendar");
        var form = await OpenFormAsync(client);
        using var posted = await PostAsync(client, Valid(form, "Cuenta Prueba"));
        var location = posted.Headers.Location!.OriginalString;
        using var scope = factory.Services.CreateScope();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var detail = (await orders.GetForCustomerAsync(location[8..20], location.Split("?t=")[1], default)).Value;

        Assert.Contains($"value=\"{factory.DevPhone[3..]}\"", page);
        Assert.NotNull(detail);
        Assert.Equal(userId, detail.Order.UserId);
    }

    [Fact]
    public async Task Ticket_MuestraDatosDeTransferenciaYPrivacidadElTextoConfigurado()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISiteSettingsService>();
        var keys = new Dictionary<string, string>
        {
            [SiteSettingKeys.TransferBank] = "Banco de Pruebas",
            [SiteSettingKeys.TransferBeneficiary] = "Titular de Pruebas",
            [SiteSettingKeys.TransferClabe] = "012180001234567897",
            [SiteSettingKeys.ReceiptInstructions] = "Envía tu comprobante por el medio de pruebas.",
            [SiteSettingKeys.PrivacyNotice] = "Primer párrafo de pruebas.\nSegundo párrafo de pruebas.",
        };
        try
        {
            var pendingPrivacy = await factory.CreateClient().GetStringAsync("/privacidad");
            foreach (var (key, value) in keys) Assert.True((await settings.SetAsync(key, value, null, default)).IsSuccess);

            var client = NoRedirect(factory);
            await AddAsync(client, s.Alfa);
            using var posted = await PostAsync(client, Valid(await OpenFormAsync(client)));
            var html = WebUtility.HtmlDecode(await client.GetStringAsync(posted.Headers.Location!.OriginalString));
            var privacy = await client.GetStringAsync("/privacidad");

            Assert.Contains("Aviso de privacidad en preparación.", pendingPrivacy);
            Assert.Contains("Banco de Pruebas", html);
            Assert.Contains("012 180 00123456789 7", html);
            Assert.Contains("data-av-copy=\"012180001234567897\"", html);
            Assert.Contains("Envía tu comprobante por el medio de pruebas.", html);
            Assert.DoesNotContain("En breve te compartiremos", html);
            Assert.Contains("<p>Primer párrafo de pruebas.</p>", WebUtility.HtmlDecode(privacy));
            Assert.Contains("<p>Segundo párrafo de pruebas.</p>", WebUtility.HtmlDecode(privacy));
        }
        finally
        {
            foreach (var key in keys.Keys) await settings.SetAsync(key, "", null, default);
        }
    }

    [Fact]
    public async Task ChecksB33_FlujoEnOkYDatosSinFallar()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B3.3");

        Assert.NotNull(report);
        Assert.Equal(2, report.Total);
        Assert.Equal(0, report.Fail);
        Assert.Equal("Ok", report.Results.Single(r => r.CheckId == "CheckoutFlowCheck").Status);
    }
}
