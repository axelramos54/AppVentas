using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F3/B3.6 · Entrega al cliente por HTTP: «Tus entregables» en el ticket, descarga firmada, claves que se muestran a petición,
// registro para el admin y archivos vencidos.
[Collection(DatabaseCollection.Name)]
public partial class B3_6_CustomerDeliveryTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private const string PlainKey = "CLAVE-PRUEBA-1234";
    private static readonly byte[] FileBytes = Enumerable.Range(0, 3000).Select(i => (byte)(i % 251)).ToArray();

    /// <summary>Pedido de invitado con Clave, Archivo y Enlace, pagado y con sus tres entregas registradas (opcionalmente «Enviada»).</summary>
    private sealed class Scenario(AppFactory factory, int categoryId, OrderCreated order, int adminId) : IAsyncDisposable
    {
        public OrderCreated Order => order;
        public string TicketUrl => TicketLinks.Url(order.Code, order.AccessToken);

        public static async Task<Scenario> CreateAsync(AppFactory factory, bool send)
        {
            var adminId = await factory.EnsureDevUserIdAsync(Roles.Administrator);
            using var scope = factory.Services.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Entregas " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, default);
            Assert.True(category.IsSuccess, category.Detail);
            var ids = new List<int>();
            foreach (var (name, type) in new[] { ("Clave Eco", "Key"), ("Archivo Eco", "File"), ("Enlace Eco", "Link") })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, name, null, null, null, 50m, false, type, false, false, true, []), null, default);
                Assert.True(item.IsSuccess, item.Detail);
                ids.Add(item.Value);
            }

            var phone = "+5255" + Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var created = await scope.ServiceProvider.GetRequiredService<IOrderService>()
                .CreateAsync(new OrderCreateInput("Laura Méndez", phone, null, null, ids.Select(OrderLineInput.Item).ToList()), default);
            Assert.True(created.IsSuccess, created.Detail);

            var admin = scope.ServiceProvider.GetRequiredService<IOrderAdminService>();
            Assert.True((await admin.ChangeStatusAsync(created.Value.Id, OrderStatuses.ToFulfill, "Pago verificado", adminId, null, default)).IsSuccess);
            var view = (await admin.GetAsync(created.Value.Code, default)).Value!;
            foreach (var line in view.Detail.Deliverables)
            {
                var input = line.DeliveryType switch
                {
                    "Key" => new DeliveryInput(DeliveryInput.Key, PlainKey, null, null),
                    "File" => new DeliveryInput(DeliveryInput.Upload, null, new MemoryStream(FileBytes), "eco-austral.zip"),
                    _ => new DeliveryInput(DeliveryInput.Link, "https://descargas.example.com/eco", null, null),
                };
                var saved = await admin.SaveDeliveryAsync(view, line.Id, input, adminId, default);
                Assert.True(saved.IsSuccess, saved.Detail);
            }

            var scenario = new Scenario(factory, category.Value, created.Value, adminId);
            if (send) await scenario.ChangeAsync(OrderStatuses.Sent);
            return scenario;
        }

        public async Task ChangeAsync(string status, string? comment = null)
        {
            using var scope = factory.Services.CreateScope();
            var changed = await scope.ServiceProvider.GetRequiredService<IOrderAdminService>().ChangeStatusAsync(order.Id, status, comment, adminId, null, default);
            Assert.True(changed.IsSuccess, changed.Detail);
        }

        public async Task<OrderDetail> DetailAsync()
        {
            using var scope = factory.Services.CreateScope();
            return (await scope.ServiceProvider.GetRequiredService<IOrderService>().GetAsync(order.Id, default)).Value!;
        }

        public async ValueTask DisposeAsync()
        {
            using var scope = factory.Services.CreateScope();
            var files = scope.ServiceProvider.GetRequiredService<IOrderFileStore>();
            foreach (var d in (await DetailAsync()).Deliveries.Where(d => d.DeliveryType == "File")) files.Delete(d.Value);
            await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [GeneratedRegex("<form method=\"post\" action=\"(/pedido/[^\"]+/descargar)\">\\s*<input name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex DownloadFormRegex();

    [GeneratedRegex("data-av-key-show=\"([^\"]+)\"")]
    private static partial Regex KeyShowRegex();

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();

    private static HttpClient Guest(AppFactory factory) => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<HttpClient> AdminAsync(AppFactory factory)
    {
        await factory.EnsureDevUserIdAsync(Roles.Administrator);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (await AppFactory.LoginAsync(client, factory.DevPhone, factory.DevPassword)) { }
        return client;
    }

    private static FormUrlEncodedContent Form(string antiforgery, string token) => new(new Dictionary<string, string>
    {
        ["__RequestVerificationToken"] = antiforgery,
        [TicketLinks.TokenParam] = token,
    });

    [Fact]
    public async Task Ticket_PorRealizar_DicePreparando_SinEntregables()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: false);

        var html = await Guest(factory).GetStringAsync(s.TicketUrl);

        Assert.Contains("data-av-deliveries-preparing", html);
        Assert.Contains("Estamos preparando tus entregas", html);
        Assert.DoesNotContain("/descargar", html);
        Assert.DoesNotContain("data-av-key-show", html);
        Assert.DoesNotContain("descargas.example.com", html);
    }

    [Fact]
    public async Task Ticket_Enviada_MuestraLosTresTipos_SinRevelarLaClave()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);

        var html = await Guest(factory).GetStringAsync(s.TicketUrl);

        Assert.Contains("Tus entregables", html);
        Assert.Matches(DownloadFormRegex(), html);
        Assert.Contains("eco-austral.zip", html);
        Assert.Contains("3 KB", html);
        Assert.Contains("data-av-key-show", html);
        Assert.Contains("Consulta tu clave en el sitio.", html); // versión impresa
        Assert.DoesNotContain(PlainKey, html);
        Assert.Contains("href=\"https://descargas.example.com/eco\" target=\"_blank\" rel=\"noopener noreferrer\"", html);
        Assert.Contains("data-av-files-until", html); // «Descarga tus archivos antes del …»
        Assert.DoesNotContain("data-av-support", html); // sin WhatsApp de soporte capturado
        Assert.Contains("src=\"/js/ticket-deliveries.js", html);
        Assert.DoesNotContain(s.Order.AccessToken, DownloadFormRegex().Match(html).Groups[1].Value); // el token no va en la dirección
    }

    [Fact]
    public async Task Descargar_SinAntifalsificacion_400()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);
        var file = (await s.DetailAsync()).Deliveries.Single(d => d.DeliveryType == "File");

        using var response = await Guest(factory).PostAsync($"/pedido/{s.Order.Code}/entregas/{file.Id}/descargar",
            new FormUrlEncodedContent(new Dictionary<string, string> { [TicketLinks.TokenParam] = s.Order.AccessToken }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Descargar_RedirigeAEnlaceFirmado_ServidoComoAdjunto_YElAdminLoVe()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);
        var guest = Guest(factory);
        var match = DownloadFormRegex().Match(await guest.GetStringAsync(s.TicketUrl));

        using var post = await guest.PostAsync(match.Groups[1].Value, Form(match.Groups[2].Value, s.Order.AccessToken));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var location = post.Headers.Location!.OriginalString;
        Assert.StartsWith("/pedido/descarga/", location);
        Assert.DoesNotContain(s.Order.AccessToken, location);

        using var download = await guest.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/octet-stream", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("eco-austral.zip", download.Content.Headers.ContentDisposition?.FileNameStar ?? download.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("no-store", download.Headers.CacheControl!.ToString());
        Assert.Equal(FileBytes, await download.Content.ReadAsByteArrayAsync());

        var admin = await AdminAsync(factory);
        var detail = await admin.GetStringAsync($"/admin/pedidos/{s.Order.Code}");
        Assert.Contains("Descargado por el cliente 1 vez", detail);
        Assert.Contains("El cliente descargó", detail);
        Assert.Contains("data-av-retention", detail);
    }

    [Fact]
    public async Task MostrarClave_DevuelveElValor_ConTokenCorrecto_YQuedaParaElAdmin()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);
        var guest = Guest(factory);
        var html = await guest.GetStringAsync(s.TicketUrl);
        var url = KeyShowRegex().Match(html).Groups[1].Value;
        var antiforgery = TokenRegex().Match(html).Groups[1].Value;

        using var wrong = await guest.PostAsync(url, Form(antiforgery, "x" + s.Order.AccessToken[1..]));
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);
        Assert.DoesNotContain(PlainKey, await wrong.Content.ReadAsStringAsync());

        using var shown = await guest.PostAsync(url, Form(antiforgery, s.Order.AccessToken));
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.Contains("no-store", shown.Headers.CacheControl!.ToString());
        Assert.Equal(PlainKey, (await shown.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("value").GetString());

        var detail = await (await AdminAsync(factory)).GetStringAsync($"/admin/pedidos/{s.Order.Code}");
        Assert.Contains("Mostrada al cliente 1 vez", detail);
        Assert.Contains("El cliente mostró la clave", detail);
    }

    [Fact]
    public async Task EnlaceFirmado_InventadoOVencido_404ConPagina_YTrasCorregir_NoDescarga()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);
        var file = (await s.DetailAsync()).Deliveries.Single(d => d.DeliveryType == "File");
        var guest = Guest(factory);

        using var forged = await guest.GetAsync("/pedido/descarga/no-es-una-firma");
        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        Assert.Contains("No pudimos descargar el archivo", await forged.Content.ReadAsStringAsync());

        var protector = factory.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(CustomerDeliveryService.DownloadPurpose).ToTimeLimitedDataProtector();
        var expired = protector.Protect($"{s.Order.Id}:{file.Id}", DateTimeOffset.UtcNow.AddSeconds(-5));
        using var late = await guest.GetAsync("/pedido/descarga/" + expired);
        Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
        Assert.Contains("venció", await late.Content.ReadAsStringAsync());

        // Un enlace firmado válido deja de servir si el pedido vuelve a «Por realizar» («Corregir entrega»).
        var valid = protector.Protect($"{s.Order.Id}:{file.Id}", DateTimeOffset.UtcNow.AddMinutes(5));
        await s.ChangeAsync(OrderStatuses.ToFulfill, "Corrección");
        using var corrected = await guest.GetAsync("/pedido/descarga/" + valid);
        Assert.Equal(HttpStatusCode.NotFound, corrected.StatusCode);
        Assert.Contains("Estamos preparando tus entregas", await Guest(factory).GetStringAsync(s.TicketUrl));
    }

    [Fact]
    public async Task ArchivoVencido_SeBorra_YElTicketYElAdminLoDicen()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);
        var before = await s.DetailAsync();
        var file = before.Deliveries.Single(d => d.DeliveryType == "File");
        var retention = factory.Services.GetRequiredService<DeliveryRetention>().For(before)!;
        Assert.Equal(30, retention.Days);
        Assert.Equal(3000, retention.Bytes);

        // Un minuto antes no se borra; un minuto después, sí (solo este pedido).
        var cleanup = factory.Services.GetRequiredService<DeliveryFileCleanup>();
        Assert.Equal(0, (await cleanup.RunAsync(false, default, retention.ExpiresAt!.Value.AddMinutes(-1), s.Order.Id)).Value.Expired);
        var run = await cleanup.RunAsync(false, default, retention.ExpiresAt!.Value.AddMinutes(1), s.Order.Id);
        Assert.Equal(1, run.Value.Expired);
        Assert.Equal(3000, run.Value.FreedBytes);
        Assert.Null(factory.Services.GetRequiredService<IOrderFileStore>().PhysicalPath(file.Value));
        Assert.Equal(0, (await cleanup.RunAsync(false, default, retention.ExpiresAt!.Value.AddDays(1), s.Order.Id)).Value.Checked); // ya no es candidato

        var guest = Guest(factory);
        var html = await guest.GetStringAsync(s.TicketUrl);
        Assert.Contains("Ya no está disponible", html);
        Assert.DoesNotContain("/descargar", html);
        Assert.Contains("data-av-key-show", html); // las claves y enlaces se quedan
        Assert.DoesNotContain("data-av-files-until", html);

        var admin = await (await AdminAsync(factory)).GetStringAsync($"/admin/pedidos/{s.Order.Code}");
        Assert.Contains("data-av-file-expired", admin);
        Assert.Contains("Archivo borrado por vencimiento", admin);
    }

    [Fact]
    public async Task DescargarArchivoVencido_RegresaAlTicketConAviso()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory, send: true);
        var guest = Guest(factory);
        var match = DownloadFormRegex().Match(await guest.GetStringAsync(s.TicketUrl));
        var retention = factory.Services.GetRequiredService<DeliveryRetention>().For(await s.DetailAsync())!;
        await factory.Services.GetRequiredService<DeliveryFileCleanup>().RunAsync(false, default, retention.ExpiresAt!.Value.AddMinutes(1), s.Order.Id);

        using var post = await guest.PostAsync(match.Groups[1].Value, Form(match.Groups[2].Value, s.Order.AccessToken));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(s.TicketUrl + "#entregables", post.Headers.Location!.OriginalString);
        var html = await guest.GetStringAsync(s.TicketUrl);
        Assert.Contains("av-ticket-alert", html);
        Assert.Contains(CustomerDeliveryService.FileGone, html);
    }

    [Fact]
    public async Task ChecksB36_EnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B3.6");

        Assert.NotNull(report);
        Assert.Equal(3, report.Total);
        Assert.Equal(3, report.Ok);
    }
}
