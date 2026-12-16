using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.6 · Promociones y paquetes con los datos demo: tarjetas de oferta, filtro «Promociones», precio tachado,
// modo armado, cotización, analítica, aside del Inicio y checks.
// Demo: Programas tiene «Kora a $99» (fijo) y «−10 %» (categoría), y los paquetes «3 programas por $349» y «Dúo Kora por $199».
[Collection(DatabaseCollection.Name)]
public partial class B2_6_OffersTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private async Task<int> CountEventsAsync(string type, string contains)
    {
        await using var connection = await _db.ConnectionFactory.OpenAsync(default);
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM logs.AnalyticsEvents WHERE EventType = @type AND Data LIKE @pattern",
            new { type, pattern = "%" + contains + "%" });
    }

    [Fact]
    public async Task Categoria_TarjetasDeOfertas()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/servicios/programas");

        Assert.Contains("data-av-offers", html);
        Assert.Contains("data-av-toggle=\"promociones\"", html);
        Assert.Contains("Hasta −68 %", html);                                                // Kora Lab: $309 → $99
        Assert.Contains("href=\"/servicios/programas?paquete=tres-programas\"", html);
        Assert.Contains("href=\"/servicios/programas?paquete=duo-kora\"", html);
        Assert.Contains("ahorra hasta $668.00", html);                                         // 3 más caros ($1,017) − $349
        Assert.DoesNotContain("data-av-bundle-bar", html);
        // Promociones y Paquete no van en la barra de botones.
        Assert.DoesNotContain("class=\"av-chip \" data-av-toggle=\"promociones\"", html);
    }

    [Fact]
    public async Task Categoria_SinPaquetes_SoloPromociones()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/servicios/aplicaciones");

        Assert.Contains("data-av-toggle=\"promociones\"", html);
        Assert.DoesNotContain("?paquete=", html);
        Assert.DoesNotContain("Liquidación", html);                                            // la vencida no aparece
    }

    [Fact]
    public async Task FiltroPromociones_SoloRebajados()
    {
        await using var factory = new AppFactory();
        var page = await factory.CreateClient().GetStringAsync("/servicios/peliculas?promociones=1");
        var fragment = await factory.CreateClient().GetAsync("/api/catalogo/peliculas/elementos?promociones=1&pagina=1");
        var cells = await fragment.Content.ReadAsStringAsync();

        Assert.Contains("aria-pressed=\"true\"", page);
        Assert.Equal("11", fragment.Headers.GetValues("X-Av-Total").Single());                 // sagas Ecos y Mareas con precio
        Assert.Equal(11, Regex.Matches(cells, "data-av-item-cell").Count);
        Assert.Equal(11, Regex.Matches(cells, "data-av-promo-badge").Count);
        Assert.Equal(11, Regex.Matches(cells, "<del class=\"av-price-was\">").Count);
    }

    [Fact]
    public async Task FiltroPromociones_SinPromocionesSeIgnora()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var pages = scope.ServiceProvider.GetRequiredService<AppVentas.Web.Services.ICategoryPageService>();
        var (_, view) = await pages.FindAsync("musica", default);
        var (state, offers) = await pages.ResolveStateAsync(view!, new Microsoft.AspNetCore.Http.QueryCollection(
            new Dictionary<string, Microsoft.Extensions.Primitives.StringValues> { ["paquete"] = "no-existe", ["promociones"] = "1" }), default);

        Assert.Null(state.Bundle);                                                              // paquete inexistente: fuera
        Assert.True(state.OnlyPromotions);                                                      // Música sí tiene promoción
        Assert.Single(offers.Bundles);
    }

    [Fact]
    public async Task Detalle_PrecioTachadoYPorcentaje()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/api/catalogo/programas/detalle/kora-editor");

        Assert.Contains("$99.00", html);
        Assert.Contains("<del class=\"av-price-was\"><span class=\"visually-hidden\">antes </span>$149.00</del>", html);
        Assert.Contains("−34 %", html);
        Assert.DoesNotContain("av-detail-promo-end", html);                                    // «Kora a $99» no termina
    }

    [Fact]
    public async Task Detalle_PromocionConFin()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/api/catalogo/programas/detalle/nimbo-editor");

        Assert.Contains("av-detail-promo-end", html);                                          // «−10 %» termina en 14 días
        Assert.Contains("Promoción hasta el", html);
    }

    [Fact]
    public async Task ModoArmado_BarraYBotones()
    {
        await using var factory = new AppFactory();
        var before = await CountEventsAsync("BundleStart", "\"bundle\":\"duo-kora\"");
        var response = await factory.CreateClient().GetAsync("/servicios/programas?paquete=duo-kora");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<title>Dúo Kora por $199 · Programas · appventas</title>", html);
        Assert.Contains("data-bundle=\"duo-kora\" data-bundle-count=\"2\" data-bundle-price=\"199.00\"", html);
        Assert.Contains("data-av-bundle-bar", html);
        Assert.Contains("0 de 2 elegidos", html);
        Assert.DoesNotContain("data-av-offers", html);                                         // en el armado no hay tarjetas
        Assert.Equal(5, Regex.Matches(html, "data-av-bundle-toggle=").Count);                   // solo la línea Kora
        Assert.DoesNotContain("data-av-promo-badge", html);                                    // en el paquete manda su precio (7A)
        Assert.Contains("data-price=\"149.00\"", html);
        Assert.Equal(before + 1, await CountEventsAsync("BundleStart", "\"bundle\":\"duo-kora\""));
    }

    [Fact]
    public async Task ModoArmado_PaqueteInexistente_PaginaNormal()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/servicios/programas?paquete=no-existe");

        Assert.DoesNotContain("data-av-bundle-bar", html);
        Assert.Contains("data-av-offers", html);
        Assert.Contains("data-bundle=\"\"", html);
    }

    [Fact]
    public async Task ModoArmado_FragmentoConBotones()
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync("/api/catalogo/musica/elementos?paquete=cinco-albumes&pagina=2");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal("46", response.Headers.GetValues("X-Av-Total").Single());                // 48 menos 2 «Consultar precio»
        Assert.Equal(Regex.Matches(html, "data-av-item-cell").Count, Regex.Matches(html, "data-av-bundle-toggle=").Count);
    }

    [Fact]
    public async Task Cotizar_Correcta_RegistraBundleComplete()
    {
        await using var factory = new AppFactory();
        var before = await CountEventsAsync("BundleComplete", "\"bundle\":\"tres-programas\"");
        var response = await factory.CreateClient().GetAsync("/api/catalogo/programas/paquetes/tres-programas/cotizar?elementos=kora-editor,kora-lab,kora-studio");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(349m, json.GetProperty("price").GetDecimal());
        Assert.Equal(667m, json.GetProperty("normalTotal").GetDecimal());                       // 149 + 309 + 209 (precios normales, 7A)
        Assert.Equal(318m, json.GetProperty("savings").GetDecimal());
        Assert.Equal("$318.00", json.GetProperty("savingsText").GetString());
        Assert.Equal(before + 1, await CountEventsAsync("BundleComplete", "\"bundle\":\"tres-programas\""));
    }

    [Theory]
    [InlineData("tres-programas", "kora-editor,kora-lab", "exactamente 3")]
    [InlineData("tres-programas", "kora-editor,kora-editor,kora-lab", "repetidos")]
    [InlineData("duo-kora", "kora-editor,nimbo-editor", "no entra")]
    public async Task Cotizar_SeleccionInvalida_400ConMotivo(string bundle, string items, string reason)
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync($"/api/catalogo/programas/paquetes/{bundle}/cotizar?elementos={items}");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(reason, json.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("/api/catalogo/programas/paquetes/no-existe/cotizar?elementos=kora-editor,kora-lab")]
    [InlineData("/api/catalogo/peliculas/paquetes/tres-programas/cotizar?elementos=a,b,c")]       // Películas no tiene paquetes
    [InlineData("/api/catalogo/no-existe/paquetes/x/cotizar?elementos=a")]
    public async Task Cotizar_PaqueteInexistente_404(string url)
    {
        await using var factory = new AppFactory();

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Analitica_AgregarYQuitarDelPaquete()
    {
        await using var factory = new AppFactory();
        var marker = "dev-" + Guid.NewGuid().ToString("N")[..8];
        var client = factory.CreateClient();

        var add = await client.PostAsJsonAsync("/api/analitica", new { type = "BundleItemAdd", category = "musica", bundle = "cinco-albumes", item = marker });
        var remove = await client.PostAsJsonAsync("/api/analitica", new { type = "BundleItemRemove", category = "musica", bundle = "cinco-albumes", item = marker });
        var bad = await client.PostAsJsonAsync("/api/analitica", new { type = "BundleItemAdd", category = "musica", item = marker });

        Assert.Equal(HttpStatusCode.NoContent, add.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(1, await CountEventsAsync("BundleItemAdd", marker));
        Assert.Equal(1, await CountEventsAsync("BundleItemRemove", marker));
    }

    [Fact]
    public async Task Inicio_AsideConLaPromocionVigente()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("data-av-promotion", html);
        Assert.Contains("Apps de temporada", html);                                            // la que termina antes (7 días)
        Assert.Contains("href=\"/servicios/aplicaciones?promociones=1\"", html);
        Assert.Contains("data-av-promo-badge", html);                                          // estantes con precio rebajado
    }

    [Fact]
    public async Task PreciosParaF3_ElMasBajoGana()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var view = (await catalog.GetCategoryAsync("programas", default)).Value!;
        var kora = (await catalog.GetItemsAsync(new ItemQuery { CategoryId = view.Category.Id, Search = "kora", PageSize = 10 }, default)).Value.Items;

        var prices = await catalog.GetItemPricesAsync(kora.Select(i => i.Id).ToList(), default);

        Assert.True(prices.IsSuccess, prices.Message);
        Assert.Equal(6, prices.Value.Count);
        var priced = prices.Value.Where(p => !p.IsPriceOnRequest).ToList();
        Assert.Equal(5, priced.Count);
        Assert.All(priced, p => Assert.Equal(99m, p.CurrentPrice));                            // $99 fijo gana al −10 %
        Assert.Null(prices.Value.Single(p => p.IsPriceOnRequest).CurrentPrice);                // «Consultar precio»: sin promoción
    }

    [Fact]
    public async Task ChecksB26_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.6");

        Assert.NotNull(report);
        Assert.Equal(3, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }
}
