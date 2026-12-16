using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.3 · /servicios de punta a punta: tarjetas en orden, «Próximamente», direcciones de categoría, analítica y checks.
[Collection(DatabaseCollection.Name)]
public partial class B2_3_ServicesTests(TestDatabaseFixture db)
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
    public async Task Servicios_TarjetasEnOrdenConConteo()
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync("/servicios");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h1>Servicios</h1>", html);
        Assert.Contains("Elige una categoría para explorar todo lo que tenemos.", html);
        Assert.Equal(["peliculas", "musica", "programas", "aplicaciones"], CardRegex().Matches(html).Select(m => m.Groups[1].Value));
        Assert.Contains("href=\"/servicios/musica\"", html);
        Assert.Contains("data-av-track=\"CategoryClick\" data-av-track-category=\"programas\"", html);
        Assert.Contains("48 servicios", html);
        Assert.Contains("Cine para cada momento", html);
        Assert.Contains("data-av-aside", html);                               // con aside (5A)
        Assert.DoesNotContain("data-av-under-construction", html);
    }

    [Fact]
    public async Task Servicios_TextosDesdeLaConfiguracion()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISiteSettingsService>();
        Assert.True((await settings.SetAsync(SiteSettingKeys.ServicesTitle, "Catálogo B2.3", null, default)).IsSuccess);
        try
        {
            Assert.Contains("<h1>Catálogo B2.3</h1>", await factory.CreateClient().GetStringAsync("/servicios"));
        }
        finally
        {
            await settings.SetAsync(SiteSettingKeys.ServicesTitle, "Servicios", null, default);
        }
    }

    [Fact]
    public async Task Servicios_CategoriaSinElementos_ProximamenteSinEnlace()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var repo = scope.ServiceProvider.GetRequiredService<ICatalogRepository>();
        var slug = "dev-" + Guid.NewGuid().ToString("N")[..8];
        var id = await catalog.SaveCategoryAsync(new CategoryInput(null, "Vacía " + slug, slug, "Sin elementos.", 999, "M", true), null, default);
        Assert.True(id.IsSuccess, id.Message);
        try
        {
            var html = await factory.CreateClient().GetStringAsync("/servicios");

            Assert.Matches($"<div class=\"av-category-card is-soon\" data-av-category=\"{slug}\" aria-disabled=\"true\">", html);
            Assert.DoesNotContain($"href=\"/servicios/{slug}\"", html);
            Assert.Contains("Próximamente", html);
        }
        finally
        {
            await repo.DeleteDevCategoryAsync(id.Value, default);
        }
    }

    [Fact]
    public async Task Servicios_RegistraPageView()
    {
        await using var factory = new AppFactory();
        var before = await CountEventsAsync("PageView", "\"page\":\"services\"");

        await factory.CreateClient().GetStringAsync("/servicios");

        Assert.Equal(before + 1, await CountEventsAsync("PageView", "\"page\":\"services\""));
    }

    [Fact]
    public async Task Categoria_Existente_MuestraSuPagina()
    {
        // Desde B2.4 la dirección muestra la página real de la categoría.
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync("/servicios/programas");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<h1>Programas</h1>", html);
        Assert.DoesNotContain("data-av-under-construction", html);
    }

    [Theory]
    [InlineData("/servicios/no-existe")]
    [InlineData("/servicios/no-existe/algo")]
    public async Task Categoria_Inexistente_404(string url)
    {
        await using var factory = new AppFactory();

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Analitica_CategoryClick_204()
    {
        await using var factory = new AppFactory();
        var marker = "dev-" + Guid.NewGuid().ToString("N")[..8];

        var response = await factory.CreateClient().PostAsJsonAsync("/api/analitica", new { type = "CategoryClick", category = marker });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, await CountEventsAsync("CategoryClick", marker));
    }

    [Fact]
    public async Task ChecksB23_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.3");

        Assert.NotNull(report);
        Assert.Equal(2, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }

    [GeneratedRegex("class=\"av-category-card\" href=\"/servicios/[a-z0-9-]+\" data-av-category=\"([a-z0-9-]+)\"")]
    private static partial Regex CardRegex();
}
