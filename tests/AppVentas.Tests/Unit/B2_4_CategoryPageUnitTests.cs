using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace AppVentas.Tests.Unit;

// F2/B2.4 · Estado de la categoría en la dirección, texto de búsqueda normalizado y clics en botones.
public class B2_4_CategoryPageUnitTests
{
    private static readonly IReadOnlyList<CategoryActionDto> Actions =
    [
        new() { Id = 1, ActionTypeCode = "Creator", Label = "Director", Config = "{\"attribute\":\"director\"}" },
        new() { Id = 2, ActionTypeCode = "Genre", Label = "Género", Config = "{\"attribute\":\"genre\"}" },
        new() { Id = 3, ActionTypeCode = "Collections", Label = "Series" },
        new() { Id = 4, ActionTypeCode = "New", Label = "Estrenos", Config = "{\"attribute\":\"year\"}" },
        new() { Id = 5, ActionTypeCode = "Format", Label = "Calidad", Config = "{\"attribute\":\"quality\"}" },
    ];

    private static IQueryCollection Query(params (string Key, string[] Values)[] pairs) =>
        new QueryCollection(pairs.ToDictionary(p => p.Key, p => new StringValues(p.Values)));

    [Fact]
    public void Parse_SoloParametrosDeBotonesActivos()
    {
        var state = CatalogState.Parse(Query(
            ("q", ["  sombras  "]),
            ("genre", ["Drama", "drama", "Comedia", ""]),
            ("artist", ["Otro"]),              // no es de esta categoría
            ("colecciones", ["1"]),
            ("orden", ["populares"])),         // «Más pedidos» no está activo
            Actions);

        Assert.Equal("sombras", state.Search);
        Assert.Equal(["Drama", "Comedia"], state.ValuesFor("genre"));
        Assert.Empty(state.ValuesFor("artist"));
        Assert.True(state.OnlyCollections);
        Assert.Equal(ItemSort.Name, state.Sort);
    }

    [Fact]
    public void Parse_EstrenosUsaElAtributoConfigurado()
    {
        var state = CatalogState.Parse(Query(("orden", ["nuevos"])), Actions);
        var query = state.ToItemQuery(7, Actions, 2);

        Assert.Equal(ItemSort.Newest, query.Sort);
        Assert.Equal("year", query.SortAttributeKey);
        Assert.Equal(2, query.Page);
        Assert.Equal(ItemQuery.DefaultPageSize, query.PageSize);
    }

    [Fact]
    public void ToQueryString_OrdenEstableYCodificado()
    {
        var state = CatalogState.Parse(Query(("quality", ["4K"]), ("genre", ["Ciencia ficción"]), ("q", ["a&b"]), ("orden", ["nuevos"])), Actions);

        Assert.Equal("q=a%26b&genre=Ciencia%20ficci%C3%B3n&quality=4K&orden=nuevos", state.ToQueryString());
        Assert.True(CatalogState.Empty.IsDefault);
        Assert.Equal("", CatalogState.Empty.ToQueryString());
    }

    [Fact]
    public void Parse_LimitaValoresYLongitud()
    {
        var many = Enumerable.Range(1, 40).Select(i => $"v{i}").ToArray();
        var state = CatalogState.Parse(Query(("genre", many), ("q", [new string('x', 300)])), Actions);

        Assert.Equal(CatalogState.MaxValuesPerKey, state.ValuesFor("genre").Count);
        Assert.Equal(ItemQuery.MaxSearchLength, state.Search!.Length);
    }

    [Theory]
    [InlineData("  Ámbar   Rojo ", "ambar rojo")]
    [InlineData("ECOS DEL NORTE", "ecos del norte")]
    [InlineData("niño", "nino")]
    [InlineData("   ", "")]
    public void SearchText_Normaliza(string input, string expected) => Assert.Equal(expected, SearchText.Normalize(input));

    [Theory]
    [InlineData("Genre", true)]
    [InlineData("Recommend", true)]
    [InlineData("Otro", false)]
    [InlineData(null, false)]
    public void Analitica_ActionClick(string? action, bool valid) =>
        Assert.Equal(valid, AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "ActionClick", Category = "peliculas", Action = action }));

    [Fact]
    public void Analitica_ActionEnOtroTipo_SeRechaza() =>
        Assert.False(AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "CategoryClick", Category = "peliculas", Action = "Genre" }));
}
