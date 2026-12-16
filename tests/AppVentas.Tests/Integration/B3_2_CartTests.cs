using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F3/B3.2 · Carrito contra la BD y por HTTP: cookie del invitado, token antifalsificación, reglas de paquetes (4A, 7A),
// lo no disponible (5A), combinación al iniciar sesión (6A) y la página /carrito (con y sin JavaScript).
[Collection(DatabaseCollection.Name)]
public partial class B3_2_CartTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    /// <summary>Categoría dev- con botón de paquetes, 5 elementos (Alfa 100 con −10 %, Beta 80, Gama 60, Delta 40, Epsilon 70),
    /// uno «Consultar precio» y el paquete «3 por 150».</summary>
    private sealed class Scenario(AppFactory factory, int categoryId, string slug, Dictionary<string, int> items, int onRequest, string bundle) : IAsyncDisposable
    {
        public int CategoryId => categoryId;
        public string Slug => slug;
        public Dictionary<string, int> Items => items;
        public int OnRequest => onRequest;
        public string Bundle => bundle;

        public static async Task<Scenario> CreateAsync(AppFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var slug = CatalogCodes.DevSlugPrefix + suffix;
            var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Carrito " + suffix, slug, null, null, "M", true), null, default);
            Assert.True(category.IsSuccess, category.Detail);
            var action = await catalog.SaveActionAsync(new CategoryActionInput(null, category.Value, CatalogCodes.ActionTypes.Bundle, null, null, true, 1, null), null, default);
            Assert.True(action.IsSuccess, action.Detail);
            var items = new Dictionary<string, int>();
            foreach (var (name, price) in new[] { ("Alfa", 100m), ("Beta", 80m), ("Gama", 60m), ("Delta", 40m), ("Epsilon", 70m) })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, name, null, null, null, price, false, "Link", false, false, true, []), null, default);
                Assert.True(item.IsSuccess, item.Detail);
                items[name] = item.Value;
            }
            var ask = await catalog.SaveItemAsync(new ItemInput(null, category.Value, "Consultar", null, null, null, null, true, "Link", false, false, true, []), null, default);
            var promo = await catalog.SavePromotionAsync(new PromotionInput(null, category.Value, "Diez", null, "Percent", 10m, "Items", null, null, true, [items["Alfa"]]), null, default);
            var bundle = "tres-" + suffix;
            var saved = await catalog.SaveBundleAsync(new BundleInput(null, category.Value, "Tres " + suffix, bundle, null, 3, 150m, "Category", null, null, null, true, []), null, default);
            Assert.True(ask.IsSuccess && promo.IsSuccess && saved.IsSuccess);
            return new Scenario(factory, category.Value, slug, items, ask.Value, bundle);
        }

        public async ValueTask DisposeAsync()
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [GeneratedRegex("data-av-csrf=\"([^\"]+)\"")]
    private static partial Regex CsrfRegex();

    private static async Task<string> TokenAsync(HttpClient client) => CsrfRegex().Match(await client.GetStringAsync("/")).Groups[1].Value;

    private static HttpRequestMessage Request(HttpMethod method, string url, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (token is not null) request.Headers.Add("RequestVerificationToken", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Json)> SendAsync(HttpClient client, HttpMethod method, string url, string? token, object? body = null)
    {
        using var response = await client.SendAsync(Request(method, url, token, body));
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length > 0 && text[0] == '{' ? JsonDocument.Parse(text).RootElement.Clone() : default);
    }

    private static int Count(JsonElement json) => json.GetProperty("summary").GetProperty("count").GetInt32();

    [Fact]
    public async Task Invitado_LeerNoCreaCookieYModificarExigeToken()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = factory.CreateClient();

        using var summary = await client.GetAsync("/api/carrito/resumen");
        var noToken = await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", null, new { itemId = s.Items["Beta"] });
        var badToken = await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", "x", new { itemId = s.Items["Beta"] });
        var token = await TokenAsync(client);
        using var added = await client.SendAsync(Request(HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Beta"] }));
        var addedJson = await added.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        Assert.Equal(0, (await summary.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("count").GetInt32());
        Assert.False(summary.Headers.Contains("Set-Cookie") && summary.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith(CartIdentity.CookieName)));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.Status);
        Assert.Equal(HttpStatusCode.BadRequest, badToken.Status);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var cookie = added.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(CartIdentity.CookieName + "="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, Count(addedJson));
        Assert.Equal("Agregado al carrito", addedJson.GetProperty("message").GetString());
        Assert.Equal([s.Items["Beta"]], addedJson.GetProperty("summary").GetProperty("itemIds").EnumerateArray().Select(e => e.GetInt32()));
    }

    [Fact]
    public async Task Api_ElementosPaquetesYConflictos()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = factory.CreateClient();
        var token = await TokenAsync(client);
        Task<(HttpStatusCode Status, JsonElement Json)> Item(int id) => SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = id });
        Task<(HttpStatusCode Status, JsonElement Json)> Bundle(int? replace, params string[] names) =>
            SendAsync(client, HttpMethod.Post, "/api/carrito/paquetes", token, new { category = s.Slug, bundle = s.Bundle, items = names, replace });

        using var first = await client.SendAsync(Request(HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Alfa"] }));
        var guest = GuestFrom(first);
        var alfa = (Status: first.StatusCode, Json: await first.Content.ReadFromJsonAsync<JsonElement>());
        var again = await Item(s.Items["Alfa"]);
        var beta = await Item(s.Items["Beta"]);
        var ask = await Item(s.OnRequest);
        var missing = await Item(int.MaxValue);
        var shortBundle = await Bundle(null, "beta", "gama");
        var bundle = await Bundle(null, "beta", "gama", "delta");
        var betaAgain = await Item(s.Items["Beta"]);
        var twice = await Bundle(null, "beta", "alfa", "epsilon");
        var foreignCategory = await SendAsync(client, HttpMethod.Post, "/api/carrito/paquetes", token, new { category = "no-existe", bundle = s.Bundle, items = new[] { "a" } });

        Assert.Equal(1, Count(alfa.Json));
        Assert.False(again.Json.GetProperty("changed").GetBoolean());
        Assert.Equal("Ya estaba en tu carrito", again.Json.GetProperty("message").GetString());
        Assert.Equal(2, Count(beta.Json));
        Assert.Equal(HttpStatusCode.BadRequest, ask.Status);                                  // B3.1 5A
        Assert.Equal(HttpStatusCode.NotFound, missing.Status);
        Assert.Equal("Este paquete lleva exactamente 3 elementos.", shortBundle.Json.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.OK, bundle.Status);
        Assert.Equal(2, Count(bundle.Json));                                                   // Beta absorbida (4A)
        Assert.Contains("«Beta» ya va en el paquete", bundle.Json.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Conflict, betaAgain.Status);
        Assert.Contains("ya está en tu paquete", betaAgain.Json.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Conflict, twice.Status);
        Assert.Equal(HttpStatusCode.NotFound, foreignCategory.Status);

        // Cambiar selección (7A) en la misma línea; con una línea ajena, 404.
        using var scope = factory.Services.CreateScope();
        var carts = scope.ServiceProvider.GetRequiredService<ICartService>();
        var cart = (await carts.GetAsync(CartOwner.ForGuest(guest), default)).Value;
        var line = cart.Lines.Single(l => l.Line.IsBundle).Line.CartItemId;
        var changed = await Bundle(line, "gama", "delta", "epsilon");
        var foreign = await Bundle(int.MaxValue, "gama", "delta", "epsilon");
        cart = (await carts.GetAsync(CartOwner.ForGuest(guest), default)).Value;

        Assert.Equal("Paquete actualizado", changed.Json.GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status);
        Assert.Equal(2, cart.Count);
        Assert.Equal(["Delta", "Epsilon", "Gama"], cart.Lines.Single(l => l.Line.IsBundle).Components.Select(c => c.Name).Order());
        Assert.Equal(240m, cart.Total);                                                        // Alfa 90 + paquete 150
        Assert.Equal(270m, cart.Subtotal);
    }

    /// <summary>El Guid del invitado en la cookie av_cart de una respuesta.</summary>
    private static Guid GuestFrom(HttpResponseMessage response) =>
        Guid.ParseExact(response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(CartIdentity.CookieName + "="))
            .Split(';')[0][(CartIdentity.CookieName.Length + 1)..], "N");

    [Fact]
    public async Task Pagina_ResumenTotalesYQuitarSinJavaScript()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var empty = await client.GetStringAsync("/carrito");
        var token = await TokenAsync(client);
        await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Alfa"] });
        await SendAsync(client, HttpMethod.Post, "/api/carrito/paquetes", token, new { category = s.Slug, bundle = s.Bundle, items = new[] { "beta", "gama", "delta" } });
        var page = await client.GetStringAsync("/carrito");
        var form = Regex.Match(page, "action=\"/carrito/quitar/(\\d+)\"[^>]*>\\s*<input name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        using var removed = await client.PostAsync($"/carrito/quitar/{form.Groups[1].Value}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = form.Groups[2].Value }));
        var after = await client.GetStringAsync("/carrito");

        Assert.Contains("Tu carrito está vacío.", empty);
        Assert.Contains("2 servicios", page);
        Assert.Contains("$240.00", page);                                                     // total
        Assert.Contains("$280.00", page);                                                     // subtotal 100 + 80 + 60 + 40
        Assert.Contains("Ahorras $30.00", page);                                              // paquete 180 → 150
        Assert.Contains("Agendar pedido", page);
        Assert.DoesNotContain("Ya no disponible", page);
        Assert.True(form.Success, "No se encontró el formulario para quitar.");
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Equal("/carrito", removed.Headers.Location?.OriginalString);
        Assert.Contains("1 servicio", after);
    }

    [Fact]
    public async Task NoDisponible_SeMarcaNoCuentaYBloqueaAgendar()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = factory.CreateClient();
        var token = await TokenAsync(client);
        await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Alfa"] });
        await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Epsilon"] });
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICatalogService>().SetActiveAsync(CatalogOrderable.Item, s.CategoryId, s.Items["Epsilon"], false, null, default);
        }

        var page = await client.GetStringAsync("/carrito");

        Assert.Contains("Ya no disponible", page);
        Assert.Contains("No cuenta", page);
        Assert.Contains("Quita lo que ya no está disponible para continuar.", page);
        Assert.Matches("class=\"btn btn-primary btn-lg av-cart-checkout\"[^>]*disabled", page);
        Assert.Contains("$90.00", page);                                                      // solo Alfa con −10 %
    }

    [Fact]
    public async Task IniciarSesion_SumaElCarritoDeInvitadoSinRepetidos()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var userId = await factory.EnsureDevUserIdAsync(Roles.Administrator);
        using var scope = factory.Services.CreateScope();
        var carts = scope.ServiceProvider.GetRequiredService<ICartService>();
        var user = CartOwner.ForUser(userId);

        // La cuenta ya tenía Gama suelta y un paquete Beta, Delta, Epsilon.
        await carts.AddItemAsync(user, s.Items["Gama"], default);
        await carts.AddBundleAsync(user, s.CategoryId, s.Slug, s.Bundle, ["beta", "delta", "epsilon"], null, default);

        // El invitado: Alfa (nueva) y Gama (repetida: no se duplica).
        var client = factory.CreateClient();
        var token = await TokenAsync(client);
        await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Alfa"] });
        await SendAsync(client, HttpMethod.Post, "/api/carrito/elementos", token, new { itemId = s.Items["Gama"] });
        using var login = await AppFactory.LoginAsync(client, factory.DevPhone, factory.DevPassword);
        var merged = (await carts.GetAsync(user, default)).Value;
        var guestSummary = await client.GetFromJsonAsync<JsonElement>("/api/carrito/resumen");

        Assert.Equal(["Alfa", "Gama", "Tres " + s.Slug[CatalogCodes.DevSlugPrefix.Length..]], merged.Lines.Select(l => l.Line.Name).Order());
        Assert.Equal(3, guestSummary.GetProperty("count").GetInt32());                        // con sesión, el de la cuenta
    }

    [Fact]
    public async Task Combinar_PaqueteDelInvitadoAbsorbeSueltosYElQueChocaSeDescarta()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var userId = await factory.EnsureDevUserIdAsync(Roles.Customer);
        using var scope = factory.Services.CreateScope();
        var carts = scope.ServiceProvider.GetRequiredService<ICartService>();
        var user = CartOwner.ForUser(userId);
        var guest = CartOwner.ForGuest(Guid.NewGuid());
        var empty = CartOwner.ForGuest(Guid.NewGuid());

        await carts.AddItemAsync(user, s.Items["Beta"], default);                             // la absorberá el paquete del invitado
        await carts.AddBundleAsync(guest, s.CategoryId, s.Slug, s.Bundle, ["beta", "gama", "delta"], null, default);
        await carts.AddItemAsync(guest, s.Items["Alfa"], default);
        await carts.MergeAsync(guest.AnonymousId!.Value, userId, default);
        await carts.MergeAsync(empty.AnonymousId!.Value, userId, default);                    // sin carrito de invitado: nada
        var merged = (await carts.GetAsync(user, default)).Value;
        var gone = (await carts.GetSummaryAsync(guest, default)).Value;

        Assert.Equal(2, merged.Count);
        Assert.True(merged.Lines.Single(l => l.Line.IsBundle).Components.Any(c => c.Name == "Beta"));
        Assert.DoesNotContain(merged.Lines, l => l.Line.Name == "Beta");
        Assert.Equal(0, gone.Count);                                                          // el de invitado se borra

        // Un usuario con carrito se puede borrar (Carts.UserId ON DELETE CASCADE).
        var deleted = await scope.ServiceProvider.GetRequiredService<IAuthRepository>().DeleteDevUserAsync(userId, default);
        Assert.True(deleted.IsSuccess, deleted.Detail);
        Assert.Equal(0, (await carts.GetSummaryAsync(user, default)).Value.Count);
    }

    [Fact]
    public async Task ChecksB32_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B3.2");

        Assert.NotNull(report);
        Assert.Equal(2, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }
}
