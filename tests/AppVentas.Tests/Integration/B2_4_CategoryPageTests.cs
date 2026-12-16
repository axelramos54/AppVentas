using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.4 · Página de categoría de punta a punta: barra de botones, estado en la dirección, fragmentos por página,
// recargar varias páginas, recomendaciones, analítica de búsqueda y de botones, estados vacíos y checks.
[Collection(DatabaseCollection.Name)]
public partial class B2_4_CategoryPageTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private async Task<int> CountEventsAsync(string type, string contains)
    {
        await using var connection = await _db.ConnectionFactory.OpenAsync(default);
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM logs.AnalyticsEvents WHERE EventType = @type AND Data LIKE @pattern",
            new { type, pattern = "%" + contains + "%" });
    }

    private static int Cells(string html) => CellRegex().Matches(html).Count;

    [Fact]
    public async Task Categoria_PrimeraPaginaYBarraDeBotones()
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync("/servicios/peliculas");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h1>Películas</h1>", html);
        Assert.Equal(ItemQuery.DefaultPageSize, Cells(html));
        Assert.Contains("data-has-more=\"true\"", html);
        Assert.Contains("data-av-menu-toggle=\"accion-", html);                 // Director / Reparto / Género
        Assert.Contains("data-av-toggle=\"nuevos\"", html);                     // Estrenos
        Assert.Contains("data-av-toggle=\"colecciones\"", html);
        Assert.Contains("data-av-segment=\"quality\"", html);                   // Calidad
        Assert.Contains("data-av-recommend-open", html);
        Assert.Contains("data-av-track=\"ActionClick\" data-av-track-category=\"peliculas\" data-av-track-action=\"Genre\"", html);
        Assert.Contains("style=\"--av-card-min: var(--av-card-l)\"", html);     // GridSize L
        Assert.Contains("48 servicios", html);
        Assert.DoesNotContain("data-av-aside", html);                           // sin aside (7A)
        Assert.Contains("/js/catalog.js", html);
    }

    [Fact]
    public async Task Categoria_FiltrosDesdeLaDireccion()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var view = (await catalog.GetCategoryAsync("peliculas", default)).Value!;
        var genre = (await catalog.GetFilterValuesAsync(view.Category.Id, "genre", default)).Value[0];

        var html = await factory.CreateClient().GetStringAsync($"/servicios/peliculas?genre={Uri.EscapeDataString(genre.Value)}&orden=nuevos&ignorar=1");

        Assert.Equal(genre.ItemCount, Cells(html));
        Assert.Contains($"data-av-remove=\"genre\" data-av-value=\"{genre.Value}\"", html);   // chip coral con ×
        Assert.Matches("class=\"av-chip is-active\" data-av-toggle=\"nuevos\"\\s+aria-pressed=\"true\"", html);
        Assert.Contains(genre.ItemCount == 1 ? "1 servicio" : $"{genre.ItemCount} servicios", html);
    }

    [Fact]
    public async Task Fragmento_Paginas1a3_ConCabeceras()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateClient();

        var p1 = await client.GetAsync("/api/catalogo/peliculas/elementos?pagina=1");
        var p2 = await client.GetAsync("/api/catalogo/peliculas/elementos?pagina=2");
        var p3 = await client.GetAsync("/api/catalogo/peliculas/elementos?pagina=3");
        var h1 = await p1.Content.ReadAsStringAsync();
        var h2 = await p2.Content.ReadAsStringAsync();

        Assert.Equal("48", p1.Headers.GetValues("X-Av-Total").Single());
        Assert.Equal("1", p1.Headers.GetValues("X-Av-Has-More").Single());
        Assert.Equal("0", p2.Headers.GetValues("X-Av-Has-More").Single());
        Assert.Equal(24, Cells(h1));
        Assert.Equal(24, Cells(h2));
        Assert.Empty(HrefRegex().Matches(h1).Select(m => m.Value).Intersect(HrefRegex().Matches(h2).Select(m => m.Value)));
        Assert.Equal(0, Cells(await p3.Content.ReadAsStringAsync()));
        Assert.DoesNotContain("<html", h1);                                       // fragmento, sin layout
    }

    [Fact]
    public async Task Fragmento_RecargaVariasPaginas()
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync("/api/catalogo/musica/elementos?pagina=1&paginas=2");

        Assert.Equal(48, Cells(await response.Content.ReadAsStringAsync()));
        Assert.Equal("2", response.Headers.GetValues("X-Av-Page").Single());
        Assert.Equal("0", response.Headers.GetValues("X-Av-Has-More").Single());
    }

    [Theory]
    [InlineData("/api/catalogo/no-existe/elementos", HttpStatusCode.NotFound)]
    [InlineData("/api/catalogo/peliculas/elementos?pagina=0", HttpStatusCode.BadRequest)]
    [InlineData("/servicios/no-existe", HttpStatusCode.NotFound)]
    public async Task Errores(string url, HttpStatusCode expected)
    {
        await using var factory = new AppFactory();

        Assert.Equal(expected, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Recomendados_DestacadosAlAzar()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/api/catalogo/peliculas/recomendados");

        Assert.Equal(3, Cells(html));                                              // {"count":3} en la demo
    }

    [Fact]
    public async Task Busqueda_SeRegistraNormalizadaYSinResultados()
    {
        await using var factory = new AppFactory();
        var marker = "zq" + Guid.NewGuid().ToString("N")[..6];
        var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/catalogo/peliculas/elementos?q={marker.ToUpperInvariant()}%20%C3%81&pagina=1");
        await client.GetAsync($"/api/catalogo/peliculas/elementos?q={marker}&pagina=1&paginas=2");   // restaurar: no cuenta
        await client.GetAsync("/api/catalogo/peliculas/elementos?q=a&pagina=1");                      // 1 carácter: no cuenta

        Assert.Equal("0", response.Headers.GetValues("X-Av-Total").Single());
        Assert.Equal(1, await CountEventsAsync("Search", $"\"q\":\"{marker} a\""));
        Assert.Equal(1, await CountEventsAsync("SearchNoResults", marker));
    }

    [Fact]
    public async Task Pagina_RegistraVisitaYBusqueda()
    {
        await using var factory = new AppFactory();
        var marker = "zw" + Guid.NewGuid().ToString("N")[..6];

        await factory.CreateClient().GetStringAsync($"/servicios/musica?q={marker}");

        Assert.True(await CountEventsAsync("PageView", "\"category\":\"musica\"") >= 1);
        Assert.Equal(1, await CountEventsAsync("Search", marker));
    }

    [Fact]
    public async Task Analitica_ActionClick_204()
    {
        await using var factory = new AppFactory();
        var marker = "dev-" + Guid.NewGuid().ToString("N")[..8];

        var response = await factory.CreateClient().PostAsJsonAsync("/api/analitica", new { type = "ActionClick", category = marker, action = "Genre" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, await CountEventsAsync("ActionClick", marker));
    }

    [Fact]
    public async Task CategoriaVacia_EstadoVacioYPromocionesOcultas()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var repo = scope.ServiceProvider.GetRequiredService<ICatalogRepository>();
        var slug = "dev-" + Guid.NewGuid().ToString("N")[..8];
        var id = await catalog.SaveCategoryAsync(new CategoryInput(null, "Vacía " + slug, slug, null, 999, "S", true), null, default);
        Assert.True(id.IsSuccess, id.Message);
        try
        {
            Assert.True((await catalog.SaveActionAsync(new CategoryActionInput(null, id.Value, "Promotions", null, null, true, 1, null), null, default)).IsSuccess);
            Assert.True((await catalog.SaveActionAsync(new CategoryActionInput(null, id.Value, "Popular", null, null, true, 2, null), null, default)).IsSuccess);

            var html = await factory.CreateClient().GetStringAsync($"/servicios/{slug}");

            Assert.Contains("data-av-empty-category", html);
            Assert.DoesNotContain("data-av-grid", html);
            Assert.Contains("data-av-toggle=\"populares\"", html);
            Assert.DoesNotContain("data-av-track-action=\"Promotions\"", html);          // sin promociones vigentes no hay tarjeta (B2.6 4A)
        }
        finally
        {
            await repo.DeleteDevCategoryAsync(id.Value, default);
        }
    }

    [Fact]
    public async Task ChecksB24_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.4");

        Assert.NotNull(report);
        Assert.Equal(3, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }

    [GeneratedRegex("data-av-item-cell")]
    private static partial Regex CellRegex();

    [GeneratedRegex("href=\"/servicios/[a-z0-9-]+/[a-z0-9-]+\"")]
    private static partial Regex HrefRegex();
}
