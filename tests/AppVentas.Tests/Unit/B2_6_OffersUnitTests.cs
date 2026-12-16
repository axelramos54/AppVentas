using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.ViewComponents;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace AppVentas.Tests.Unit;

// F2/B2.6 · Sin BD: precio que se muestra, porcentaje, estado en la dirección (promociones y paquete),
// eventos del armado y la tarjeta del aside.
public class B2_6_OffersUnitTests
{
    private static CategoryActionDto Action(string type) => new() { ActionTypeCode = type, Label = type };

    private static QueryCollection Query(params (string Key, string Value)[] pairs) =>
        new(pairs.GroupBy(p => p.Key).ToDictionary(g => g.Key, g => new StringValues(g.Select(p => p.Value).ToArray())));

    [Fact]
    public void Precio_ConPromocion_TachadoEInsignia()
    {
        var pricing = ItemPricing.From(59m, false, 50m);

        Assert.True(pricing.HasPromotion);
        Assert.Equal(50m, pricing.Current);
        Assert.Equal(59m, pricing.Original);
        Assert.Equal(15, pricing.Percent);
        Assert.Equal("−15 %", pricing.BadgeText);
        Assert.Equal("$50.00", pricing.Text);
        Assert.Equal("$59.00", pricing.OriginalText);
    }

    [Theory]
    [InlineData(59.0, null)]      // sin promoción
    [InlineData(59.0, 59.0)]      // no rebaja: se ignora
    [InlineData(59.0, 70.0)]
    public void Precio_SinRebaja_NoHayPromocion(double price, double? promo)
    {
        var pricing = ItemPricing.From((decimal)price, false, (decimal?)promo);

        Assert.False(pricing.HasPromotion);
        Assert.Null(pricing.BadgeText);
        Assert.Equal((decimal)price, pricing.Current);
    }

    [Fact]
    public void Precio_ConsultarPrecio_IgnoraPromocion()
    {
        var pricing = ItemPricing.From(null, true, 10m);

        Assert.True(pricing.OnRequest);
        Assert.Equal(ItemCard.PriceOnRequestText, pricing.Text);
        Assert.False(pricing.HasPromotion);
    }

    [Theory]
    [InlineData(149, 99, 34)]
    [InlineData(309, 99, 68)]
    [InlineData(100, 80, 20)]
    [InlineData(39, 33, 15)]
    public void Porcentaje_Redondeado(int price, int promo, int percent) =>
        Assert.Equal(percent, ItemCard.DiscountPercent(price, promo));

    [Fact]
    public void Paquete_AhorroMaximoNuncaNegativo()
    {
        Assert.Equal(150m, new BundleDto { Price = 150, MaxNormalTotal = 300 }.MaxSavings);
        Assert.Equal(0m, new BundleDto { Price = 300, MaxNormalTotal = 150 }.MaxSavings);
    }

    [Fact]
    public void Estado_PromocionesYPaquete_SoloConSusBotones()
    {
        var query = Query(("promociones", "1"), ("paquete", "tres-programas"));

        var off = CatalogState.Parse(query, [Action(CatalogCodes.ActionTypes.Popular)]);
        var on = CatalogState.Parse(query, [Action(CatalogCodes.ActionTypes.Promotions), Action(CatalogCodes.ActionTypes.Bundle)]);

        Assert.False(off.OnlyPromotions);
        Assert.Null(off.Bundle);
        Assert.True(on.OnlyPromotions);
        Assert.Equal("tres-programas", on.Bundle);
        Assert.True(on.HasFilters);
        Assert.False(on.IsDefault);
        Assert.Equal("promociones=1&paquete=tres-programas", on.ToQueryString());

        var query2 = on.ToItemQuery(7, [], 1);
        Assert.True(query2.OnlyPromotions);
        Assert.Equal("tres-programas", query2.BundleSlug);
    }

    [Theory]
    [InlineData("Tres Programas")]
    [InlineData("../x")]
    [InlineData("")]
    public void Estado_PaqueteConSlugInvalido_SeIgnora(string value)
    {
        var state = CatalogState.Parse(Query(("paquete", value)), [Action(CatalogCodes.ActionTypes.Bundle)]);

        Assert.Null(state.Bundle);
    }

    [Fact]
    public void Estado_PromocionesYPaqueteSonReservados() =>
        Assert.True(CatalogState.Reserved.IsSupersetOf(["promociones", "paquete"]));

    [Fact]
    public void Analitica_EventosDelArmado()
    {
        Assert.True(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "BundleItemAdd", Category = "musica", Bundle = "cinco-albumes", Item = "eco-austral" }));
        Assert.True(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "BundleItemRemove", Category = "musica", Bundle = "cinco-albumes", Item = "eco-austral" }));
        Assert.False(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "BundleItemAdd", Category = "musica", Item = "eco-austral" }));         // sin paquete
        Assert.False(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "BundleItemAdd", Category = "musica", Bundle = "Cinco Álbumes", Item = "eco-austral" }));
        Assert.False(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "ShelfItemClick", Category = "musica", Bundle = "x", Item = "eco-austral" })); // paquete donde no va
        Assert.False(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "BundleComplete", Category = "musica", Bundle = "x" }));                     // solo el servidor
    }

    [Fact]
    public void Aside_TarjetaDeLaPromocion()
    {
        var aside = AsideViewComponent.ToAside(new PromotionDto
        {
            Name = "Apps de temporada", CategorySlug = "aplicaciones", CategoryName = "Aplicaciones",
            DiscountType = "Percent", DiscountValue = 30, MaxPercent = 30,
            EndsAt = new DateTime(2026, 12, 23, 5, 0, 0, DateTimeKind.Utc),  // 22 dic, 23:00 en México
        });

        Assert.NotNull(aside);
        Assert.Equal("Apps de temporada", aside.Title);
        Assert.Equal("30 % de descuento en Aplicaciones. Termina el 22 de diciembre.", aside.Description);
        Assert.Equal("/servicios/aplicaciones?promociones=1", aside.Url);
        Assert.Null(AsideViewComponent.ToAside(null));
    }
}
