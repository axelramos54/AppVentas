using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Tests.Unit;

// F2/B2.5 · Modelo de la hoja de detalle sin BD: entrega, carrito/preguntar, resumen y dirección.
public class B2_5_ItemDetailUnitTests
{
    private static ItemDetailViewModel Model(string delivery = "Key", decimal? price = 99m, bool onRequest = false, string? shortDescription = null) =>
        new(new ItemDetail(new ItemDetailDto { Name = "Ecos de Ámbar", Slug = "ecos-de-ambar", DeliveryType = delivery, Price = price, IsPriceOnRequest = onRequest, ShortDescription = shortDescription }, []),
            new CategoryDto { Name = "Películas", Slug = "peliculas" }, [], []);

    [Theory]
    [InlineData("File", "Recibes un archivo")]
    [InlineData("Key", "Recibes una clave")]
    [InlineData("Link", "Recibes un enlace")]
    public void Entrega_FraseSegunTipo(string type, string text) => Assert.Equal(text, Model(type).Delivery.Text);

    [Fact]
    public void SinPrecio_NoSeAgregaAlCarrito()
    {
        Assert.True(Model().CanAddToCart);
        Assert.False(Model(price: null, onRequest: true).CanAddToCart);
        Assert.Equal("Consultar precio", Model(price: null, onRequest: true).PriceText);
    }

    [Fact]
    public void Resumen_YDireccion()
    {
        Assert.Equal("Ecos de Ámbar en Películas.", Model().Summary);
        Assert.Equal("Corta.", Model(shortDescription: "Corta.").Summary);
        Assert.Equal("/servicios/peliculas/ecos-de-ambar", Model().Url);
        Assert.Equal("EÁ", Model().Initials);
    }
}
