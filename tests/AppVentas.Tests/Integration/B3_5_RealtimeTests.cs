using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F3/B3.5 · Avisos en tiempo real: hub protegido, protocolo de SignalR por long polling (sin paquetes extra) y el panel.
[Collection(DatabaseCollection.Name)]
public class B3_5_RealtimeTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    /// <summary>
    /// Cliente mínimo de SignalR por long polling (protocolo JSON, separador 0x1E), para probar el hub con HttpClient.
    /// </summary>
    private sealed class LongPollingHub(HttpClient client) : IDisposable
    {
        private const char Separator = '\u001e';
        private readonly List<JsonElement> _received = [];
        private string _token = "";
        private int _invocation;

        public static async Task<LongPollingHub> ConnectAsync(HttpClient client)
        {
            var hub = new LongPollingHub(client);
            using var negotiate = await client.PostAsync("/hubs/admin/negotiate?negotiateVersion=1", null);
            Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
            using var json = JsonDocument.Parse(await negotiate.Content.ReadAsStringAsync());
            hub._token = json.RootElement.GetProperty("connectionToken").GetString()!;
            Assert.Contains(json.RootElement.GetProperty("availableTransports").EnumerateArray(), t => t.GetProperty("transport").GetString() == "LongPolling");

            using (var first = await client.GetAsync(hub.Url)) Assert.Equal(HttpStatusCode.OK, first.StatusCode); // la primera consulta abre la conexión
            await hub.SendAsync("{\"protocol\":\"json\",\"version\":1}");
            var handshake = await hub.ReceiveAsync(m => m.ValueKind == JsonValueKind.Object && !m.TryGetProperty("type", out _));
            Assert.False(handshake.TryGetProperty("error", out _));
            return hub;
        }

        private string Url => $"/hubs/admin?id={Uri.EscapeDataString(_token)}";

        private async Task SendAsync(string message)
        {
            using var sent = await client.PostAsync(Url, new StringContent(message + Separator, Encoding.UTF8, "text/plain"));
            Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        }

        /// <summary>Llama a un método del hub y devuelve el mensaje de respuesta (type 3).</summary>
        public async Task<JsonElement> InvokeAsync(string target)
        {
            var id = (++_invocation).ToString(System.Globalization.CultureInfo.InvariantCulture);
            await SendAsync($"{{\"type\":1,\"invocationId\":\"{id}\",\"target\":\"{target}\",\"arguments\":[]}}");
            return await ReceiveAsync(m => Type(m) == 3 && m.GetProperty("invocationId").GetString() == id);
        }

        /// <summary>Siguiente «Notice» que cumpla la condición (los demás se descartan).</summary>
        public async Task<JsonElement> NoticeAsync(Func<JsonElement, bool> match)
        {
            var message = await ReceiveAsync(m => Type(m) == 1 && m.GetProperty("target").GetString() == "Notice" && match(m.GetProperty("arguments")[0]));
            return message.GetProperty("arguments")[0];
        }

        private static int Type(JsonElement m) => m.TryGetProperty("type", out var t) ? t.GetInt32() : 0;

        private async Task<JsonElement> ReceiveAsync(Func<JsonElement, bool> match)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            while (true)
            {
                // Los mensajes que no buscamos se guardan (un aviso puede llegar antes que la respuesta de una llamada).
                var index = _received.FindIndex(m => match(m));
                if (index >= 0)
                {
                    var found = _received[index];
                    _received.RemoveAt(index);
                    return found;
                }

                using var poll = await client.GetAsync(Url, timeout.Token);
                Assert.Equal(HttpStatusCode.OK, poll.StatusCode);
                foreach (var frame in (await poll.Content.ReadAsStringAsync(timeout.Token)).Split(Separator, StringSplitOptions.RemoveEmptyEntries))
                {
                    _received.Add(JsonDocument.Parse(frame).RootElement.Clone());
                }
            }
        }

        public void Dispose()
        {
            try { client.DeleteAsync(Url).GetAwaiter().GetResult().Dispose(); } catch (HttpRequestException) { }
        }
    }

    private static async Task<(int CategoryId, int[] ItemIds)> CatalogAsync(AppFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Avisos " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, default);
        Assert.True(category.IsSuccess, category.Detail);
        var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, "Clave", null, null, null, 150m, false, "Key", false, false, true, []), null, default);
        Assert.True(item.IsSuccess, item.Detail);
        return (category.Value, [item.Value]);
    }

    [Fact]
    public async Task Hub_SinSesion401_SinPermiso403_ConOrdersView200()
    {
        await using var factory = new AppFactory();
        var anonymous = factory.CreateClient();
        var noOrders = factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Catalog.View);
        var viewer = factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Orders.View);

        using var a = await anonymous.PostAsync("/hubs/admin/negotiate?negotiateVersion=1", null);
        using var n = await noOrders.PostAsync("/hubs/admin/negotiate?negotiateVersion=1", null);
        using var v = await viewer.PostAsync("/hubs/admin/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, a.StatusCode); // 401, no redirección al inicio de sesión
        Assert.Equal(HttpStatusCode.Forbidden, n.StatusCode);
        Assert.Equal(HttpStatusCode.OK, v.StatusCode);
    }

    [Fact]
    public async Task Hub_ContadorTransporteYAvisosDePedidos()
    {
        await using var factory = new AppFactory();
        var (categoryId, itemIds) = await CatalogAsync(factory);
        try
        {
            var adminId = await factory.EnsureDevUserIdAsync(Roles.Administrator);
            using var hub = await LongPollingHub.ConnectAsync(factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Orders.View, Permissions.Dev.Access));

            Assert.True((await hub.InvokeAsync("GetBadge")).GetProperty("result").GetInt32() >= 0);
            Assert.Equal("LongPolling", (await hub.InvokeAsync("GetTransport")).GetProperty("result").GetString());

            // Aviso de prueba de /dev: solo a quien lo pide.
            Assert.False((await hub.InvokeAsync("SendTest")).TryGetProperty("error", out _));
            var test = await hub.NoticeAsync(n => n.GetProperty("kind").GetString() == "Test");
            Assert.True(test.GetProperty("toast").GetBoolean());

            // Pedido nuevo (sitio): aviso con código, nombre abreviado, total y canal; nunca el teléfono (2A).
            using var scope = factory.Services.CreateScope();
            var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
            var phone = "+5255" + Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var created = await orders.CreateAsync(new OrderCreateInput("Valeria Ortiz Lara", phone, null, null, itemIds.Select(OrderLineInput.Item).ToList()), default);
            Assert.True(created.IsSuccess, created.Detail);
            var code = created.Value.Code;

            var newOrder = await hub.NoticeAsync(n => n.GetProperty("code").GetString() == code);
            Assert.Equal("OrderCreated", newOrder.GetProperty("kind").GetString());
            Assert.Equal($"Pedido nuevo {code} · Valeria L. · $150.00 · Sitio", newOrder.GetProperty("message").GetString());
            Assert.Equal($"/admin/pedidos/{code}", newOrder.GetProperty("url").GetString());
            Assert.True(newOrder.GetProperty("toast").GetBoolean());
            Assert.DoesNotContain(phone[^8..], newOrder.GetRawText());
            Assert.DoesNotContain(created.Value.AccessToken, newOrder.GetRawText());

            // Comprobante: aviso flotante; lleva quién lo registró para que a esa persona no le aparezca.
            var admin = scope.ServiceProvider.GetRequiredService<IOrderAdminService>();
            var receipt = await admin.AddReceiptAsync(created.Value.Id, new MemoryStream(OrderFileSamples.Png()), "foto.png", adminId, default);
            Assert.True(receipt.IsSuccess, receipt.Detail);
            var received = await hub.NoticeAsync(n => n.GetProperty("code").GetString() == code && n.GetProperty("kind").GetString() == "PaymentReceiptReceived");
            Assert.Equal(adminId, received.GetProperty("byUserId").GetInt32());
            Assert.StartsWith($"Comprobante recibido · {code}", received.GetProperty("message").GetString());
            var attendAfterReceipt = received.GetProperty("attend").GetInt32();
            Assert.True(attendAfterReceipt >= 1);

            // Cambio de estado: sin aviso flotante (6A), pero con el contador y el estado nuevo.
            var cancelled = await orders.ChangeStatusAsync(created.Value.Id, OrderStatuses.Cancelled, "Prueba de avisos", adminId, "Admin", null, default);
            Assert.True(cancelled.IsSuccess, cancelled.Detail);
            var changed = await hub.NoticeAsync(n => n.GetProperty("code").GetString() == code && n.GetProperty("kind").GetString() == "OrderChanged");
            Assert.False(changed.GetProperty("toast").GetBoolean());
            Assert.Equal(JsonValueKind.Null, changed.GetProperty("message").ValueKind);
            Assert.Equal(OrderStatuses.Cancelled, changed.GetProperty("status").GetString());
            Assert.Equal(attendAfterReceipt - 1, changed.GetProperty("attend").GetInt32());
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [Fact]
    public async Task Hub_AvisoDePrueba_PideDevAccess()
    {
        await using var factory = new AppFactory();
        using var hub = await LongPollingHub.ConnectAsync(factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Orders.View));

        var result = await hub.InvokeAsync("SendTest");

        Assert.True(result.TryGetProperty("error", out _));
    }

    [Fact]
    public async Task Panel_CargaLosAvisosSoloConOrdersView()
    {
        await using var factory = new AppFactory();
        var withOrders = await factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Orders.View).GetStringAsync("/admin/pedidos");
        var withoutOrders = await factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Catalog.View).GetStringAsync("/admin/catalogo");

        Assert.Contains("data-av-orders-live=\"on\"", withOrders);
        Assert.Contains("data-av-user-id=\"0\"", withOrders);
        Assert.Contains("src=\"/js/admin-live.js", withOrders);
        Assert.Contains("microsoft-signalr/dist/browser/signalr.min.js", withOrders);
        Assert.Contains("data-av-orders-badge", withOrders);
        Assert.Contains("data-av-live-status", withOrders);
        Assert.Contains("data-av-live-banner=\"list\"", withOrders);

        Assert.DoesNotContain("src=\"/js/admin-live.js", withoutOrders); // el mapa de importación lista todos los módulos
        Assert.DoesNotContain("data-av-orders-live=\"on\"", withoutOrders);
        Assert.DoesNotContain("data-av-orders-badge", withoutOrders);
    }

    [Fact]
    public async Task Dev_PaginaDelBloqueTienePruebaDeTiempoReal()
    {
        await using var factory = new AppFactory();
        var html = await (await factory.CreateDevClientAsync()).GetStringAsync("/dev/bloque/B3.5");

        Assert.Contains("data-dev-realtime", html);
        Assert.Contains("Enviar aviso de prueba", html);
        Assert.Contains("/js/dev-live.js", html);
    }

    [Fact]
    public async Task ChecksB35_EnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B3.5");

        Assert.NotNull(report);
        Assert.Equal(2, report.Total);
        Assert.Equal(2, report.Ok);
    }
}
