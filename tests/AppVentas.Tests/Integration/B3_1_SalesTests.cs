using System.Net.Http.Json;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F3/B3.1 · Modelo de ventas contra la BD: precios calculados en el SP, paquetes, ticket con token,
// máquina de estados con permisos, comprobantes, entregas cifradas y checks.
// Todo se hace sobre categorías dev-; al borrarlas se borran también sus pedidos.
[Collection(DatabaseCollection.Name)]
public class B3_1_SalesTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    /// <summary>Categoría dev- con 4 elementos (Clave 100 con −10 %, Enlace 80, Archivo 60, Otro 40), uno «Consultar precio»
    /// y un paquete «3 por 150».</summary>
    private sealed class Scenario(AppFactory factory, int categoryId, List<int> items, int onRequest, int bundle) : IAsyncDisposable
    {
        public int CategoryId => categoryId;
        public List<int> Items => items;
        public int OnRequest => onRequest;
        public int Bundle => bundle;

        public IOrderService Orders(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<IOrderService>();

        public static async Task<Scenario> CreateAsync(AppFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
            var slug = CatalogCodes.DevSlugPrefix + Guid.NewGuid().ToString("N")[..8];
            var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Ventas " + slug, slug, null, null, "M", true), null, default);
            Assert.True(category.IsSuccess, category.Detail);
            var ids = new List<int>();
            foreach (var (name, price, delivery) in new[] { ("Clave", 100m, "Key"), ("Enlace", 80m, "Link"), ("Archivo", 60m, "File"), ("Otro", 40m, "Link") })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, name, null, null, null, price, false, delivery, false, false, true, []), null, default);
                Assert.True(item.IsSuccess, item.Detail);
                ids.Add(item.Value);
            }
            var ask = await catalog.SaveItemAsync(new ItemInput(null, category.Value, "Consultar", null, null, null, null, true, "Link", false, false, true, []), null, default);
            var promo = await catalog.SavePromotionAsync(new PromotionInput(null, category.Value, "Diez", null, "Percent", 10m, "Items", null, null, true, [ids[0]]), null, default);
            var bundle = await catalog.SaveBundleAsync(new BundleInput(null, category.Value, "Tres " + slug, null, null, 3, 150m, "Category", null, null, null, true, []), null, default);
            Assert.True(ask.IsSuccess && promo.IsSuccess && bundle.IsSuccess);
            return new Scenario(factory, category.Value, ids, ask.Value, bundle.Value);
        }

        public OrderCreateInput Input(params OrderLineInput[] lines) => new("Cliente Ñandú", "55 1234 5678", "cliente@pruebas", "Nota", lines);

        public async ValueTask DisposeAsync()
        {
            using var scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [Fact]
    public async Task Crear_PreciosDeLaBdYPaqueteConComponentes()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        using var scope = factory.Services.CreateScope();
        var orders = s.Orders(scope);

        var created = await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[0]), OrderLineInput.Bundle(s.Bundle, [s.Items[1], s.Items[2], s.Items[3]])), default);
        Assert.True(created.IsSuccess, created.Detail);
        var detail = (await orders.GetAsync(created.Value.Id, default)).Value!;

        Assert.Equal(240m, created.Value.Total);                                     // 90 (−10 %) + 150
        Assert.Equal(280m, created.Value.Subtotal);                                  // precios normales
        Assert.Equal(40m, detail.Order.Discount);
        Assert.Equal(OrderStatuses.PendingPayment, detail.Order.Status);
        Assert.Equal("Pendiente de pago", detail.Order.StatusName);
        Assert.Equal("+525512345678", detail.Order.Phone);                           // E.164
        var single = detail.Lines[0];
        Assert.Equal((100m, 90m, "Diez", "Key"), (single.NormalPrice, single.UnitPrice, single.PromotionName, single.DeliveryType));
        var bundle = detail.Lines[1];
        Assert.True(bundle.IsBundle);
        Assert.Equal((180m, 150m), (bundle.NormalPrice, bundle.UnitPrice));
        var components = detail.ComponentsOf(bundle.Id);
        Assert.Equal(["Archivo", "Enlace", "Otro"], components.Select(c => c.Name));
        Assert.All(components, c => Assert.Equal(0m, c.UnitPrice));
        Assert.Equal(4, detail.Deliverables.Count);
        Assert.Single(detail.History);
        Assert.Null(detail.History[0].FromStatus);
    }

    [Fact]
    public async Task Crear_RechazaLineasYDatosNoValidos()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        using var scope = factory.Services.CreateScope();
        var orders = s.Orders(scope);

        var onRequest = await orders.CreateAsync(s.Input(OrderLineInput.Item(s.OnRequest)), default);
        var repeated = await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[1]), OrderLineInput.Bundle(s.Bundle, [s.Items[1], s.Items[2], s.Items[3]])), default);
        var shortBundle = await orders.CreateAsync(s.Input(OrderLineInput.Bundle(s.Bundle, [s.Items[1], s.Items[2]])), default);
        var empty = await orders.CreateAsync(s.Input(), default);
        var phone = await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[0])) with { Phone = "12345" }, default);
        var name = await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[0])) with { CustomerName = "  " }, default);
        var missing = await orders.CreateAsync(s.Input(OrderLineInput.Item(int.MaxValue)), default);

        Assert.Equal(BusinessErrorCode.InvalidData, onRequest.Code);                // 5A
        Assert.Contains("más de una vez", repeated.Message);
        Assert.Contains("paquete", shortBundle.Message);
        Assert.Equal("El pedido está vacío.", empty.Message);
        Assert.Contains("teléfono", phone.Message);
        Assert.Contains("nombre", name.Message);
        Assert.Equal(BusinessErrorCode.InvalidData, missing.Code);
    }

    [Fact]
    public async Task Ticket_SoloConSuTokenYRegenerarInvalidaElAnterior()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        using var scope = factory.Services.CreateScope();
        var orders = s.Orders(scope);
        var created = (await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[1])), default)).Value;

        var ok = await orders.GetForCustomerAsync(" " + created.Code.ToLowerInvariant() + " ", created.AccessToken, default);
        var wrong = await orders.GetForCustomerAsync(created.Code, OrderCodes.NewToken(), default);
        var malformed = await orders.GetForCustomerAsync(created.Code, "corto", default);
        var regenerated = await orders.RegenerateAccessTokenAsync(created.Id, null, default);
        var old = await orders.GetForCustomerAsync(created.Code, created.AccessToken, default);
        var fresh = await orders.GetForCustomerAsync(created.Code, regenerated.Value, default);

        Assert.Equal(created.Id, ok.Value?.Order.Id);
        Assert.Null(wrong.Value);
        Assert.Null(malformed.Value);
        Assert.Null(old.Value);
        Assert.Equal(created.Id, fresh.Value?.Order.Id);
    }

    [Fact]
    public async Task Flujo_CompletoConUnaPersonaDelEquipo()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var userId = await factory.EnsureDevUserIdAsync(Roles.Administrator);
        using var scope = factory.Services.CreateScope();
        var orders = s.Orders(scope);
        var id = (await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[0]), OrderLineInput.Item(s.Items[1])), default)).Value.Id;
        var receipt = new ReceiptInput("comprobantes/x.jpg", "x.jpg", "image/jpeg", 2048);
        Task<Result<string>> To(string status, string? comment = null, byte[]? version = null) =>
            orders.ChangeStatusAsync(id, status, comment, userId, "Admin", version, default);

        var first = await orders.AddReceiptAsync(id, receipt, userId, default);
        var noReason = await To(OrderStatuses.Rejected);
        var rejected = await To(OrderStatuses.Rejected, "No se lee el monto.");
        var second = await orders.AddReceiptAsync(id, receipt, userId, default);
        var stale = (await orders.GetAsync(id, default)).Value!.Order.RowVer;
        var paid = await To(OrderStatuses.ToFulfill, version: stale);
        var conflict = await To(OrderStatuses.Cancelled, "x", stale);
        var notDelivered = await To(OrderStatuses.Sent);
        var detail = (await orders.GetAsync(id, default)).Value!;
        var badLink = await orders.SaveDeliveryAsync(detail.Deliverables[1].Id, "Link", "ftp://x", null, userId, default);
        await orders.SaveDeliveryAsync(detail.Deliverables[0].Id, "Key", "AAAA-BBBB", null, userId, default);
        await orders.SaveDeliveryAsync(detail.Deliverables[1].Id, "Link", "https://example.com/descarga", null, userId, default);
        var sent = await To(OrderStatuses.Sent);
        var reopened = await To(OrderStatuses.ToFulfill, "El enlace estaba mal.");
        await To(OrderStatuses.Sent);
        var done = await To(OrderStatuses.Completed);
        var afterFinal = await To(OrderStatuses.Cancelled, "Tarde");
        detail = (await orders.GetAsync(id, default)).Value!;

        Assert.True(first.IsSuccess && second.IsSuccess);
        Assert.Equal(BusinessErrorCode.InvalidData, noReason.Code);
        Assert.Equal("Escribe el motivo.", noReason.Message);
        Assert.Equal(OrderStatuses.Rejected, rejected.Value);
        Assert.Equal(OrderStatuses.ToFulfill, paid.Value);
        Assert.Equal(BusinessErrorCode.Conflict, conflict.Code);
        Assert.Equal(BusinessErrorCode.InvalidTransition, notDelivered.Code);
        Assert.Equal(BusinessErrorCode.InvalidData, badLink.Code);
        Assert.True(sent.IsSuccess && reopened.IsSuccess && done.IsSuccess);
        Assert.Equal(BusinessErrorCode.InvalidTransition, afterFinal.Code);
        Assert.Contains("«Terminada»", afterFinal.Message);
        Assert.Equal(OrderStatuses.Completed, detail.Order.Status);
        Assert.True(detail.Order.IsFinal);
        Assert.Equal(["Rejected", "Accepted"], detail.Receipts.Select(r => r.Status));
        Assert.Equal("No se lee el monto.", detail.Receipts[0].ReviewComment);
        Assert.Equal(
            [null, "PendingPayment", "ReceiptReceived", "Rejected", "ReceiptReceived", "ToFulfill", "Sent", "ToFulfill", "Sent"],
            detail.History.Select(h => h.FromStatus));
        var key = detail.DeliveryOf(detail.Deliverables[0].Id)!;
        Assert.True(key.IsProtected);
        Assert.DoesNotContain("AAAA-BBBB", key.Value);
        Assert.Equal("AAAA-BBBB", orders.ReadDeliveryValue(key));
        Assert.Equal("https://example.com/descarga", orders.ReadDeliveryValue(detail.DeliveryOf(detail.Deliverables[1].Id)!));
    }

    [Fact]
    public async Task Permisos_SinElPermisoDeLaTransicion50005()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var customer = await factory.EnsureDevUserIdAsync(Roles.Customer);
        using var scope = factory.Services.CreateScope();
        var orders = s.Orders(scope);
        var id = (await orders.CreateAsync(s.Input(OrderLineInput.Item(s.Items[1])), default)).Value.Id;

        var confirm = await orders.ChangeStatusAsync(id, OrderStatuses.ToFulfill, null, customer, "Admin", null, default);
        var cancel = await orders.ChangeStatusAsync(id, OrderStatuses.Cancelled, "x", customer, "Admin", null, default);
        var receipt = await orders.AddReceiptAsync(id, new ReceiptInput("x.jpg", null, "image/jpeg", 10), customer, default);
        var systemReceipt = await orders.AddReceiptAsync(id, new ReceiptInput("x.jpg", null, "image/jpeg", 10, "Admin"), null, default);
        var bot = await orders.AddReceiptAsync(id, new ReceiptInput("x.jpg", null, "image/jpeg", 10, "WhatsApp"), null, default);
        var direct = await orders.ChangeStatusAsync(id, OrderStatuses.ReceiptReceived, null, null, "System", null, default);

        Assert.Equal(BusinessErrorCode.Forbidden, confirm.Code);
        Assert.Equal(BusinessErrorCode.Forbidden, cancel.Code);
        Assert.Equal(BusinessErrorCode.Forbidden, receipt.Code);
        Assert.Equal(BusinessErrorCode.Forbidden, systemReceipt.Code);              // desde el admin siempre con usuario
        Assert.True(bot.IsSuccess);                                                  // un bot sí (F6)
        Assert.Equal(BusinessErrorCode.InvalidTransition, direct.Code);             // solo registrando un comprobante
    }

    [Fact]
    public async Task Entregas_SoloConElPedidoPorRealizar()
    {
        await using var factory = new AppFactory();
        await using var s = await Scenario.CreateAsync(factory);
        var userId = await factory.EnsureDevUserIdAsync(Roles.Developer);
        using var scope = factory.Services.CreateScope();
        var orders = s.Orders(scope);
        var created = (await orders.CreateAsync(s.Input(OrderLineInput.Bundle(s.Bundle, [s.Items[0], s.Items[1], s.Items[2]])), default)).Value;
        var detail = (await orders.GetAsync(created.Id, default)).Value!;

        var early = await orders.SaveDeliveryAsync(detail.Deliverables[0].Id, "Link", "https://example.com", null, userId, default);
        await orders.ChangeStatusAsync(created.Id, OrderStatuses.ToFulfill, null, userId, "Admin", null, default);
        var parent = await orders.SaveDeliveryAsync(detail.Lines[0].Id, "Link", "https://example.com", null, userId, default);
        var raw = await scope.ServiceProvider.GetRequiredService<ISalesRepository>().SaveDeliveryAsync(detail.Deliverables[0].Id, "Key", "abc", false, null, userId, default);
        var cancelled = await orders.ChangeStatusAsync(created.Id, OrderStatuses.Cancelled, "Cliente desistió.", userId, "Admin", null, default);

        Assert.Equal(BusinessErrorCode.InvalidTransition, early.Code);
        Assert.Contains("Por realizar", early.Message);
        Assert.Equal(BusinessErrorCode.InvalidData, parent.Code);                    // un paquete se entrega por componente
        Assert.Equal(BusinessErrorCode.InvalidData, raw.Code);                       // nunca una clave sin cifrar
        Assert.Equal(OrderStatuses.Cancelled, cancelled.Value);
    }

    [Fact]
    public async Task MaquinaDeEstados_DesdeLaBd()
    {
        await using var factory = new AppFactory();
        using var scope = factory.Services.CreateScope();

        var machine = (await scope.ServiceProvider.GetRequiredService<IOrderService>().GetStateMachineAsync(default)).Value;

        Assert.Equal(7, machine.Statuses.Count);
        Assert.Equal(12, machine.Transitions.Count);
        Assert.Equal(["Cancelar pedido"], machine.From(OrderStatuses.ToFulfill).Where(t => t.ToStatus == OrderStatuses.Cancelled).Select(t => t.ActionLabel));
        Assert.All(machine.Statuses.Where(st => st.IsFinal), st => Assert.Empty(machine.From(st.Code)));
    }

    [Fact]
    public async Task ChecksB31_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B3.1");

        Assert.NotNull(report);
        Assert.Equal(3, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }
}
