using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Tests.Unit;

// F2/B2.2 · Inicio sin BD: tarjeta (iniciales, tono, precio), configuración tipada, aside y validación de clics.
public class B2_2_HomeUnitTests
{
    [Theory]
    [InlineData("Sombras de Ámbar", "SÁ")]
    [InlineData("Ecos del Norte", "EN")]
    [InlineData("Nimbo Studio Pro", "NS")]
    [InlineData("la", "·")]
    [InlineData("", "·")]
    public void Initials_DosPalabrasConContenido(string name, string expected) => Assert.Equal(expected, ItemCard.Initials(name));

    [Fact]
    public void Tone_EsEstableYEnRango()
    {
        Assert.Equal(ItemCard.Tone("ecos-de-ambar"), ItemCard.Tone("ecos-de-ambar"));
        Assert.All(new[] { "a", "b", "sombras-de-papel", "" }, s => Assert.InRange(ItemCard.Tone(s), 0, ItemCard.ToneCount - 1));
    }

    [Theory]
    [InlineData(1299.5, false, "$1,299.50")]
    [InlineData(59.0, false, "$59.00")]
    [InlineData(null, true, "Consultar precio")]
    public void Price_FormatoMxOConsultar(double? price, bool onRequest, string expected) =>
        Assert.Equal(expected, ItemCard.Price(price is null ? null : (decimal)price, onRequest));

    [Fact]
    public void ItemCardModel_UrlDefinitiva() =>
        Assert.Equal("/servicios/peliculas/sombras-de-ambar",
            new ItemCardModel(new ItemSummaryDto { Slug = "sombras-de-ambar", Name = "x" }, "peliculas").Url);

    private static SiteSettingsSnapshot Snapshot(params (string Key, string? Value, string Type)[] rows) =>
        new(rows.ToDictionary(r => r.Key, r => new SiteSettingDto { Key = r.Key, Value = r.Value, DataType = r.Type }));

    [Fact]
    public void Snapshot_LecturaTipadaConRespaldo()
    {
        var s = Snapshot(("a", " hola ", "Text"), ("n", "30", "Int"), ("bad", "x", "Int"), ("empty", "", "Text"));

        Assert.Equal("hola", s.Text("a"));
        Assert.Equal("def", s.Text("empty", "def"));
        Assert.Null(s.OptionalText("empty"));
        Assert.Equal(24, s.Int("n", 10, 1, 24));     // se limita al máximo
        Assert.Equal(10, s.Int("bad", 10));
        Assert.Equal(10, s.Int("missing", 10));
    }

    [Fact]
    public void Aside_DesdeConfiguracion_YRespaldoSiElJsonNoSirve()
    {
        var ok = AsideViewModel.From(Snapshot(
            (SiteSettingKeys.AsideStepsTitle, "Así compras", "Text"),
            (SiteSettingKeys.AsideSteps, "[{\"strong\":\"Uno\",\"text\":\"primero\"},{\"strong\":\"Dos\",\"text\":\"después\"}]", "Json"),
            (SiteSettingKeys.AsideSupportHours, "  9 a 18  ", "Text")));
        var broken = AsideViewModel.From(Snapshot((SiteSettingKeys.AsideSteps, "{no es json", "Json")));

        Assert.Equal("Así compras", ok.StepsTitle);
        Assert.Equal(["Uno", "Dos"], ok.Steps.Select(s => s.Strong));
        Assert.Equal("9 a 18", ok.SupportHours);
        Assert.Equal(AsideViewModel.DefaultSteps, broken.Steps);
        Assert.Equal(AsideViewModel.DefaultStepsTitle, broken.StepsTitle);
        Assert.Null(broken.SupportHours);
    }

    [Theory]
    [InlineData("ShelfItemClick", "peliculas", "sombras-de-ambar", true)]
    [InlineData("ShelfViewAll", "musica", null, true)]
    [InlineData("ShelfViewAll", "musica", "extra", false)]
    [InlineData("ShelfItemClick", "peliculas", null, false)]
    [InlineData("PageView", "peliculas", null, false)]
    [InlineData("ShelfViewAll", "Mayus", null, false)]
    [InlineData(null, "peliculas", null, false)]
    public void Analitica_SoloTiposYSlugsPermitidos(string? type, string? category, string? item, bool valid) =>
        Assert.Equal(valid, AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = type, Category = category, Item = item }));
}
