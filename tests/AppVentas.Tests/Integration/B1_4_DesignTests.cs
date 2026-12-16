using System.Net;
using System.Net.Http.Json;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Tests.Integration;

// F1/B1.4 · Layout público, páginas de error con el nuevo estilo, /dev/diseno y checks.
[Collection(DatabaseCollection.Name)]
public class B1_4_DesignTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    [Fact]
    public async Task Inicio_TieneScriptDeTemaAntesDeLosCssYElOrdenCorrecto()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/");

        var script = html.IndexOf("data-av-theme-script", StringComparison.Ordinal);
        var firstCss = html.IndexOf("rel=\"stylesheet\"", StringComparison.Ordinal);
        Assert.InRange(script, 0, firstCss);

        var tokens = html.IndexOf("/css/tokens.css", StringComparison.Ordinal);
        var overrides = html.IndexOf("/css/bootstrap-overrides.css", StringComparison.Ordinal);
        var components = html.IndexOf("/css/components.css", StringComparison.Ordinal);
        var site = html.IndexOf("/css/site.css", StringComparison.Ordinal);
        Assert.True(tokens > 0 && tokens < overrides && overrides < components && components < site, "Orden de CSS incorrecto.");
    }

    [Fact]
    public async Task Inicio_TieneNavAsideYPieConElNombreElegido()
    {
        await using var factory = new AppFactory();
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("<html lang=\"es-MX\">", html);
        Assert.Contains("data-av-nav", html);
        Assert.Contains("appventas<span class=\"av-brand-dot\"", html);
        Assert.Contains("data-av-theme-menu", html);
        Assert.Contains("data-av-cart", html);
        Assert.Contains("data-av-aside", html);
        Assert.Contains("Cómo comprar en 3 pasos", html);
        Assert.Contains("¿Necesitas ayuda?", html);
        Assert.Contains("class=\"av-footer\"", html);
        Assert.Contains("aria-current=\"page\"", html); // Inicio marcado
        // La tarjeta de promoción aparece solo si hay una vigente (B2.6 4A; la demo la trae). Sin horario configurado, no se muestra.
        using var scope = factory.Services.CreateScope();
        var highlighted = await scope.ServiceProvider.GetRequiredService<AppVentas.Web.Infrastructure.Catalog.ICatalogService>().GetHighlightedPromotionAsync(default);
        Assert.True(highlighted.IsSuccess, highlighted.Message);
        Assert.Equal(highlighted.Value is not null, html.Contains("data-av-promotion", StringComparison.Ordinal));
        Assert.DoesNotContain("data-av-support-hours", html);
    }

    [Fact]
    public async Task Inicio_ConHorarioConfigurado_LoMuestraEnElAside()
    {
        // Desde B2.2 el horario vive en dbo.SiteSettings (Aside.SupportHours); se restaura al terminar.
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<ISiteSettingsService>();
        Assert.True((await settings.SetAsync(SiteSettingKeys.AsideSupportHours, "Lunes a viernes, 9:00 a 18:00", null, default)).IsSuccess);
        try
        {
            var html = await factory.CreateClient().GetStringAsync("/");

            Assert.Contains("data-av-support-hours>Atención: Lunes a viernes, 9:00 a 18:00", html);
        }
        finally
        {
            await settings.SetAsync(SiteSettingKeys.AsideSupportHours, "", null, default);
        }
    }

    [Theory]
    [InlineData("/no-existe", HttpStatusCode.NotFound)]
    [InlineData("/error/500", HttpStatusCode.InternalServerError)]
    public async Task PaginasDeError_UsanElLayoutNuevoSinAside(string url, HttpStatusCode status)
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(status, response.StatusCode);
        Assert.Contains("class=\"av-error\"", html);
        Assert.Contains("data-av-nav", html);
        Assert.Contains("Ir al inicio", html);
        Assert.DoesNotContain("data-av-aside", html);
    }

    [Theory]
    [InlineData("/css/tokens.css", "text/css")]
    [InlineData("/css/bootstrap-overrides.css", "text/css")]
    [InlineData("/css/components.css", "text/css")]
    [InlineData("/js/site.js", "text/javascript")]
    [InlineData("/favicon.svg", "image/svg+xml")]
    [InlineData("/fonts/inter/files/inter-latin-wght-normal.woff2", "font/woff2")]
    public async Task ArchivosDelSistemaDeDiseno_SeSirven(string url, string contentType)
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task DevDiseno_MuestraTodosLosComponentesEnAmbosTemas()
    {
        await using var factory = new AppFactory();
        var html = await (await factory.CreateDevClientAsync()).GetStringAsync("/dev/diseno");

        Assert.Contains("data-dev-theme-panel=\"light\"", html);
        Assert.Contains("data-dev-theme-panel=\"dark\"", html);
        foreach (var marker in new[]
        {
            "btn btn-primary", "av-btn-secondary", "av-btn-icon", "av-chip", "av-segmented", "av-card-media",
            "av-card-featured", "is-invalid", "invalid-feedback", "data-av-toast", "av-skeleton", "av-sheet",
            "id=\"dev-modal\"", "data-av-promotion", "data-av-support-hours", "data-dev-contrast",
        })
        {
            Assert.Contains(marker, html);
        }

        foreach (var status in DesignCatalog.OrderStatuses)
        {
            Assert.Contains($"data-av-status=\"{status.Code}\"", html);
        }

        Assert.Contains("data-dev-contrast-summary=\"ok\"", html);
        // El campo con error está asociado a su mensaje.
        Assert.Contains("aria-describedby=\"light-telefono-error\"", html);
        Assert.Contains("id=\"light-telefono-error\"", html);
    }

    [Fact]
    public async Task DevDiseno_FueraDeDevelopment_Responde404()
    {
        await using var factory = new AppFactory { Environment = "Production" };
        var response = await factory.CreateClient().GetAsync("/dev/diseno");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChecksB14_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B1.4");

        Assert.NotNull(report);
        Assert.Equal(3, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }

    [Fact]
    public async Task DevBloqueB14_EnlazaALaPaginaDeDiseno()
    {
        await using var factory = new AppFactory();
        var html = await (await factory.CreateDevClientAsync()).GetStringAsync("/dev/bloque/B1.4");

        Assert.Contains("href=\"/dev/diseno\"", html);
        Assert.Contains("Layout y script de tema", html);
    }
}
