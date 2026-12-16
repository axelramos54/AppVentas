using System.Net;
using System.Net.Http.Json;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.5 · Panel de detalle: entrada directa (categoría + hoja abierta), fragmento de la hoja, contenido,
// enlaces que filtran, «Más de…», 404 y analítica ItemView.
[Collection(DatabaseCollection.Name)]
public class B2_5_ItemDetailTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private async Task<int> CountEventsAsync(string type, string contains)
    {
        await using var connection = await _db.ConnectionFactory.OpenAsync(default);
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM logs.AnalyticsEvents WHERE EventType = @type AND Data LIKE @pattern",
            new { type, pattern = "%" + contains + "%" });
    }

    /// <summary>Primer elemento de la categoría (por nombre) y su detalle, leídos con los servicios reales.</summary>
    private static async Task<ItemDetailViewModel> FirstDetailAsync(AppFactory factory, string category)
    {
        using var scope = factory.Services.CreateScope();
        var pages = scope.ServiceProvider.GetRequiredService<AppVentas.Web.Services.ICategoryPageService>();
        var (_, view) = await pages.FindAsync(category, default);
        var first = (await pages.GetPagesAsync(view!, CatalogState.Empty, 1, 1, default)).Value.Items[0];
        return (await pages.GetDetailAsync(view!, first.Slug, default)).Model!;
    }

    [Fact]
    public async Task EntradaDirecta_CategoriaConLaHojaAbierta()
    {
        await using var factory = new AppFactory();
        var detail = await FirstDetailAsync(factory, "peliculas");

        var response = await factory.CreateClient().GetAsync(detail.Url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<title>{detail.Item.Name} · appventas</title>", html);
        Assert.Contains("<meta name=\"description\"", html);
        Assert.Contains("data-open-on-load=\"true\"", html);
        Assert.Contains($"data-av-detail-item=\"{detail.Item.Slug}\"", html);
        Assert.Contains("<h1>Películas</h1>", html);                       // la categoría detrás
        Assert.Contains("data-av-grid", html);
        Assert.False(response.Headers.Contains("X-Robots-Tag"));            // ya no es provisional
    }

    [Fact]
    public async Task Fragmento_ContenidoCompleto()
    {
        await using var factory = new AppFactory();
        var detail = await FirstDetailAsync(factory, "peliculas");

        var response = await factory.CreateClient().GetAsync($"/api/catalogo/peliculas/detalle/{detail.Item.Slug}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("<html", html);
        Assert.Contains("id=\"detalle-titulo\"", html);
        Assert.Contains(detail.Delivery.Text, html);
        Assert.Contains("data-av-share", html);
        Assert.Contains(detail.CanAddToCart ? "Agregar al carrito" : "Preguntar", html);
        // B3.2: «Agregar al carrito» ya funciona; «Disponible pronto» solo queda en «Preguntar» (bots, F6).
        Assert.Contains(detail.CanAddToCart ? $"data-av-cart-add=\"{detail.Item.Id}\"" : "data-av-toast=\"Disponible pronto\"", html);
        Assert.Contains("data-av-apply-filter data-av-key=\"genre\"", html);  // atributo con botón: enlace
        Assert.Contains("href=\"/servicios/peliculas?director=", html);     // «Más de {director}»
        Assert.Contains("Más de ", html);
        Assert.InRange(detail.CreatorLinks.Count, 1, 2);
        Assert.All(detail.CreatorLinks, l => Assert.Equal("director", l.Key));
    }

    [Fact]
    public async Task Fragmento_SinPrecio_Preguntar()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var view = (await catalog.GetCategoryAsync("musica", default)).Value!;
        var page = await catalog.GetItemsAsync(new ItemQuery { CategoryId = view.Category.Id, PageSize = 100 }, default);
        var onRequest = page.Value.Items.First(i => i.IsPriceOnRequest);

        var html = await factory.CreateClient().GetStringAsync($"/api/catalogo/musica/detalle/{onRequest.Slug}");

        Assert.Contains("Consultar precio", html);
        Assert.Contains("Preguntar", html);
        Assert.DoesNotContain("Agregar al carrito", html);
    }

    [Theory]
    [InlineData("/servicios/peliculas/no-existe")]
    [InlineData("/api/catalogo/peliculas/detalle/no-existe")]
    [InlineData("/api/catalogo/no-existe/detalle/algo")]
    public async Task Inexistente_404(string url)
    {
        await using var factory = new AppFactory();

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ElementoDeOtraCategoria_404()
    {
        await using var factory = new AppFactory();
        var detail = await FirstDetailAsync(factory, "musica");

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/servicios/peliculas/{detail.Item.Slug}")).StatusCode);
    }

    [Fact]
    public async Task ItemView_HojaYDirecta()
    {
        await using var factory = new AppFactory();
        var detail = await FirstDetailAsync(factory, "programas");
        var slug = detail.Item.Slug;
        var sheetBefore = await CountEventsAsync("ItemView", $"\"item\":\"{slug}\",\"source\":\"hoja\"");
        var directBefore = await CountEventsAsync("ItemView", $"\"item\":\"{slug}\",\"source\":\"directa\"");
        var client = factory.CreateClient();

        await client.GetStringAsync($"/api/catalogo/programas/detalle/{slug}");
        await client.GetStringAsync(detail.Url);

        Assert.Equal(sheetBefore + 1, await CountEventsAsync("ItemView", $"\"item\":\"{slug}\",\"source\":\"hoja\""));
        Assert.Equal(directBefore + 1, await CountEventsAsync("ItemView", $"\"item\":\"{slug}\",\"source\":\"directa\""));
    }

    [Fact]
    public async Task Categoria_TieneLaHojaCerrada()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/servicios/peliculas");

        Assert.Contains("data-av-detail-sheet", html);
        Assert.Contains("data-open-on-load=\"false\"", html);
        Assert.Contains("data-detail-endpoint=\"/api/catalogo/peliculas/detalle/\"", html);
        Assert.DoesNotContain("data-av-detail-item=", html);
    }

    [Fact]
    public async Task ChecksB25_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.5");

        Assert.NotNull(report);
        Assert.Equal(3, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }
}
