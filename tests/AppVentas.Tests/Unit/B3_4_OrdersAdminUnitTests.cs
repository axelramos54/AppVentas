using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace AppVentas.Tests.Unit;

// F3/B3.4 · Pedidos en el admin sin BD: archivos (1A, 2A), pestañas (3A), filtros, acciones y contacto (5A).
public sealed class B3_4_OrdersAdminUnitTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "appventas-b34-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed class Env(string root) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Pruebas";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
    }

    private OrderFileStore Store(Action<OrderFileOptions>? configure = null)
    {
        var options = new OrderFileOptions();
        configure?.Invoke(options);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:RootPath"] = _root }).Build();
        return new OrderFileStore(Options.Create(options), configuration, new Env(_root), TimeProvider.System, NullLogger<OrderFileStore>.Instance);
    }

    /* ===== Archivos ===== */

    [Fact]
    public async Task Comprobante_ImagenSeGuardaComoWebpSinMetadatosYMasAngosta()
    {
        var store = Store(o => o.ReceiptMaxWidth = 100);
        using var bitmap = new SKBitmap(300, 120);
        bitmap.Erase(SKColors.SteelBlue);
        using var jpeg = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Jpeg, 90);

        var saved = await store.SaveReceiptAsync(new MemoryStream(jpeg.ToArray()), "C:\\fotos\\mi \"comprobante\".jpg", default);

        Assert.True(saved.IsSuccess, saved.Detail);
        Assert.Equal("image/webp", saved.Value.ContentType);
        Assert.Equal("mi comprobante.jpg", saved.Value.OriginalName);
        Assert.Matches(OrderFileStore.LogicalPathRegex(), saved.Value.Path);
        using var codec = SKCodec.Create(store.PhysicalPath(saved.Value.Path)!);
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        Assert.Equal(100, codec.Info.Width);
    }

    [Fact]
    public async Task Comprobante_PdfValidoSeGuardaTalCual()
    {
        var store = Store();
        var pdf = OrderFileSamples.Pdf();

        var saved = await store.SaveReceiptAsync(new MemoryStream(pdf), "spei.pdf", default);

        Assert.True(saved.IsSuccess);
        Assert.Equal("application/pdf", saved.Value.ContentType);
        Assert.EndsWith(".pdf", saved.Value.Path);
        Assert.Equal(pdf, await File.ReadAllBytesAsync(store.PhysicalPath(saved.Value.Path)!));
    }

    [Theory]
    [InlineData("texto", "imagen (JPG, PNG o WebP) o un PDF")]
    [InlineData("%PDF-1.4 sin final", "incompleto")]
    [InlineData("", "vacío")]
    public async Task Comprobante_RechazaContenidoNoValido(string content, string message)
    {
        var saved = await Store().SaveReceiptAsync(new MemoryStream(System.Text.Encoding.ASCII.GetBytes(content)), "x.jpg", default);

        Assert.Equal(BusinessErrorCode.InvalidData, saved.Code);
        Assert.Contains(message, saved.Detail);
        Assert.False(Directory.Exists(_root) && Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task Comprobante_MasGrandeQueElLimiteSeRechaza()
    {
        var saved = await Store(o => o.ReceiptMaxBytes = 100).SaveReceiptAsync(new MemoryStream(new byte[101]), "a.pdf", default);

        Assert.Contains("pesa más de", saved.Detail);
    }

    [Fact]
    public async Task Entrega_MasGrandeQueElLimiteNoDejaNadaEnDisco()
    {
        var store = Store(o => o.DeliveryMaxBytes = 200_000);

        var big = await store.SaveDeliveryAsync(new MemoryStream(new byte[200_001]), "grande.iso", default);
        var ok = await store.SaveDeliveryAsync(new MemoryStream(new byte[200_000]), "justo.iso", default);

        Assert.Contains("enlace externo", big.Detail);
        Assert.True(ok.IsSuccess);
        Assert.Single(Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories));
        Assert.EndsWith(".iso", ok.Value.Path);
        Assert.Equal(200_000, ok.Value.SizeBytes);
    }

    [Fact]
    public async Task Entrega_ExtensionRaraNoSeUsaEnElNombreGuardado()
    {
        var saved = await Store().SaveDeliveryAsync(new MemoryStream(new byte[10]), "a.ex$e", default);

        Assert.True(saved.IsSuccess);
        Assert.Matches("^entregas/[0-9]{6}/[0-9a-f]{32}$", saved.Value.Path);
    }

    [Theory]
    [InlineData("comprobantes/202612/../../llaves/key.xml")]
    [InlineData("../appsettings.json")]
    [InlineData("entregas/202612/ABCDEF0123456789ABCDEF0123456789.zip")]
    [InlineData("catalogo/202612/0123456789abcdef0123456789abcdef.webp")]
    [InlineData(null)]
    public void RutaLogica_SoloLasDelAlmacenDePedidos(string? path)
    {
        Assert.Null(Store().PhysicalPath(path));
        Store().Delete(path); // no falla
    }

    [Theory]
    [InlineData("%PDF-1.7", "pdf")]
    [InlineData("GIF89a", null)]
    public void Detectar_FormatoDelComprobante(string head, string? expected) =>
        Assert.Equal(expected, OrderFileStore.DetectReceiptFormat(System.Text.Encoding.ASCII.GetBytes(head)));

    /* ===== Pestañas y filtros (3A) ===== */

    [Theory]
    [InlineData(OrderStatuses.ReceiptReceived, OrderTabs.Attend)]
    [InlineData(OrderStatuses.ToFulfill, OrderTabs.Attend)]
    [InlineData(OrderStatuses.PendingPayment, OrderTabs.Waiting)]
    [InlineData(OrderStatuses.Rejected, OrderTabs.Waiting)]
    [InlineData(OrderStatuses.Sent, OrderTabs.Sent)]
    [InlineData(OrderStatuses.Completed, OrderTabs.Closed)]
    [InlineData(OrderStatuses.Cancelled, OrderTabs.Closed)]
    public void Pestanas_CadaEstadoTieneSuPestana(string status, string tab) => Assert.Equal(tab, OrderTabs.OfStatus(status));

    [Fact]
    public void Pestanas_DireccionDesconocidaVaAPorAtender()
    {
        Assert.Equal(OrderTabs.Attend, OrderTabs.FromSlug("otra"));
        Assert.Equal(OrderTabs.Closed, OrderTabs.FromSlug("cerrados"));
    }

    [Fact]
    public void Filtros_AlCambiarDePestanaSeQuitanElEstadoYLaPagina()
    {
        var filters = new AdminOrderFilters(OrderTabs.Waiting, "55 12", OrderStatuses.Rejected, "Web", new DateOnly(2026, 12, 1), null, 3);

        Assert.Equal("/admin/pedidos?vista=esperando-pago&q=55%2012&estado=Rejected&canal=Web&desde=2026-12-01&pagina=3", filters.Url());
        Assert.Equal("/admin/pedidos?vista=enviados&q=55%2012&canal=Web&desde=2026-12-01", filters.Url(OrderTabs.Sent));
        Assert.Equal("/admin/pedidos?vista=esperando-pago&q=55%2012&estado=Rejected&canal=Web&desde=2026-12-01", filters.Url(page: 1));
    }

    [Fact]
    public void Tiempo_EnEstadoSeLeeFacil()
    {
        var now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal("ahora", AdminOrderListViewModel.Ago(now, now));
        Assert.Equal("hace 5 min", AdminOrderListViewModel.Ago(now.AddMinutes(-5), now));
        Assert.Equal("hace 3 h", AdminOrderListViewModel.Ago(now.AddHours(-3), now));
        Assert.Equal("hace 1 día", AdminOrderListViewModel.Ago(now.AddHours(-30), now));
        Assert.Equal("hace 4 días", AdminOrderListViewModel.Ago(now.AddDays(-4), now));
    }

    /* ===== Acciones y contacto ===== */

    private static AdminOrderAction Action(string from, string to, bool comment = false) =>
        new(new OrderTransitionDto { FromStatus = from, ToStatus = to, Permission = "Orders.Confirm", RequiresComment = comment, ActionLabel = "Acción" }, true);

    [Fact]
    public void Acciones_LasIrreversiblesTienenSuPreguntaYMotivos()
    {
        var cancel = Action(OrderStatuses.PendingPayment, OrderStatuses.Cancelled, true);
        var reject = Action(OrderStatuses.ReceiptReceived, OrderStatuses.Rejected, true);
        var noReceipt = Action(OrderStatuses.PendingPayment, OrderStatuses.ToFulfill, true);
        var complete = Action(OrderStatuses.Sent, OrderStatuses.Completed);

        Assert.True(cancel.IsDestructive && reject.IsDestructive);
        Assert.Contains("ya no se puede reactivar", cancel.ConfirmText);
        Assert.Contains("No hay comprobante registrado", noReceipt.ConfirmText);
        Assert.Contains("Verificado en el banco", noReceipt.QuickReasons);
        Assert.Contains("El monto no coincide", reject.QuickReasons);
        Assert.Empty(complete.QuickReasons);
        Assert.Contains("ya no se podrá cambiar", complete.ConfirmText);
    }

    [Theory]
    [InlineData("+525512345678", "55 1234 5678")]
    [InlineData("+14155550100", "+14155550100")]
    public void Telefono_SeMuestraAgrupado(string phone, string expected) => Assert.Equal(expected, AdminOrderDetailViewModel.PhoneDisplay(phone));

    [Fact]
    public void WhatsApp_EnlaceConElCodigoDelPedido()
    {
        var order = new OrderDto { Code = "AV-2612-AB2C", CustomerName = "Ana María López", Phone = "+525512345678", RowVer = new byte[8] };
        var view = new AdminOrderView(new OrderDetail(order, [], [], [], []), new OrderAdminExtras([], [], 0), new OrderStateMachine([], []));
        var model = new AdminOrderDetailViewModel(view, new System.Security.Claims.ClaimsPrincipal(), d => d, DateTime.UtcNow, "https://sitio/pedido/AV-2612-AB2C?t=abc");

        Assert.Equal("https://wa.me/525512345678?text=Hola%20Ana%2C%20te%20escribimos%20sobre%20tu%20pedido%20AV-2612-AB2C.", model.WhatsAppUrl());
        Assert.Contains(Uri.EscapeDataString("https://sitio/pedido/AV-2612-AB2C?t=abc"), model.NewTicketWhatsAppUrl);
    }
}
