using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Admin;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Tests.Unit;

// F2/B2.7 · Sin BD: versión de fila en el formulario, configuración guiada de botones, atributos en uso y lista de íconos.
public class B2_7_CatalogAdminUnitTests
{
    private static CategoryAttributeDto Attr(int id, string key, bool filterable = true, string type = "Text", bool active = true) =>
        new() { Id = id, Key = key, Label = key, DataType = type, IsFilterable = filterable, IsActive = active };

    private static CategoryActionDto Action(string type, string? config, bool enabled = true, string? label = null) =>
        new() { ActionTypeCode = type, Config = config, IsEnabled = enabled, Label = label ?? type };

    [Fact]
    public void VersionDeFila_IdaYVuelta()
    {
        byte[] version = [0, 0, 0, 0, 0, 0, 0x1F, 0xA0];

        var text = RowVersionText.Encode(version);

        Assert.Equal(version, RowVersionText.Decode(text));
        Assert.Equal("", RowVersionText.Encode([]));
        Assert.Null(RowVersionText.Decode(""));
        Assert.Null(RowVersionText.Decode("no es base64"));
        Assert.Null(RowVersionText.Decode(Convert.ToBase64String([1, 2, 3])));   // no mide 8 bytes
    }

    [Fact]
    public void FormularioDeCategoria_ConservaElOrdenYMandaLaVersion()
    {
        var form = CategoryFormModel.From(new CategoryDto { Id = 7, Name = "Música", Slug = "musica", GridSize = "S", IsActive = true, RowVer = [0, 0, 0, 0, 0, 0, 0, 9] });

        var input = form.ToInput();

        Assert.Null(input.SortOrder);                                          // el orden solo cambia con las flechas
        Assert.Equal(7, input.Id);
        Assert.Equal("S", input.GridSize);
        Assert.Equal(9, input.RowVersion![7]);
    }

    [Theory]
    [InlineData("Genre", "genre", null, "{\"attribute\":\"genre\"}")]
    [InlineData("Creator", "director", 5, "{\"attribute\":\"director\"}")]   // el conteo se ignora
    [InlineData("New", "year", null, "{\"attribute\":\"year\"}")]
    [InlineData("New", "", null, null)]                                      // Novedades sin atributo: fecha de alta
    [InlineData("Recommend", null, 8, "{\"count\":8}")]
    [InlineData("Recommend", null, null, null)]
    [InlineData("Popular", "genre", 3, null)]                                // sin configuración
    public void ConfiguracionGuiada_GeneraElJsonSegunElTipo(string type, string? attribute, int? count, string? expected) =>
        Assert.Equal(expected, AdminActionConfig.ToJson(type, attribute, count));

    [Fact]
    public void ConfiguracionGuiada_AtributosElegibles()
    {
        CategoryAttributeDto[] attributes = [Attr(1, "genre"), Attr(2, "year", false, "Year"), Attr(3, "notes", false), Attr(4, "old", true, active: false)];

        Assert.Equal(["genre"], AdminActionConfig.Eligible("Genre", attributes).Select(a => a.Key));
        Assert.Equal(["year"], AdminActionConfig.Eligible("New", attributes).Select(a => a.Key));
        Assert.Empty(AdminActionConfig.Eligible("Popular", attributes));
    }

    [Fact]
    public void AtributoEnUso_NoSeDesactivaNiDejaDeFiltrar()
    {
        CategoryAttributeDto[] attributes = [Attr(1, "genre"), Attr(2, "year", false, "Year")];
        CategoryActionDto[] actions = [Action("Genre", "{\"attribute\":\"genre\"}", label: "Género"), Action("New", "{\"attribute\":\"year\"}", enabled: false)];

        Assert.Contains("«Género»", CatalogService.AttributeConflict(attributes[0], null, actions, attributes));
        Assert.NotNull(CatalogService.AttributeConflict(attributes[0], Attr(1, "genre", filterable: false), actions, attributes));
        Assert.Null(CatalogService.AttributeConflict(attributes[0], Attr(1, "genre"), actions, attributes));     // solo cambia la etiqueta
        Assert.Null(CatalogService.AttributeConflict(attributes[1], null, actions, attributes));                 // su botón está apagado
    }

    [Fact]
    public void Novedades_NoAceptaUnAtributoDeTexto()
    {
        CategoryAttributeDto[] attributes = [Attr(2, "year", false, "Year")];
        CategoryActionDto[] actions = [Action("New", "{\"attribute\":\"year\"}")];

        Assert.NotNull(CatalogService.AttributeConflict(attributes[0], Attr(2, "year", false, "Text"), actions, attributes));
    }

    [Fact]
    public void UsosDeUnAtributo_MarcaLosApagados()
    {
        CategoryActionDto[] actions = [Action("Genre", "{\"attribute\":\"genre\"}", label: "Género"), Action("Creator", "{\"attribute\":\"genre\"}", false, "Viejo")];

        Assert.Equal(["Género", "Viejo (apagado)"], AdminActionConfig.UsersOf("genre", actions));
        Assert.Empty(AdminActionConfig.UsersOf("year", actions));
    }

    [Fact]
    public void Iconos_SeLeenDelCss()
    {
        const string css = ".bi::before{content:\"\"}.bi-zoom-in::before{content:\"\\f62c\"}.bi-alarm::before{content:\"\\f102\"}.bi-alarm::before{}.bi-0-circle:before{}";

        Assert.Equal(["bi-0-circle", "bi-alarm", "bi-zoom-in"], IconCatalog.Parse(css));
    }
}

