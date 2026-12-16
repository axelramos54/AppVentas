using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Http;

namespace AppVentas.Tests.Unit;

// F3/B3.3 · Piezas sin BD: cookie de pedidos recientes, datos para transferir, insignias y avance del ticket.
public class B3_3_CheckoutUnitTests
{
    private static string Token(char c) => new(c, 43);

    private static HttpContext WithCookie(string? value)
    {
        var context = new DefaultHttpContext();
        if (value is not null) context.Request.Headers.Cookie = $"{RecentTickets.CookieName}={value}";
        return context;
    }

    [Fact]
    public void Recientes_LeeValidosSinRepetirYHastaCinco()
    {
        var parts = new[] { "AV-2612-AAAA", "AV-2612-BBBB", "AV-2612-AAAA", "AV-2612-CCCC", "AV-2612-DDDD", "AV-2612-EEEE", "AV-2612-FFFF" }
            .Select(c => $"{c}.{Token('a')}");
        var value = string.Join('|', parts.Prepend("basura").Prepend($"AV-2612-GGGG.corto"));

        var read = RecentTickets.Read(WithCookie(value));

        Assert.Equal(["AV-2612-AAAA", "AV-2612-BBBB", "AV-2612-CCCC", "AV-2612-DDDD", "AV-2612-EEEE"], read.Select(t => t.Code));
        Assert.Empty(RecentTickets.Read(WithCookie(null)));
        Assert.Equal($"/pedido/AV-2612-AAAA?t={Token('a')}", read[0].Url);
    }

    [Fact]
    public void Recientes_RecordarPoneAlFrenteYEscribeCookieSegura()
    {
        var existing = string.Join('|', Enumerable.Range(0, 5).Select(i => $"AV-2612-AAA{(char)('A' + i)}.{Token('b')}"));
        var context = WithCookie(existing);
        var environment = new FakeEnvironment("Production");

        new RecentTickets(environment).Remember(context, "AV-2612-ZZZZ", Token('c'));

        var header = Uri.UnescapeDataString(context.Response.Headers.SetCookie.ToString());
        Assert.StartsWith($"{RecentTickets.CookieName}=AV-2612-ZZZZ.{Token('c')}", header);
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", header, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AV-2612-AAAE", header);                                       // el más viejo sale (máximo 5)
        Assert.Equal(5, header.Split(';')[0].Split('|').Length);
    }

    [Fact]
    public void DatosDeTransferencia_CompletosOVaciosYClabeAgrupada()
    {
        static SiteSettingsSnapshot Snapshot(params (string Key, string Value)[] values) =>
            new(values.ToDictionary(v => v.Key, v => new SiteSettingDto { Key = v.Key, Value = v.Value }));

        var empty = PaymentInfo.From(Snapshot((SiteSettingKeys.TransferBank, "  ")));
        var full = PaymentInfo.From(Snapshot((SiteSettingKeys.TransferBank, "Banco"), (SiteSettingKeys.TransferBeneficiary, "Titular"),
            (SiteSettingKeys.TransferClabe, "012180001234567897"), (SiteSettingKeys.ReceiptInstructions, "Por WhatsApp")));

        Assert.False(empty.IsConfigured);
        Assert.Equal(PaymentInfo.DefaultInstructions, empty.Instructions);
        Assert.Null(empty.ReceiptInstructions);
        Assert.True(full.IsConfigured);
        Assert.Equal("Por WhatsApp", full.ReceiptInstructions);
        Assert.Equal("012 180 00123456789 7", PaymentInfo.GroupClabe("012180001234567897"));
        Assert.Equal("123", PaymentInfo.GroupClabe("123"));                                    // si no son 18 dígitos, tal cual
    }

    [Theory]
    [InlineData(OrderStatuses.PendingPayment, "pending", 0)]
    [InlineData(OrderStatuses.ReceiptReceived, "proof", 1)]
    [InlineData(OrderStatuses.Rejected, "rejected", 1)]
    [InlineData(OrderStatuses.ToFulfill, "todo", 2)]
    [InlineData(OrderStatuses.Sent, "sent", 3)]
    [InlineData(OrderStatuses.Completed, "done", 4)]
    [InlineData(OrderStatuses.Cancelled, "cancelled", -1)]
    public void Insignia_YAvancePorEstado(string status, string modifier, int step)
    {
        var badge = OrderStatusBadge.For(status, "Nombre de la BD");

        Assert.Equal($"av-status av-status--{modifier}", badge.CssClass);
        Assert.Equal("Nombre de la BD", badge.Label);
        Assert.Equal(status, badge.Code);
        Assert.Equal(step, OrderStatusBadge.StepOf(status));
    }

    private sealed class FakeEnvironment(string name) : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "AppVentas";
        public string WebRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
