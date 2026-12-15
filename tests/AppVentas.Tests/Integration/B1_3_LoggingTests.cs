using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Areas.Dev.Controllers;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F1/B1.3 · SPs de logs, error provocado de punta a punta (página 500 + visor con RequestId),
// páginas 404, checks y ruta alternativa cuando la BD falla.
[Collection(DatabaseCollection.Name)]
public partial class B1_3_LoggingTests(TestDatabaseFixture db)
{
    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();

    [GeneratedRegex("data-request-id>([^<]+)<")]
    private static partial Regex RequestIdRegex();

    // El formulario del botón "Provocar un error de prueba", tal como lo envía el navegador.
    [GeneratedRegex("<form[^>]*data-provoke-form[^>]*>(.*?)</form>", RegexOptions.Singleline)]
    private static partial Regex ProvokeFormRegex();

    // ----- SPs -----

    [Fact]
    public async Task InsertErrorAsync_YGetById_DevuelveElMismoErrorConStackTrace()
    {
        var repository = db.CreateLogRepository();
        var requestId = $"{DevData.Prefix}{Guid.NewGuid():N}";

        var inserted = await repository.InsertErrorAsync(new ErrorLogDto
        {
            Level = "Critical", Source = $"{DevData.Prefix}Pruebas", Message = "Mensaje con acentos: ñ á", StackTrace = "pila",
            Path = "/x", UserId = 7, RequestId = requestId, Block = "B1.3",
        }, CancellationToken.None);
        var read = await repository.GetErrorByIdAsync(inserted.Value, CancellationToken.None);
        var byRequest = await repository.GetLatestErrorsAsync(new ErrorLogFilter(RequestId: requestId), CancellationToken.None);
        await repository.DeleteDevRowsAsync(CancellationToken.None);

        Assert.True(inserted.IsSuccess);
        var row = read.Value!;
        Assert.Equal("Mensaje con acentos: ñ á", row.Message);
        Assert.Equal("pila", row.StackTrace);
        Assert.Equal(7, row.UserId);
        Assert.InRange(row.OccurredAt, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(5));
        var listed = Assert.Single(byRequest.Value);
        Assert.Null(listed.StackTrace); // la lista no trae la pila
    }

    [Fact]
    public async Task GetLatestErrorsAsync_Filtros_FiltranPorBloqueNivelYTexto()
    {
        var repository = db.CreateLogRepository();
        var marker = Guid.NewGuid().ToString("N");
        foreach (var (level, block) in new[] { ("Warning", "B9.1"), ("Error", "B9.1"), ("Error", "B9.2") })
        {
            await repository.InsertErrorAsync(new ErrorLogDto
            {
                Level = level, Source = $"{DevData.Prefix}Filtros", Message = $"filtro {marker}", Block = block,
            }, CancellationToken.None);
        }

        var byText = await repository.GetLatestErrorsAsync(new ErrorLogFilter(Search: marker), CancellationToken.None);
        var byBlock = await repository.GetLatestErrorsAsync(new ErrorLogFilter(Block: "B9.1", Search: marker), CancellationToken.None);
        var byLevel = await repository.GetLatestErrorsAsync(new ErrorLogFilter(Block: "B9.1", Level: "Warning", Search: marker), CancellationToken.None);
        await repository.DeleteDevRowsAsync(CancellationToken.None);

        Assert.Equal(3, byText.Value.Count);
        Assert.Equal(2, byBlock.Value.Count);
        Assert.Single(byLevel.Value);
    }