// F2/B2.7 · Entrega 2 sin BD: estado de las ofertas, valores de atributos del formulario de elemento y fechas locales → UTC.
public class B2_7_ItemsOffersUnitTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc);

    private static CategoryAttributeDto Attr(string key, string type = "Text", bool multi = false) =>
        new() { Id = key.Length, Key = key, Label = key, DataType = type, IsMultiValue = multi, IsActive = true };

    [Theory]
    [InlineData(false, null, null, OfferStatus.Inactive)]
    [InlineData(false, -1, 1, OfferStatus.Inactive)]      // apagada gana a las fechas
    [InlineData(true, 1, null, OfferStatus.Scheduled)]
    [InlineData(true, null, -1, OfferStatus.Expired)]
    [InlineData(true, null, 0, OfferStatus.Expired)]        // termina justo ahora: ya no
    [InlineData(true, 0, null, OfferStatus.Current)]        // empieza justo ahora: ya sí
    [InlineData(true, -1, 1, OfferStatus.Current)]
    [InlineData(true, null, null, OfferStatus.Current)]
    public void EstadoDeOferta(bool active, int? startsInDays, int? endsInDays, OfferStatus expected)
    {
        DateTime? At(int? days) => days is { } d ? Now.AddDays(d) : null;
        Assert.Equal(expected, OfferStatuses.Of(active, At(startsInDays), At(endsInDays), Now));
    }

    [Fact]
    public void EtiquetasDeEstado_ConcuerdanEnGenero()
    {
        Assert.Equal("Programada", OfferStatuses.Label(OfferStatus.Scheduled));
        Assert.Equal("Programado", OfferStatuses.Label(OfferStatus.Scheduled, feminine: false));
        Assert.Equal("Vencido", OfferStatuses.Label(OfferStatus.Expired, feminine: false));
        Assert.Equal("Vigente", OfferStatuses.Label(OfferStatus.Current, feminine: false));
        Assert.Equal("is-scheduled", OfferStatuses.CssClass(OfferStatus.Scheduled));
    }

    [Fact]
    public void Elemento_ValoresVariosSeparadosPorComas_SinVaciosNiRepetidos()
    {
        var form = new ItemFormModel { Values = new() { ["actors"] = " Ana, Gael ,, Ana ", ["genre"] = "Drama, Comedia" } };

        Assert.Equal(["Ana", "Gael"], form.ValuesOf(Attr("actors", multi: true)));
        Assert.Equal(["Drama, Comedia"], form.ValuesOf(Attr("genre")));        // uno solo: la coma es parte del valor
        Assert.Empty(form.ValuesOf(Attr("year")));
    }

    [Fact]
    public void Elemento_ValidaAnioYNumero()
    {
        var form = new ItemFormModel { Values = new() { ["year"] = "20x1", ["size"] = "1.5", ["pages"] = "doce" } };
        CategoryAttributeDto[] attributes = [Attr("year", "Year"), Attr("size", "Number"), Attr("pages", "Number")];

        var errors = form.ValidateValues(attributes).ToList();

        Assert.Equal(["Form.Values[year]", "Form.Values[pages]"], errors.Select(e => e.Field));
    }

    [Fact]
    public void Elemento_ConsultarPrecio_QuitaElPrecioYSoloEnviaAtributosConValor()
    {
        var form = new ItemFormModel { Name = "  Uno ", Slug = " ", Price = 99, IsPriceOnRequest = true, Values = new() { ["genre"] = "Drama", ["year"] = "" } };

        var input = form.ToInput(7, [Attr("genre"), Attr("year", "Year")]);

        Assert.Equal("Uno", input.Name);
        Assert.Null(input.Slug);
        Assert.Null(input.Price);
        Assert.Equal(["genre"], input.AttributeValues.Select(a => a.Key));
    }

    [Fact]
    public void HoraLocal_AUtc_IncluidaUnaHoraInexistente()
    {
        var regional = new RegionalSettings();
        var local = new DateTime(2026, 12, 16, 12, 0, 0);

        Assert.Equal(local - regional.Zone.GetUtcOffset(local), regional.ToUtc(local));
        Assert.Equal(DateTimeKind.Utc, regional.ToUtc(local).Kind);
        if (regional.Zone.GetAdjustmentRules().Length == 0) return;                  // sin horario de verano no hay horas inexistentes
        var gap = Enumerable.Range(0, 24 * 366).Select(h => new DateTime(2000, 1, 1).AddHours(h)).FirstOrDefault(regional.Zone.IsInvalidTime);
        if (gap != default) _ = regional.ToUtc(gap);                                // no lanza
    }

    [Fact]
    public void Promocion_ElementosSoloSiSonElegidosYFechasAUtc()
    {
        var form = new PromotionFormModel { Name = "Semana", DiscountValue = 20, Scope = "Category", ItemIds = [1, 2], StartsAt = new DateTime(2026, 12, 20, 9, 0, 0) };

        var input = form.ToInput(3, d => d.AddHours(6));
        var items = new PromotionFormModel { Name = "x", DiscountValue = 5, Scope = "Items", ItemIds = [4, 4, 5] }.ToInput(3, d => d);

        Assert.Empty(input.ItemIds);
        Assert.Equal(new DateTime(2026, 12, 20, 15, 0, 0), input.StartsAt);
        Assert.Null(input.EndsAt);
        Assert.Equal([4, 5], items.ItemIds);
    }

    [Fact]
    public void Paquete_SlugVacioSeGeneraYOrdenSeConserva()
    {
        var input = new BundleFormModel { Name = " Tres ", Slug = "  ", ItemCount = 3, Price = 199 }.ToInput(3, d => d);

        Assert.Equal("Tres", input.Name);
        Assert.Null(input.Slug);
        Assert.Null(input.SortOrder);                                                  // al crear va al final; al editar no se mueve
        Assert.Equal(199m, input.Price);
    }
}
