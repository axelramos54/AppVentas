using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.DataProtection;

namespace AppVentas.Tests.Unit;

// F3/B3.1 · Sin BD: código del pedido, token del ticket, cifrado de entregas, pasarela desactivada y agrupación de líneas.
public class B3_1_SalesUnitTests
{
    [Fact]
    public void Codigo_FormatoAAMMyAlfabetoSinConfusiones()
    {
        var code = OrderCodes.NewCode(new DateTime(2026, 12, 16, 23, 59, 0));

        Assert.Matches(@"^AV-2612-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}$", code);
        Assert.True(OrderCodes.IsValidCode(code));
        Assert.DoesNotContain(OrderCodes.Alphabet, c => c is '0' or 'O' or '1' or 'I');
        Assert.Equal(32, OrderCodes.Alphabet.Distinct().Count());
    }

    [Theory]
    [InlineData(" av-2612-7k4q ", true)]
    [InlineData("AV-2612-7K4O", false)]   // O no está en el alfabeto
    [InlineData("AV-26A2-7K4Q", false)]
    [InlineData("AV-2612-7K4", false)]
    [InlineData(null, false)]
    public void Codigo_SeNormalizaYValida(string? input, bool valid) =>
        Assert.Equal(valid, OrderCodes.IsValidCode(OrderCodes.NormalizeCode(input)));

    [Fact]
    public void Codigo_RaraVezSeRepite()
    {
        var codes = Enumerable.Range(0, 500).Select(_ => OrderCodes.NewCode(DateTime.Now)).ToList();
        Assert.True(codes.Distinct().Count() >= 495);
    }

    [Fact]
    public void Token_AleatorioDe43YSoloSuHash()
    {
        var a = OrderCodes.NewToken();
        var b = OrderCodes.NewToken();

        Assert.Equal(OrderCodes.TokenLength, a.Length);
        Assert.True(OrderCodes.IsValidToken(a));
        Assert.NotEqual(a, b);
        Assert.Equal(32, OrderCodes.HashToken(a).Length);
        Assert.Equal(OrderCodes.HashToken(a), OrderCodes.HashToken(a));
        Assert.NotEqual(OrderCodes.HashToken(a), OrderCodes.HashToken(b));
        Assert.False(OrderCodes.IsValidToken(a[..42]));
        Assert.False(OrderCodes.IsValidToken(a[..42] + "=")); // sin relleno ni caracteres fuera de Base64Url
    }

    [Fact]
    public void Entregas_ClaveCifradaYAlteradaNoSeDescifra()
    {
        var protector = new DeliveryProtector(new EphemeralDataProtectionProvider());

        var stored = protector.Protect("ABCD-1234");

        Assert.DoesNotContain("ABCD-1234", stored);
        Assert.Equal("ABCD-1234", protector.Unprotect(stored));
        Assert.Null(protector.Unprotect(stored + "x"));
        Assert.Null(new DeliveryProtector(new EphemeralDataProtectionProvider()).Unprotect(stored)); // otras llaves
    }

    [Fact]
    public async Task Pasarela_DesactivadaRespondeProximamente()
    {
        var gateway = new NotImplementedPaymentGateway();

        var created = await gateway.CreateAsync(new PaymentRequest(1, "AV-2612-7K4Q", 100m, "MXN", "/"), default);
        var confirmed = await gateway.ConfirmAsync("ref", default);

        Assert.False(gateway.IsEnabled);
        Assert.Equal(BusinessErrorCode.InvalidData, created.Code);
        Assert.Equal(NotImplementedPaymentGateway.UnavailableMessage, created.Message);
        Assert.True(confirmed.IsFailure);
    }

    [Fact]
    public void Detalle_PaqueteComoPadreConComponentes()
    {
        OrderItemDto[] items =
        [
            new() { Id = 1, ItemId = 10, Name = "Suelto", DeliveryType = "Key", SortOrder = 100 },
            new() { Id = 2, BundleId = 5, Name = "Paquete", SortOrder = 200 },
            new() { Id = 4, ParentOrderItemId = 2, ItemId = 12, Name = "B", DeliveryType = "Link", SortOrder = 202 },
            new() { Id = 3, ParentOrderItemId = 2, ItemId = 11, Name = "A", DeliveryType = "File", SortOrder = 201 },
        ];
        var detail = new OrderDetail(new OrderDto(), items, [], [], [new() { OrderItemId = 1 }, new() { OrderItemId = 3 }]);

        Assert.Equal([1, 2], detail.Lines.Select(l => l.Id));
        Assert.Equal([3, 4], detail.ComponentsOf(2).Select(l => l.Id));
        Assert.Equal([1, 3, 4], detail.Deliverables.Select(l => l.Id));
        Assert.False(detail.AllDelivered);
        Assert.True(items[1].IsBundle);
        Assert.True(items[2].IsComponent);
    }

    [Fact]
    public void MaquinaDeEstados_NombresYTransiciones()
    {
        var machine = new OrderStateMachine(
            [new() { Code = OrderStatuses.PendingPayment, Name = "Pendiente de pago" }, new() { Code = OrderStatuses.Cancelled, Name = "Cancelada", IsFinal = true }],
            [new() { FromStatus = OrderStatuses.PendingPayment, ToStatus = OrderStatuses.Cancelled, Permission = Permissions.Orders.Cancel }]);

        Assert.Equal("Cancelada", machine.NameOf(OrderStatuses.Cancelled));
        Assert.Equal("Otro", machine.NameOf("Otro"));
        Assert.True(machine.Allows(OrderStatuses.PendingPayment, OrderStatuses.Cancelled));
        Assert.False(machine.Allows(OrderStatuses.Cancelled, OrderStatuses.PendingPayment));
        Assert.Contains(Permissions.Orders.Cancel, Permissions.All);
    }
}
