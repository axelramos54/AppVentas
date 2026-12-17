using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F3/B3.4 · Pedidos en /admin por HTTP: listado por pestañas, detalle, comprobantes, estados, entregas, claves, enlace nuevo y permisos.
[Collection(DatabaseCollection.Name)]
public partial class B3_4_OrdersAdminTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    /// <summary>Categoría dev- con Clave (Key) 100, Enlace (Link) 80 y Archivo (File) 60, y un pedido de invitado con los tres.</summary>
    private sealed class Scenario(AppFactory factory, int categoryId, OrderCreated order, string phone) : IAsyncDisposable
    {
        public OrderCreated Order => order;
        public string Phone => phone;

        public static async Task<Scenario> CreateAsync(AppFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Pedidos " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, default);
            Assert.True(category.IsSuccess, category.Detail);
            var ids = new List<int>();
            foreach (var (name, price, type) in new[] { ("Clave", 100m, "Key"), ("Enlace", 80m, "Link"), ("Archivo", 60m, "File") })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, name, null, null, null, price, false, type, false, false, true, []), null, default);
                Assert.True(item.IsSuccess, item.Detail);
                ids.Add(item.Value);
            }

            var phone = "+5255" + Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var created = await scope.ServiceProvider.GetRequiredService<IOrderService>()
                .CreateAsync(new OrderCreateInput("Cliente Pruebas", phone, "cliente@pruebas.test", "Nota del cliente", ids.Select(OrderLineInput.Item).ToList()), default);
            Assert.True(created.IsSuccess, created.Detail);
            return new Scenario(factory, category.Value, created.Value, phone);
        }

        public async Task<OrderDetail> DetailAsync()
        {
            using var scope = factory.Services.CreateScope();
            return (await scope.ServiceProvider.GetRequiredService<IOrderService>().GetAsync(order.Id, default)).Value!;
        }

        public async ValueTask DisposeAsync()
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();

    [GeneratedRegex("name=\"version\" value=\"([^\"]+)\"")]
    private static partial Regex VersionRegex();

    [GeneratedRegex("data-av-initial-toast=\"([^\"]*)\"")]
    private static partial Regex ToastRegex();

    private static async Task<HttpClient> AdminAsync(AppFactory factory, string role = Roles.Administrator)
    {
        await factory.EnsureDevUserIdAsync(role);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (await AppFactory.LoginAsync(client, factory.DevPhone, factory.DevPassword)) { }
        return client;
    }

    private static string Url(OrderCreated order, string path = "") => $"/admin/pedidos/{order.Code}{path}";

    private static async Task<(string Html, string Token)> PageAsync(HttpClient client, OrderCreated order)
    {
        var html = await client.GetStringAsync(Url(order));
        return (html, TokenRegex().Match(html).Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, string token, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = token;
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    private static async Task<HttpResponseMessage> PostFileAsync(HttpClient client, string url, string token, byte[] bytes, string fileName, string contentType,
        Dictionary<string, string>? fields = null)
    {
        using var content = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } };
        foreach (var (k, v) in fields ?? []) content.Add(new StringContent(v), k);
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(file, "archivo", fileName);
        return await client.PostAsync(url, content);
    }

    /// <summary>Aviso que muestra el detalle después de un POST (TempData → data-av-initial-toast).</summary>
    private static async Task<string> ToastAfterAsync(HttpClient client, HttpResponseMessage posted)
    {
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        var html = await client.GetStringAsync(posted.Headers.Location!.OriginalString.Split('#')[0]);
        return WebUtility.HtmlDecode(ToastRegex().Match(html).Groups[1].Value);
    }

    private static async Task<string> StatusAsync(Scenario s) => (await s.DetailAsync()).Order.Status;

    [Fact]
    public async Task Recorrido_DeEsperandoPagoATerminada()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);

        // Listado: pestaña «Esperando pago» con su conteo.
        var list = await client.GetStringAsync($"/admin/pedidos?vista=esperando-pago&q={s.Phone[^8..]}");
        Assert.Contains(s.Order.Code, list);

        // Comprobante en imagen → «Comprobante recibido»; se sirve como WebP aislado.
        var (_, token) = await PageAsync(client, s.Order);
        using (var r = await PostFileAsync(client, Url(s.Order, "/comprobante"), token, OrderFileSamples.Png(), "foto.png", "image/png"))
            Assert.Contains("Comprobante registrado", await ToastAfterAsync(client, r));
        var detail = await s.DetailAsync();
        Assert.Equal(OrderStatuses.ReceiptReceived, detail.Order.Status);
        using (var image = await client.GetAsync(Url(s.Order, $"/comprobantes/{detail.Receipts[0].Id}")))
        {
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
            Assert.Equal("image/webp", image.Content.Headers.ContentType?.MediaType);
            Assert.Contains("sandbox", image.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString((await image.Content.ReadAsByteArrayAsync())[..4]));
        }

        // Confirmar el pago con la versión vigente.
        var (html, token2) = await PageAsync(client, s.Order);
        using (var r = await PostFormAsync(client, Url(s.Order, "/estado"), token2, new() { ["a"] = OrderStatuses.ToFulfill, ["version"] = VersionRegex().Match(html).Groups[1].Value }))
            Assert.Contains("Por realizar", await ToastAfterAsync(client, r));

        // Entregas: clave, enlace y archivo.
        detail = await s.DetailAsync();
        var (_, token3) = await PageAsync(client, s.Order);
        var zip = new byte[3000];
        Random.Shared.NextBytes(zip);
        foreach (var line in detail.Deliverables)
        {
            var url = Url(s.Order, $"/entregas/{line.Id}");
            using var r = line.DeliveryType switch
            {
                "Key" => await PostFormAsync(client, url, token3, new() { ["modo"] = "Key", ["valor"] = "CLAVE-SECRETA-123" }),
                "Link" => await PostFormAsync(client, url, token3, new() { ["modo"] = "Link", ["valor"] = "https://example.com/descarga" }),
                _ => await PostFileAsync(client, url, token3, zip, "programa.zip", "application/zip", new() { ["modo"] = "File" }),
            };
            Assert.Equal("Entrega guardada.", await ToastAfterAsync(client, r));
        }

        detail = await s.DetailAsync();
        Assert.True(detail.AllDelivered);
        var key = detail.Deliveries.Single(d => d.DeliveryType == "Key");
        var file = detail.Deliveries.Single(d => d.DeliveryType == "File");
        Assert.DoesNotContain("CLAVE-SECRETA-123", key.Value);

        // La página no trae la clave; «Mostrar» la devuelve y queda registrada (6A).
        var (page, token4) = await PageAsync(client, s.Order);
        Assert.DoesNotContain("CLAVE-SECRETA-123", page);
        using (var reveal = await PostFormAsync(client, Url(s.Order, $"/entregas/{key.Id}/revelar"), token4, []))
        {
            Assert.Equal(HttpStatusCode.OK, reveal.StatusCode);
            Assert.True(reveal.Headers.CacheControl?.NoStore);
            Assert.Equal("CLAVE-SECRETA-123", JsonDocument.Parse(await reveal.Content.ReadAsStringAsync()).RootElement.GetProperty("value").GetString());
        }
        Assert.Contains("Revelada 1 vez", await client.GetStringAsync(Url(s.Order)));

        // El archivo se descarga como adjunto, sin interpretar.
        using (var download = await client.GetAsync(Url(s.Order, $"/entregas/{file.Id}/archivo")))
        {
            Assert.Equal("application/octet-stream", download.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal(zip, await download.Content.ReadAsByteArrayAsync());
        }

        // Enviada → Terminada; queda en «Cerrados».
        foreach (var to in new[] { OrderStatuses.Sent, OrderStatuses.Completed })
        {
            var (_, t) = await PageAsync(client, s.Order);
            using var r = await PostFormAsync(client, Url(s.Order, "/estado"), t, new() { ["a"] = to });
            Assert.StartsWith("Listo", await ToastAfterAsync(client, r));
        }

        Assert.Equal(OrderStatuses.Completed, await StatusAsync(s));
        Assert.Contains(s.Order.Code, await client.GetStringAsync($"/admin/pedidos?vista=cerrados&q={s.Order.Code[..7]}"));
    }

    [Fact]
    public async Task Estado_TransicionInvalidaMuestraUnErrorClaro()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);
        var (_, token) = await PageAsync(client, s.Order);

        using var r = await PostFormAsync(client, Url(s.Order, "/estado"), token, new() { ["a"] = OrderStatuses.Completed });

        Assert.Equal("bi-exclamation-circle|No se puede pasar de «Pendiente de pago» a «Terminada».", await ToastAfterAsync(client, r));
        Assert.Equal(OrderStatuses.PendingPayment, await StatusAsync(s));
    }

    [Fact]
    public async Task Estado_ConfirmarSinComprobantePideNota()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);
        var (_, token) = await PageAsync(client, s.Order);

        using (var r = await PostFormAsync(client, Url(s.Order, "/estado"), token, new() { ["a"] = OrderStatuses.ToFulfill }))
            Assert.Contains("Escribe el motivo", await ToastAfterAsync(client, r));
        Assert.Equal(OrderStatuses.PendingPayment, await StatusAsync(s));

        using (var r = await PostFormAsync(client, Url(s.Order, "/estado"), token, new() { ["a"] = OrderStatuses.ToFulfill, ["comentario"] = "Verificado en el banco, ref. 123" }))
            Assert.StartsWith("Listo", await ToastAfterAsync(client, r));
        var detail = await s.DetailAsync();
        Assert.Equal(OrderStatuses.ToFulfill, detail.Order.Status);
        Assert.Equal("Verificado en el banco, ref. 123", detail.History[^1].Comment);
    }

    [Fact]
    public async Task Estado_ConUnaVersionViejaAvisaDelConflicto()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);
        var (html, token) = await PageAsync(client, s.Order);
        var stale = VersionRegex().Match(html).Groups[1].Value;

        // Otra persona registra un comprobante mientras tanto.
        using (var r = await PostFileAsync(client, Url(s.Order, "/comprobante"), token, OrderFileSamples.Pdf(), "spei.pdf", "application/pdf"))
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        using var conflict = await PostFormAsync(client, Url(s.Order, "/estado"), token, new() { ["a"] = OrderStatuses.Cancelled, ["comentario"] = "Duplicado", ["version"] = stale });

        Assert.Contains("Otra persona cambió este pedido", await ToastAfterAsync(client, conflict));
        Assert.Equal(OrderStatuses.ReceiptReceived, await StatusAsync(s));
    }

    [Fact]
    public async Task Comprobante_RechazaArchivosQueNoSonImagenNiPdf()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);
        var (_, token) = await PageAsync(client, s.Order);

        using var r = await PostFileAsync(client, Url(s.Order, "/comprobante"), token, "no soy una imagen"u8.ToArray(), "comprobante.jpg", "image/jpeg");

        Assert.Contains("imagen (JPG, PNG o WebP) o un PDF", await ToastAfterAsync(client, r));
        Assert.Equal(OrderStatuses.PendingPayment, await StatusAsync(s));
        Assert.Empty((await s.DetailAsync()).Receipts);
    }

    [Fact]
    public async Task Enlace_NuevoSeMuestraUnaVezEInvalidaElAnterior()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);
        var (_, token) = await PageAsync(client, s.Order);

        using var r = await PostFormAsync(client, Url(s.Order, "/enlace"), token, []);
        var html = await r.Content.ReadAsStringAsync();
        var match = Regex.Match(html, $"/pedido/{s.Order.Code}\\?t=([A-Za-z0-9_-]+)");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        Assert.True(match.Success);
        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (var old = await anonymous.GetAsync($"/pedido/{s.Order.Code}?t={s.Order.AccessToken}")) Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        using (var fresh = await anonymous.GetAsync($"/pedido/{s.Order.Code}?t={match.Groups[1].Value}")) Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        Assert.DoesNotContain(match.Groups[1].Value, await client.GetStringAsync(Url(s.Order)));
    }

    [Fact]
    public async Task Listado_BuscarUnCodigoCompletoAbreElPedido()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var client = await AdminAsync(factory);

        using var r = await client.GetAsync($"/admin/pedidos?q={s.Order.Code.ToLowerInvariant()}");
        var attend = await client.GetStringAsync($"/admin/pedidos?q={s.Phone[^8..]}");

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(Url(s.Order), r.Headers.Location?.OriginalString);
        Assert.DoesNotContain($"data-av-order-row=\"{s.Order.Code}\"", attend); // «Por atender»: aún no tiene comprobante
    }

    [Fact]
    public async Task Permisos_SinOrdersConfirmNiDeliverNoSePuedeActuar()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var viewer = factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Orders.View);
        viewer.DefaultRequestHeaders.Add("Accept", "text/html");

        using var list = await viewer.GetAsync("/admin/pedidos");
        using var receipt = await viewer.PostAsync(Url(s.Order, "/comprobante"), new MultipartFormDataContent());
        using var delivery = await viewer.PostAsync(Url(s.Order, "/entregas/1"), new FormUrlEncodedContent([]));
        using var reveal = await viewer.PostAsync(Url(s.Order, "/entregas/1/revelar"), new FormUrlEncodedContent([]));
        using var link = await viewer.PostAsync(Url(s.Order, "/enlace"), new FormUrlEncodedContent([]));
        var page = await viewer.GetStringAsync(Url(s.Order));

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receipt.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delivery.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reveal.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, link.StatusCode);
        Assert.DoesNotContain("/comprobante\"", page); // sin formulario de comprobante
        Assert.Contains("Tu rol no tiene el permiso para esta acción.", WebUtility.HtmlDecode(page));
    }

    [Fact]
    public async Task Acceso_SinSesionVaAlInicioDeSesionYUnCodigoInexistenteDa404()
    {
        await using var factory = new AppFactory();
        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var client = await AdminAsync(factory);

        using var anon = await anonymous.GetAsync("/admin/pedidos");
        using var missing = await client.GetAsync("/admin/pedidos/AV-0000-ZZZZ");
        using var garbage = await client.GetAsync("/admin/pedidos/no-es-un-codigo");

        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.StartsWith("/cuenta/entrar", anon.Headers.Location?.PathAndQuery ?? anon.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, garbage.StatusCode);
    }

    [Fact]
    public async Task ChecksB34_EnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B3.4");

        Assert.NotNull(report);
        Assert.Equal(2, report.Total);
        Assert.Equal(2, report.Ok);
    }
}
