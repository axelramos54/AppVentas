using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Models.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F1/B1.2 · Hub /dev de punta a punta: páginas, endpoint JSON, antiforgery y 404 fuera de Development.
[Collection(DatabaseCollection.Name)]
public class B1_2_DevHubTests(TestDatabaseFixture db) : IClassFixture<AppFactory>
{
    private readonly TestDatabaseFixture _db = db;

    private static AppFactory Factory(string environment = "Development") => new() { Environment = environment };

    [Theory]
    [InlineData("/dev", "Hub de desarrollador")]
    [InlineData("/dev/bloque/B1.1", "Conexión a la BD")]
    [InlineData("/dev/bloque/B1.2", "Endpoint JSON de checks")]
    [InlineData("/dev/bloque/b1.2", "Descubrimiento de checks")]
    public async Task Get_PaginasDevEnDevelopment_Responden200(string url, string expectedText)
    {
        await using var factory = Factory();
        var html = await (await factory.CreateDevClientAsync()).GetStringAsync(url);

        Assert.Contains(expectedText, html);
    }

    [Fact]
    public async Task Get_IndiceDev_MuestraTodasLasFasesYBloques()
    {
        await using var factory = Factory();
        var html = await (await factory.CreateDevClientAsync()).GetStringAsync("/dev");

        foreach (var block in DevCatalog.Phases.SelectMany(p => p.Blocks))
        {
            Assert.Contains($"/dev/bloque/{block.Id}", html);
        }
    }

    [Theory]
    [InlineData("/dev/bloque/B9.9")]
    [InlineData("/dev/api/checks?bloque=B9.9")]
    public async Task Get_BloqueInexistente_Responde404(string url)
    {
        await using var factory = Factory();
        var response = await (await factory.CreateDevClientAsync()).GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("B1.1", 3)]
    [InlineData("B1.2", 2)]
    public async Task GetChecks_BloqueConChecks_DevuelveJsonConTodosEnOk(string block, int expectedTotal)
    {
        await using var factory = Factory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>($"/dev/api/checks?bloque={block}");

        Assert.NotNull(report);
        Assert.Equal(block, report.Bloque);
        Assert.Equal(expectedTotal, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message}"));
    }

    [Fact]
    public async Task GetChecks_SinBloque_EjecutaTodosLosChecks()
    {
        await using var factory = Factory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks");

        Assert.NotNull(report);
        Assert.True(report.Total >= 5);
        Assert.Contains(report.Results, r => r.Block == "B1.1");
        Assert.Contains(report.Results, r => r.Block == "B1.2");
    }

    [Theory]
    [InlineData("Production", "/dev")]
    [InlineData("Production", "/dev/bloque/B1.1")]
    [InlineData("Production", "/dev/api/checks?bloque=B1.1")]
    [InlineData("Staging", "/dev")]
    [InlineData("Staging", "/dev/api/checks")]
    public async Task Get_DevFueraDeDevelopment_Responde404(string environment, string url)
    {
        await using var factory = Factory(environment);
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_DevSinCadenaDeConexion_CargaYElCheckDeConexionFalla()
    {
        await using var factory = new AppFactory
        {
            Overrides = new() { ["ConnectionStrings:AppVentas"] = "" },
        };
        var client = factory.CreateSignedInClient();

        var page = await client.GetAsync("/dev/bloque/B1.1");
        var report = await client.GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B1.1");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var connection = Assert.Single(report!.Results, r => r.CheckId == nameof(DatabaseConnectionCheck));
        Assert.Equal("Fail", connection.Status);
        Assert.Contains("Falta la cadena de conexión", connection.Message);
    }

    [Fact]
    public async Task PostProbar_SinTokenAntiforgery_Responde400()
    {
        await using var factory = Factory();
        var response = await (await factory.CreateDevClientAsync()).PostAsync("/dev/probar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["bloque"] = "B1.1" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostProbar_ConToken_EjecutaUnCheckYGuardaElResultado()
    {
        await using var factory = Factory();
        var client = (await factory.CreateDevClientAsync());
        var page = await client.GetStringAsync("/dev/bloque/B1.1");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(token));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/dev/probar")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["bloque"] = "B1.1",
                ["check"] = nameof(DatabaseConnectionCheck),
            }),
        };
        request.Headers.Add("RequestVerificationToken", token);
        var response = await client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        var report = await response.Content.ReadFromJsonAsync<DevCheckReportDto>();
        var run = Assert.Single(report!.Results);
        Assert.Equal("Ok", run.Status);

        var store = factory.Services.GetRequiredService<DevCheckResultStore>();
        Assert.NotNull(store.Get(nameof(DatabaseConnectionCheck)));
    }
}