    [Theory]
    [InlineData("Info", "Msg")]
    [InlineData("Error", "")]
    public async Task InsertErrorAsync_DatosInvalidos_DevuelveErrorDatosInvalidos(string level, string message)
    {
        var result = await db.CreateLogRepository().InsertErrorAsync(
            new ErrorLogDto { Level = level, Source = "S", Message = message }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(BusinessErrorCode.InvalidData, result.Code);
    }

    [Fact]
    public async Task GetErrorByIdAsync_NoExiste_DevuelveNoEncontrado()
    {
        var result = await db.CreateLogRepository().GetErrorByIdAsync(long.MaxValue, CancellationToken.None);

        Assert.Equal(BusinessErrorCode.NotFound, result.Code);
    }

    [Fact]
    public async Task InsertEventYAnalytics_JsonInvalidoOCanalInvalido_DevuelvenDatosInvalidos()
    {
        var repository = db.CreateLogRepository();

        var badEvent = await repository.InsertEventAsync(new EventLogDto { EventType = "X", Data = "{no json" }, CancellationToken.None);
        var badChannel = await repository.InsertAnalyticsEventAsync(new AnalyticsEventDto { EventType = "X", Channel = "Fax" }, CancellationToken.None);

        Assert.Equal(BusinessErrorCode.InvalidData, badEvent.Code);
        Assert.Equal(BusinessErrorCode.InvalidData, badChannel.Code);
    }

    [Fact]
    public async Task DeleteDevRowsAsync_BorraSoloLosRegistrosDev()
    {
        var repository = db.CreateLogRepository();
        var real = await repository.InsertEventAsync(new EventLogDto { EventType = "PruebaReal_B13" }, CancellationToken.None);
        await repository.InsertEventAsync(new EventLogDto { EventType = $"{DevData.Prefix}Borrar" }, CancellationToken.None);
        await repository.InsertAnalyticsEventAsync(new AnalyticsEventDto { EventType = $"{DevData.Prefix}Borrar", Channel = "Telegram" }, CancellationToken.None);

        var deleted = await repository.DeleteDevRowsAsync(CancellationToken.None);
        var remaining = await repository.GetLatestEventsAsync(500, null, CancellationToken.None);

        Assert.True(deleted.Value!.EventLogs >= 1);
        Assert.True(deleted.Value.AnalyticsEvents >= 1);
        Assert.Contains(remaining.Value, e => e.Id == real.Value);
        Assert.DoesNotContain(remaining.Value, e => e.EventType.StartsWith(DevData.Prefix, StringComparison.Ordinal));
    }

    // ----- Punta a punta -----

    private static async Task<HttpResponseMessage> ProvokeAsync(HttpClient client)
    {
        var page = await client.GetStringAsync("/dev/errores");
        var form = ProvokeFormRegex().Match(page);
        Assert.True(form.Success, "No se encontró el formulario de provocar error.");
        // El token debe venir dentro del propio formulario (si falta, el navegador recibe 400).
        var token = TokenRegex().Match(form.Groups[1].Value).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(token), "El formulario de provocar error no incluye el token antiforgery.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/dev/errores/provocar")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }),
        };
        request.Headers.Accept.ParseAdd("text/html");
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Provocar_ErrorNoControlado_MuestraPagina500YElVisorLoTieneConSuRequestId()
    {
        await using var factory = new AppFactory();
        var client = (await factory.CreateDevClientAsync());

        using var response = await ProvokeAsync(client);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Algo salió mal", html);
        Assert.Contains("Ir al inicio", html);
        Assert.DoesNotContain(DevErrorsController.ProvokedMessage, html); // el usuario no ve detalles técnicos

        var requestId = RequestIdRegex().Match(html).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(requestId));
        Assert.Equal(requestId, response.Headers.GetValues(AppLoggingExtensions.RequestIdHeader).Single());

        var stored = Assert.Single((await db.CreateLogRepository().GetLatestErrorsAsync(
            new ErrorLogFilter(RequestId: requestId), CancellationToken.None)).Value);
        Assert.Equal("B1.3", stored.Block);
        Assert.Equal("/dev/errores/provocar", stored.Path);
        Assert.Contains(DevErrorsController.ProvokedMessage, stored.Message);

        var viewer = await client.GetStringAsync($"/dev/errores?requestId={Uri.EscapeDataString(requestId)}");
        Assert.Contains(requestId, viewer);
        Assert.Contains($"/dev/errores/{stored.Id}", viewer);

        var detail = await client.GetStringAsync($"/dev/errores/{stored.Id}");
        Assert.Contains("Stack trace", detail);
        Assert.Contains(nameof(DevErrorsController.Provoke), detail);

        var blockPage = await client.GetStringAsync("/dev/bloque/B1.3");
        Assert.Contains($"/dev/errores/{stored.Id}", blockPage);
    }

    [Fact]
    public async Task Provocar_BdNoDisponible_MuestraPagina500YGuardaEnArchivoAlternativo()
    {
        await using var factory = new AppFactory
        {
            Overrides = new()
            {
                ["ConnectionStrings:AppVentas"] = @"Server=.\SQLEXPRESS;Database=AppVentas_NoExiste_B13;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=5;",
            },
        };
        var client = factory.CreateSignedInClient();

        using var response = await ProvokeAsync(client);
        var html = await response.Content.ReadAsStringAsync();
        var requestId = RequestIdRegex().Match(html).Groups[1].Value;

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Algo salió mal", html);
        var fallback = factory.Services.GetRequiredService<FallbackLogWriter>();
        Assert.StartsWith(factory.StorageRoot, fallback.Folder);
        var record = Assert.Single(fallback.ReadLatest(10), r => r.RequestId == requestId);
        Assert.Equal("B1.3", record.Block);
        Assert.False(string.IsNullOrEmpty(record.DatabaseError));

        var viewer = await client.GetStringAsync("/dev/errores");
        Assert.Contains("No se pudieron leer los errores", viewer);
        Assert.Contains(requestId, viewer);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Get_RutaInexistente_MuestraPagina404Amigable(string environment)
    {
        await using var factory = new AppFactory { Environment = environment };

        using var response = await factory.CreateClient().GetAsync("/esta/ruta/no-existe");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("No encontramos esta página", html);
        Assert.Contains("Ir al inicio", html);
        Assert.DoesNotContain("data-request-id", html);
        Assert.True(response.Headers.Contains(AppLoggingExtensions.RequestIdHeader));
    }

    [Fact]
    public async Task Get_DevEnProduccion_MuestraLa404Amigable()
    {
        await using var factory = new AppFactory { Environment = "Production" };

        using var response = await factory.CreateClient().GetAsync("/dev/errores");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("No encontramos esta página", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_Error500Directo_RespondeConEseCodigo()
    {
        await using var factory = new AppFactory();

        using var response = await factory.CreateClient().GetAsync("/error/500");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Algo salió mal", await response.Content.ReadAsStringAsync());
    }

    // ----- Checks -----

    [Fact]
    public async Task GetChecks_B13_TodosEnOkYSinDatosDevRemanentes()
    {
        await using var factory = new AppFactory();

        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B1.3");

        Assert.NotNull(report);
        Assert.Equal(4, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message}"));

        var leftovers = await db.CreateLogRepository().GetLatestAnalyticsEventsAsync(500, $"{DevData.Prefix}{AnalyticsEventTypes.PageView}", null, CancellationToken.None);
        Assert.Empty(leftovers.Value);
    }

    [Fact]
    public async Task GetChecks_B13_ServidorNoLocal_OmiteLosChecksQueEscriben()
    {
        await using var factory = new AppFactory
        {
            Overrides = new() { ["ConnectionStrings:AppVentas"] = "Server=db85479.public.databaseasp.net;Database=db85479;User Id=x;Password=y;" },
        };

        var report = await factory.CreateSignedInClient().GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B1.3");

        Assert.NotNull(report);
        var writers = report.Results.Where(r => r.CheckId != nameof(FallbackLogFolderCheck)).ToList();
        Assert.Equal(3, writers.Count);
        Assert.All(writers, r =>
        {
            Assert.Equal("Warning", r.Status);
            Assert.Contains("A-017", r.Message);
            Assert.DoesNotContain("Password", r.Message);
        });
    }
}
