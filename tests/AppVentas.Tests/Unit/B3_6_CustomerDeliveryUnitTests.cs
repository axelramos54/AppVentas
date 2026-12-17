using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;
using Microsoft.Extensions.Options;

namespace AppVentas.Tests.Unit;

// F3/B3.6 · Regla de retención (3C), enlace de soporte (6A) y formatos del ticket.
public class B3_6_CustomerDeliveryUnitTests
{
    private static DeliveryRetention Retention(DeliveryRetentionOptions? o = null) => new(Options.Create(o ?? new DeliveryRetentionOptions()));

    private static readonly DateTime SentAt = new(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc);

    private static OrderDetail Detail(string status, params DeliveryDto[] deliveries)
    {
        var history = new List<OrderHistoryDto>
        {
            new() { Id = 1, ToStatus = OrderStatuses.PendingPayment, CreatedAt = SentAt.AddDays(-2) },
            new() { Id = 2, FromStatus = OrderStatuses.ToFulfill, ToStatus = OrderStatuses.Sent, CreatedAt = SentAt.AddDays(-1) },
            new() { Id = 3, FromStatus = OrderStatuses.Sent, ToStatus = OrderStatuses.ToFulfill, CreatedAt = SentAt.AddHours(-5) },
            new() { Id = 4, FromStatus = OrderStatuses.ToFulfill, ToStatus = OrderStatuses.Sent, CreatedAt = SentAt },
        };
        var items = deliveries.Select((d, i) => new OrderItemDto { Id = d.OrderItemId, ItemId = 100 + i, Name = "Elemento " + i, SortOrder = i }).ToList();
        return new OrderDetail(new OrderDto { Id = 1, Code = "AV-2612-TEST", Status = status }, items, history, [], deliveries);
    }

    private static DeliveryDto File(int id, long size) => new() { Id = id, OrderItemId = id, DeliveryType = "File", Value = "entregas/202612/x", SizeBytes = size };
    private static DeliveryDto Key(int id) => new() { Id = id, OrderItemId = id, DeliveryType = "Key", Value = "cifrado", IsProtected = true };

    [Theory]
    [InlineData(1024L, 1, 30)]
    [InlineData(50L * 1024 * 1024, 5, 30)]       // justo en los límites
    [InlineData(50L * 1024 * 1024 + 1, 1, 15)]   // más de 50 MB
    [InlineData(1024L, 6, 15)]                   // más de 5 archivos
    public void DaysFor_ReglaAprobada(long bytes, int files, int days) => Assert.Equal(days, Retention().DaysFor(bytes, files));

    [Fact]
    public void DaysFor_RespetaLaConfiguracion() =>
        Assert.Equal(7, Retention(new DeliveryRetentionOptions { ShortDays = 7, LongMaxFiles = 1 }).DaysFor(10, 2));

    [Fact]
    public void For_CuentaDesdeElUltimoEnvio_ConLaSumaDelPedido()
    {
        var info = Retention().For(Detail(OrderStatuses.Sent, File(1, 30L * 1024 * 1024), File(2, 30L * 1024 * 1024), Key(3)))!;

        Assert.Equal(15, info.Days); // 60 MB en total
        Assert.Equal(2, info.Files);
        Assert.Equal(SentAt, info.BaseAt); // el último envío, no el primero
        Assert.Equal(SentAt.AddDays(15), info.ExpiresAt);
    }

    [Fact]
    public void For_SinArchivosOAntesDeEnviar()
    {
        Assert.Null(Retention().For(Detail(OrderStatuses.Sent, Key(1))));
        var preparing = Retention().For(Detail(OrderStatuses.ToFulfill, File(1, 10)))!;
        Assert.Null(preparing.ExpiresAt);
        Assert.Equal(30, preparing.Days);
    }

    [Theory]
    [InlineData("55 1234 5678", "https://wa.me/525512345678?text=")]
    [InlineData("+52 (55) 1234-5678", "https://wa.me/525512345678?text=")]
    [InlineData("525512345678", "https://wa.me/525512345678?text=")]
    public void SupportLinks_Normaliza(string number, string prefix)
    {
        var url = SupportLinks.WhatsApp(number, "AV-2612-88BE");
        Assert.NotNull(url);
        Assert.StartsWith(prefix, url);
        Assert.Contains(Uri.EscapeDataString("AV-2612-88BE"), url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("15551234567")]
    public void SupportLinks_InvalidoNoMuestra(string? number) => Assert.Null(SupportLinks.WhatsApp(number, "AV-2612-88BE"));

    [Theory]
    [InlineData(1L, "1 KB")]
    [InlineData(3000L, "3 KB")]
    [InlineData(1024L * 1024, "1 MB")]
    [InlineData(13L * 1024 * 1024 + 400_000, "13.4 MB")]
    public void SizeText(long bytes, string text) => Assert.Equal(text, TicketViewModel.SizeText(bytes));

    [Fact]
    public void DateText_EnHoraDeMexico() =>
        Assert.Equal("15 de enero de 2027", TicketViewModel.DateText(new DateTime(2027, 1, 16, 3, 0, 0, DateTimeKind.Utc))); // 21:00 del 15 en CDMX

    [Fact]
    public void LinkHost_SoloElDominio()
    {
        Assert.Equal("drive.example.com", TicketViewModel.LinkHost("https://drive.example.com/carpeta/abc?x=1"));
        Assert.Equal("no-es-url", TicketViewModel.LinkHost("no-es-url"));
    }

    [Theory]
    [InlineData(OrderStatuses.PendingPayment, false, false)]
    [InlineData(OrderStatuses.ToFulfill, false, true)]
    [InlineData(OrderStatuses.Sent, true, false)]
    [InlineData(OrderStatuses.Completed, true, false)]
    [InlineData(OrderStatuses.Cancelled, false, false)]
    public void TicketDeliveries_VisibleSoloEnviadaOTerminada(string status, bool visible, bool preparing)
    {
        var d = new TicketDeliveries(status, [], null, null);
        Assert.Equal(visible, d.Visible);
        Assert.Equal(preparing, d.Preparing);
        Assert.Equal(visible, CustomerDeliveryService.IsVisible(status));
    }

    [Fact]
    public void TicketDelivery_ArchivoVencido()
    {
        var expired = new DeliveryDto { DeliveryType = "File", FileExpiredAt = SentAt };
        Assert.True(new TicketDelivery(new OrderItemDto(), null, expired).FileExpired);
        Assert.False(new TicketDelivery(new OrderItemDto(), null, Key(1)).FileExpired);
        Assert.Equal("Pending", new TicketDelivery(new OrderItemDto(), null, null).Kind);
    }
}
