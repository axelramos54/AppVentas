using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Tests.Unit;

// F2/B2.3 · Servicios sin BD: tarjeta de categoría (conteo, disponibilidad, marcador) y clic aceptado.
public class B2_3_ServicesUnitTests
{
    [Theory]
    [InlineData(1, "1 servicio")]
    [InlineData(48, "48 servicios")]
    [InlineData(1200, "1,200 servicios")]
    public void CountLabel_SingularYPlural(int count, string expected) => Assert.Equal(expected, CategoryCardModel.CountLabel(count));

    [Fact]
    public void Tarjeta_SinElementos_NoDisponible()
    {
        var empty = new CategoryCardModel(new CategoryDto { Name = "Juegos de Mesa", Slug = "juegos", ItemCount = 0 });
        var full = new CategoryCardModel(new CategoryDto { Name = "Películas", Slug = "peliculas", ItemCount = 48 });

        Assert.False(empty.IsAvailable);
        Assert.True(full.IsAvailable);
        Assert.Equal("/servicios/peliculas", full.Url);
        Assert.Equal("JM", empty.Initials);
        Assert.Equal(ItemCard.Tone("peliculas"), full.PlaceholderTone);
    }

    [Theory]
    [InlineData("musica", null, true)]
    [InlineData("musica", "algo", false)]
    [InlineData("Música", null, false)]
    public void Analitica_CategoryClick(string category, string? item, bool valid) =>
        Assert.Equal(valid, AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "CategoryClick", Category = category, Item = item }));
}
