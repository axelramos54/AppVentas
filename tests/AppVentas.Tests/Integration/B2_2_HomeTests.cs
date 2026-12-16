using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;
using Dapper;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.2 · Inicio de punta a punta: textos desde dbo.SiteSettings, estantes, /servicios provisional,
// analítica (PageView y clics) y checks.
[Collection(DatabaseCollection.Name)]
public partial class B2_2_HomeTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    /// <summary>Conteo directo en logs.AnalyticsEvents (solo lectura de verificación en pruebas).</summary>
    private async Task<int> CountEventsAsync(string type, string contains)
    {
        await using var connection = await _db.ConnectionFactory.OpenAsync(default);
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM logs.AnalyticsEvents WHERE EventType = @type AND Data LIKE @pattern",
            new { type, pattern = "%" + contains + "%" });
    }

    private static async Task WithSettingAsync(AppFactory factory, string key, string value, string restore, Func<Task> body)
    {
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISiteSettingsService>();
        Assert.True((await settings.SetAsync(key, value, null, default)).IsSuccess);
        try
        {
            await body();
        }
        finally
        {
            await settings.SetAsync(key, restore, null, default);
        }
    }

    [Fact]
    public async Task Inicio_MuestraPrincipalYUnEstantePorCategoria()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("Encuentra lo que necesitas, listo para usar.", html);
        Assert.Contains("href=\"/servicios\">Ver servicios</a>", html);
        Assert.Equal(["peliculas", "musica", "programas", "aplicaciones"], ShelfRegex().Matches(html).Select(m => m.Groups[1].Value));
        Assert.Equal(4 * 8, CardRegex().Matches(html).Count);                   // 8 destacados por categoría en la demo
        Assert.Contains("href=\"/servicios/peliculas/", html);
        Assert.Contains("class=\"av-ph av-ph-", html);                           // marcador sin imagen
        Assert.Contains("Consultar precio", html);                               // i = 7 es destacado y sin precio
        Assert.Contains("data-av-track=\"ShelfViewAll\" data-av-track-category=\"musica\"", html);
        Assert.Contains("Cómo comprar en 3 pasos", html);                         // aside desde la configuración
    }

    [Fact]
    public async Task Inicio_TextosYMaximoSalenDeLaConfiguracion()
    {
        await using var factory = new AppFactory();
        await WithSettingAsync(factory, SiteSettingKeys.HeroTitle, "Título de prueba B2.2", "Encuentra lo que necesitas, listo para usar.", async () =>
            await WithSettingAsync(factory, SiteSettingKeys.ShelfMaxItems, "3", "10", async () =>
            {
                var html = await factory.CreateClient().GetStringAsync("/");

                Assert.Contains("<h1>Título de prueba B2.2</h1>", html);
                Assert.Equal(4 * 3, CardRegex().Matches(html).Count);
            }));
    }

    [Fact]
    public async Task Inicio_RegistraPageView()
    {
        await using var factory = new AppFactory();
        var before = await CountEventsAsync("PageView", "\"page\":\"home\"");

        await factory.CreateClient().GetStringAsync("/");

        Assert.Equal(before + 1, await CountEventsAsync("PageView", "\"page\":\"home\""));
    }

    [Theory]
    [InlineData("/servicios", "B2.3")]
    [InlineData("/servicios/peliculas", "B2.4")]
    [InlineData("/servicios/peliculas/sombras-de-ambar", "B2.5")]
    public async Task Servicios_EnConstruccion(string url, string block)
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"data-av-under-construction=\"{block}\"", html);
        Assert.Contains("noindex", response.Headers.GetValues("X-Robots-Tag"));
        Assert.DoesNotContain("data-av-aside", html);
    }

    [Theory]
    [InlineData("/servicios/Peliculas")]
    [InlineData("/servicios/peliculas/con%20espacio")]
    public async Task Servicios_SlugInvalido_404(string url)
    {
        await using var factory = new AppFactory();

        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Analitica_ClicValido_204YSeGuarda()
    {
        await using var factory = new AppFactory();
        var marker = "dev-" + Guid.NewGuid().ToString("N")[..8];

        var json = await factory.CreateClient().PostAsJsonAsync("/api/analitica", new { type = "ShelfItemClick", category = "peliculas", item = marker });
        var beacon = await factory.CreateClient().PostAsync("/api/analitica",
            new StringContent($"{{\"type\":\"ShelfViewAll\",\"category\":\"{marker}\"}}", Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.NoContent, json.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, beacon.StatusCode);
        Assert.Equal(1, await CountEventsAsync("ShelfItemClick", marker));
        Assert.Equal(1, await CountEventsAsync("ShelfViewAll", marker));
    }

    [Theory]
    [InlineData("{\"type\":\"OrderCreated\",\"category\":\"peliculas\"}")]
    [InlineData("{\"type\":\"ShelfViewAll\",\"category\":\"../x\"}")]
    [InlineData("no es json")]
    public async Task Analitica_Invalida_400(string body)
    {
        await using var factory = new AppFactory();

        var response = await factory.CreateClient().PostAsync("/api/analitica", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType); // API sin página de error (B1.5)
    }

    [Fact]
    public async Task Analitica_CuerpoGrande_SeRechaza()
    {
        await using var factory = new AppFactory();
        var body = "{\"type\":\"ShelfViewAll\",\"category\":\"" + new string('a', 2000) + "\"}";

        var response = await factory.CreateClient().PostAsync("/api/analitica", new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task ChecksB22_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.2");

        Assert.NotNull(report);
        Assert.Equal(4, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }

    [GeneratedRegex("data-av-shelf=\"([a-z0-9-]+)\"")]
    private static partial Regex ShelfRegex();

    [GeneratedRegex("data-av-track=\"ShelfItemClick\"")]
    private static partial Regex CardRegex();
}
