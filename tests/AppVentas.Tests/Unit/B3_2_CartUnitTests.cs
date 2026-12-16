using System.Security.Claims;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AppVentas.Tests.Unit;

// F3/B3.2 · Sin BD: totales del carrito (solo lo disponible, 5A), precios por línea, resumen del indicador y cookie del invitado.
public class B3_2_CartUnitTests
{
    private static CartLineDto Item(int id, decimal normal, decimal unit, bool available = true) => new()
    {
        CartItemId = id, ItemId = id, Name = $"E{id}", Slug = $"e{id}", CategorySlug = "programas", CategoryName = "Programas",
        NormalPrice = normal, UnitPrice = unit, DeliveryType = "Key", IsAvailable = available,
    };

    private static CartLineDto Bundle(int id, decimal normal, decimal price, bool available = true) => new()
    {
        CartItemId = id, BundleId = 7, Name = "Tres", Slug = "tres-programas", CategorySlug = "programas", CategoryName = "Programas",
        ItemCount = 3, NormalPrice = normal, UnitPrice = price, IsAvailable = available,
    };

    [Fact]
    public void Totales_SoloLoDisponibleYComoElPedido()
    {
        var cart = CartView.From(new CartContents([Item(1, 100, 90), Bundle(2, 180, 150), Item(3, 50, 50, available: false)], []));

        Assert.Equal(280m, cart.Subtotal);
        Assert.Equal(240m, cart.Total);
        Assert.Equal(40m, cart.Discount);
        Assert.Equal(3, cart.Count);
        Assert.Equal(2, cart.AvailableCount);
        Assert.True(cart.HasUnavailable);
        Assert.False(cart.CanCheckout);                                            // 5A: hay que quitar lo no disponible
        Assert.True(CartView.From(new CartContents([Item(1, 100, 90)], [])).CanCheckout);
        Assert.False(CartView.Empty.CanCheckout);
        Assert.True(CartView.Empty.IsEmpty);
    }

    [Fact]
    public void Linea_PromocionPaqueteYEnlaces()
    {
        var components = new List<CartComponentDto> { new() { CartItemId = 2, ItemId = 10, Name = "A" }, new() { CartItemId = 9, ItemId = 11, Name = "B" } };
        var cart = CartView.From(new CartContents([Item(1, 100, 90), Bundle(2, 180, 150)], components));
        var single = cart.Lines[0];
        var bundle = cart.Lines[1];

        Assert.Equal("−10 %", single.Pricing.BadgeText);
        Assert.Equal("/servicios/programas/e1", single.Url);
        Assert.Null(single.BundleSavings);
        Assert.Equal(30m, bundle.BundleSavings);
        Assert.Equal("/servicios/programas?paquete=tres-programas", bundle.Url);
        Assert.Equal(["A"], bundle.Components.Select(c => c.Name));
        Assert.Null(new CartLineView(Item(3, 50, 50, available: false), []).Pricing.BadgeText);
    }

    [Fact]
    public void Resumen_SueltosPaquetesYEtiqueta()
    {
        var summary = CartSummary.From(
            [new() { CartItemId = 1, ItemId = 30 }, new() { CartItemId = 2, BundleId = 5 }, new() { CartItemId = 3, ItemId = 4 }],
            [new() { CartItemId = 2, ItemId = 8 }, new() { CartItemId = 2, ItemId = 6 }]);

        Assert.Equal(3, summary.Count);
        Assert.Equal([4, 30], summary.ItemIds);
        Assert.Equal([6, 8], summary.BundledItemIds);
        Assert.Equal("Carrito, 3 servicios", summary.Label);
        Assert.Equal("Carrito, 1 servicio", (summary with { Count = 1 }).Label);
        Assert.Equal("Carrito vacío", CartSummary.Empty.Label);
    }

    [Theory]
    [InlineData("0f8fad5bd9cb469fa16570867728950e", true)]
    [InlineData("0f8fad5b-d9cb-469f-a165-70867728950e", false)]  // solo el formato N
    [InlineData("00000000000000000000000000000000", false)]
    [InlineData("<script>", false)]
    public void Cookie_SoloUnGuidValido(string value, bool valid)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{CartIdentity.CookieName}={value}";

        Assert.Equal(valid, CartIdentity.GuestId(context) is not null);
    }

    [Fact]
    public void Identidad_InvitadoSinCookieNoTieneCarritoYAlEscribirSeCrea()
    {
        var identity = new CartIdentity(new FakeEnvironment());
        var context = new DefaultHttpContext();

        Assert.Null(identity.Current(context));
        var owner = identity.ForWrite(context);
        var cookie = context.Response.Headers.SetCookie.ToString();

        Assert.NotNull(owner.AnonymousId);
        Assert.Null(owner.UserId);
        Assert.Contains($"{CartIdentity.CookieName}={owner.AnonymousId:N}", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=2592000", cookie, StringComparison.OrdinalIgnoreCase);  // 30 días
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);           // fuera de Development, siempre
    }

    [Fact]
    public void Identidad_ConSesionUsaLaCuentaYNoCreaCookie()
    {
        var identity = new CartIdentity(new FakeEnvironment());
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "42")], "test")),
        };
        context.Request.Headers.Cookie = $"{CartIdentity.CookieName}=0f8fad5bd9cb469fa16570867728950e";

        Assert.Equal(CartOwner.ForUser(42), identity.Current(context));
        Assert.Equal(CartOwner.ForUser(42), identity.ForWrite(context));
        Assert.Empty(context.Response.Headers.SetCookie.ToString());
    }

    private sealed class FakeEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "AppVentas";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
