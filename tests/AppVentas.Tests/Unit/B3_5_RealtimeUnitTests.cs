using AppVentas.Web.Infrastructure.Realtime;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Http.Connections;

namespace AppVentas.Tests.Unit;

// F3/B3.5 · Texto y datos de los avisos del panel.
public class B3_5_RealtimeUnitTests
{
    private static OrderNoticeDto Order(string name = "Laura Méndez", string channel = "Web") => new()
    {
        Id = 9, Code = "AV-2612-ABCD", CustomerName = name, Total = 1287.5m, Channel = channel, Status = "ReceiptReceived", StatusName = "Comprobante recibido",
    };

    [Theory]
    [InlineData("Laura Méndez", "Laura M.")]
    [InlineData("Miguel Ángel Torres", "Miguel T.")]
    [InlineData("  sofía   herrera ", "sofía H.")]
    [InlineData("Cher", "Cher")]
    [InlineData("   ", "Cliente")]
    [InlineData(null, "Cliente")]
    public void NombreAbreviado(string? name, string expected) => Assert.Equal(expected, CustomerNames.Short(name));

    [Theory]
    [InlineData("Web", " · Sitio")]
    [InlineData("Telegram", " · Telegram")]
    [InlineData("WhatsApp", " · WhatsApp")]
    public void PedidoNuevo_ConCanal(string channel, string suffix)
    {
        var notice = AdminNotice.From(OrderNoticeKind.OrderCreated, Order(channel: channel), 4, null);

        Assert.Equal("Pedido nuevo AV-2612-ABCD · Laura M. · $1,287.50" + suffix, notice.Message);
        Assert.Equal("OrderCreated", notice.Kind);
        Assert.Equal("/admin/pedidos/AV-2612-ABCD", notice.Url);
        Assert.True(notice.Toast);
        Assert.Equal(4, notice.Attend);
    }

    [Fact]
    public void Comprobante_LlevaQuienLoRegistro()
    {
        var notice = AdminNotice.From(OrderNoticeKind.PaymentReceiptReceived, Order(), 2, 15);

        Assert.Equal("Comprobante recibido · AV-2612-ABCD · Laura M. · $1,287.50", notice.Message);
        Assert.True(notice.Toast);
        Assert.Equal(15, notice.ByUserId);
        Assert.Equal("ReceiptReceived", notice.Status);
    }

    [Fact]
    public void OtroCambio_SinAvisoFlotante()
    {
        var notice = AdminNotice.From(OrderNoticeKind.OrderChanged, Order(), 1, 3);

        Assert.False(notice.Toast);
        Assert.Null(notice.Message);
        Assert.Equal("AV-2612-ABCD", notice.Code);
    }

    [Fact]
    public void SinPedido_SoloContador()
    {
        var notice = AdminNotice.From(OrderNoticeKind.OrderCreated, null, 5, null);

        Assert.False(notice.Toast);
        Assert.Null(notice.Code);
        Assert.Null(notice.Url);
        Assert.Equal(5, notice.Attend);
    }

    [Fact]
    public void Prueba_NoTocaElContador()
    {
        var notice = AdminNotice.Test(new DateTimeOffset(2026, 12, 16, 18, 5, 9, TimeSpan.Zero)); // 12:05:09 en Ciudad de México

        Assert.Equal("Aviso de prueba · 12:05:09", notice.Message);
        Assert.Equal(-1, notice.Attend);
        Assert.True(notice.Toast);
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets, "WebSockets")]
    [InlineData(HttpTransportType.ServerSentEvents, "ServerSentEvents")]
    [InlineData(HttpTransportType.LongPolling, "LongPolling")]
    [InlineData(null, "Desconocido")]
    public void NombreDelTransporte(HttpTransportType? transport, string expected) => Assert.Equal(expected, AdminHub.TransportName(transport));
}
