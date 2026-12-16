using System.Net;
using System.Net.Http.Json;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Models.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.1 · Cada SP del catálogo contra AppVentas_Test (con 04_datos_demo.sql), el servicio y los checks.
[Collection(DatabaseCollection.Name)]
public class B2_1_CatalogTests(TestDatabaseFixture db) : IAsyncLifetime
{
    private readonly TestDatabaseFixture _db = db;
    private readonly AppFactory _factory = new();
    private IServiceScope _scope = null!;

    private ICatalogRepository Repo => _scope.ServiceProvider.GetRequiredService<ICatalogRepository>();
    private ICatalogService Catalog => _scope.ServiceProvider.GetRequiredService<ICatalogService>();

    public Task InitializeAsync()
    {
        _scope = _factory.Services.CreateScope();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _scope.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<int> CategoryIdAsync(string slug) =>
        (await Repo.GetCategoriesAsync(true, CancellationToken.None)).Value.Single(c => c.Slug == slug).Id;

    /// <summary>Crea una categoría dev- desactivada con un atributo filtrable multivalor; la borra el llamador.</summary>
    private async Task<int> CreateDevCategoryAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var id = await Catalog.SaveCategoryAsync(new CategoryInput(null, "Prueba " + suffix, "dev-" + suffix, null, 999, "S", false), null, default);
        Assert.True(id.IsSuccess, id.Message);
        var attr = await Catalog.SaveAttributeAsync(new CategoryAttributeInput(null, id.Value, "creator", "Autor", "Text", true, true, 1, true), null, default);
        Assert.True(attr.IsSuccess, attr.Message);
        return id.Value;
    }

    [Fact]
    public async Task ActionTypes_GetAll_LosNueveEnOrden()
    {
        var types = await Repo.GetActionTypesAsync(default);

        Assert.True(types.IsSuccess);
        Assert.Equal(CatalogCodes.ActionTypes.All, types.Value.Select(t => t.Code));
    }

    [Fact]
    public async Task Categories_GetAll_CuatroDemoCon48Cada()
    {
        var categories = (await Repo.GetCategoriesAsync(false, default)).Value.Where(c => !c.Slug.StartsWith("dev-")).ToList();

        Assert.Equal(["peliculas", "musica", "programas", "aplicaciones"], categories.Select(c => c.Slug));
        Assert.All(categories, c => Assert.Equal(48, c.ItemCount));
    }

    [Fact]
    public async Task Attributes_Y_Actions_PorCategoria()
    {
        var id = await CategoryIdAsync("peliculas");

        var attributes = (await Repo.GetAttributesAsync(id, false, default)).Value;
        var enabled = (await Repo.GetActionsAsync(id, true, default)).Value;
        var all = (await Repo.GetActionsAsync(id, false, default)).Value;

        Assert.Equal(["director", "actors", "genre", "year", "quality"], attributes.Select(a => a.Key));
        Assert.Equal(9, enabled.Count);                       // B2.6: Promociones encendido en la demo; Arma tu paquete apagado (sin paquetes)
        Assert.Equal(10, all.Count);
        Assert.Equal(enabled.OrderBy(a => a.SortOrder).Select(a => a.Id), enabled.Select(a => a.Id));
    }

    [Fact]
    public async Task Items_GetPaged_PaginasSinRepetidosYOrdenadas()
    {
        var id = await CategoryIdAsync("musica");

        var p1 = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Page = 1 }, default)).Value;
        var p2 = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Page = 2 }, default)).Value;
        var p3 = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Page = 3 }, default)).Value;

        Assert.Equal(24, p1.Items.Count);
        Assert.Equal(24, p2.Items.Count);
        Assert.Empty(p3.Items);
        Assert.Equal(48, p1.TotalCount);
        Assert.True(p1.HasMore);
        Assert.False(p2.HasMore);
        Assert.Empty(p1.Items.Select(i => i.Id).Intersect(p2.Items.Select(i => i.Id)));
        Assert.True(string.Compare(p1.Items[^1].Name, p2.Items[0].Name, StringComparison.OrdinalIgnoreCase) <= 0
                    || CatalogPagingCheck.RemoveAccents(p1.Items[^1].Name).CompareTo(CatalogPagingCheck.RemoveAccents(p2.Items[0].Name)) <= 0);
    }

    [Theory]
    [InlineData("ACCION")]        // valor de atributo «Acción», sin acento y en mayúsculas
    [InlineData("ambar")]         // nombre «… de Ámbar»
    public async Task Items_GetPaged_BuscaSinAcentosNiMayusculas(string search)
    {
        var id = await CategoryIdAsync("peliculas");

        var page = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Search = search }, default)).Value;

        Assert.Equal(8, page.TotalCount); // 48 / 6 géneros · 6 sufijos
    }

    [Fact]
    public async Task Items_GetPaged_ComodinesNoSeInterpretan()
    {
        var id = await CategoryIdAsync("peliculas");

        var page = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Search = "%" }, default)).Value;

        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task Items_GetPaged_FiltrosOrDentroYAndEntreClaves()
    {
        var id = await CategoryIdAsync("peliculas");
        var drama = (await Repo.GetAttributeValuesAsync(id, "genre", default)).Value.Single(v => v.Value == "Drama").ItemCount;
        var comedy = (await Repo.GetAttributeValuesAsync(id, "genre", default)).Value.Single(v => v.Value == "Comedia").ItemCount;

        var either = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Filters = [new("genre", ["Drama", "Comedia"])] }, default)).Value;
        var both = (await Catalog.GetItemsAsync(new ItemQuery
        {
            CategoryId = id,
            Filters = [new("genre", ["Drama", "Comedia"]), new("quality", ["4K"])],
            PageSize = 100,
        }, default)).Value;

        Assert.Equal(drama + comedy, either.TotalCount);
        Assert.InRange(both.TotalCount, 1, either.TotalCount - 1);
        foreach (var item in both.Items)
        {
            var values = (await Repo.GetItemAttributesAsync(item.Id, default)).Value;
            Assert.Contains(values, v => v.Key == "quality" && v.Value == "4K");
            Assert.Contains(values, v => v.Key == "genre" && v.Value is "Drama" or "Comedia");
        }
    }

    [Fact]
    public async Task Items_GetPaged_FiltroPorAtributoNoFiltrable_SeRechaza()
    {
        var id = await CategoryIdAsync("peliculas");

        var result = await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, Filters = [new("year", ["2020"])] }, default);

        Assert.Equal(BusinessErrorCode.InvalidData, result.Code);
    }

    [Fact]
    public async Task Items_GetPaged_ColeccionesNovedadesYPopulares()
    {
        var id = await CategoryIdAsync("programas");
        var all = new ItemQuery { CategoryId = id, PageSize = 100 };

        var collections = (await Catalog.GetItemsAsync(all with { OnlyCollections = true }, default)).Value;
        var newest = (await Catalog.GetItemsAsync(all with { Sort = ItemSort.Newest }, default)).Value;
        var byYear = (await Catalog.GetItemsAsync(all with { Sort = ItemSort.Newest, SortAttributeKey = "year" }, default)).Value;
        var popular = (await Catalog.GetItemsAsync(all with { Sort = ItemSort.Popular }, default)).Value;

        Assert.Equal(6, collections.TotalCount); // i % 9 == 0 en 0..47
        Assert.All(collections.Items, i => Assert.True(i.IsCollection));
        Assert.Equal(newest.Items.Select(i => i.CreatedAt).OrderByDescending(d => d), newest.Items.Select(i => i.CreatedAt));
        var firstYear = (await Repo.GetItemAttributesAsync(byYear.Items[0].Id, default)).Value.Single(v => v.Key == "year").Value;
        Assert.Equal("2025", firstYear);
        Assert.Equal(popular.Items.Select(i => i.OrderCount).OrderByDescending(c => c), popular.Items.Select(i => i.OrderCount));
    }

    [Fact]
    public async Task Items_GetRecommended_TraeLaCantidadPedida()
    {
        var id = await CategoryIdAsync("aplicaciones");

        var items = (await Catalog.GetRecommendedAsync(id, 3, default)).Value;

        Assert.Equal(3, items.Count);
        Assert.All(items, i => Assert.True(i.IsFeatured));
    }

    [Fact]
    public async Task Items_GetBySlug_ConAtributosAgrupados_Y_PrecioAConsultar()
    {
        var detail = (await Catalog.GetItemAsync("peliculas", "sombras-de-ambar", default)).Value;
        var onRequest = (await Catalog.GetItemAsync("peliculas", "ecos-del-norte", default)).Value; // i = 7
        var missing = (await Catalog.GetItemAsync("peliculas", "no-existe", default)).Value;

        Assert.NotNull(detail);
        Assert.Equal("Sombras de Ámbar", detail.Item.Name);
        Assert.Equal(2, detail.Attributes.Single(a => a.Key == "actors").Values.Count);
        Assert.NotNull(onRequest);
        Assert.True(onRequest.Item.IsPriceOnRequest);
        Assert.Null(onRequest.Item.Price);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Escritura_CategoriaAtributoBotonElemento_YReglas()
    {
        var categoryId = await CreateDevCategoryAsync();
        try
        {
            var dupCategory = await Catalog.SaveCategoryAsync(new CategoryInput(null, "Otra", "peliculas", null, 0, "M", false), null, default);
            Assert.Equal(BusinessErrorCode.Conflict, dupCategory.Code);

            var dupAttr = await Catalog.SaveAttributeAsync(new CategoryAttributeInput(null, categoryId, "creator", "Otro", "Text", false, false, 2, true), null, default);
            Assert.Equal(BusinessErrorCode.Conflict, dupAttr.Code);

            var action = await Catalog.SaveActionAsync(new CategoryActionInput(null, categoryId, "Creator", null, null, true, 1, "{\"attribute\":\"creator\"}"), null, default);
            Assert.True(action.IsSuccess, action.Message);
            var saved = (await Repo.GetActionsAsync(categoryId, false, default)).Value.Single();
            Assert.Equal(("Creador", "bi-person"), (saved.Label, saved.Icon)); // valores por defecto del tipo

            var input = new ItemInput(null, categoryId, "Prueba Única", null, null, null, 10m, false, "Link", false, false, true,
                [new AttributeFilter("creator", ["Uno", "Dos", "uno"])]);
            var item = await Catalog.SaveItemAsync(input, null, default);
            Assert.True(item.IsSuccess, item.Message);
            Assert.Equal("prueba-unica", (await Repo.GetItemByIdAsync(item.Value, default)).Value!.Slug);
            Assert.Equal(2, (await Repo.GetItemAttributesAsync(item.Value, default)).Value.Count); // «uno» = «Uno»

            // Actualizar reemplaza los valores
            var updated = await Catalog.SaveItemAsync(input with { Id = item.Value, AttributeValues = [new AttributeFilter("creator", ["Tres"])] }, null, default);
            Assert.True(updated.IsSuccess, updated.Message);
            Assert.Equal(["Tres"], (await Repo.GetItemAttributesAsync(item.Value, default)).Value.Select(v => v.Value));

            Assert.Equal(BusinessErrorCode.Conflict, (await Catalog.SaveItemAsync(input, null, default)).Code);
            Assert.Equal(BusinessErrorCode.InvalidData, (await Catalog.SaveItemAsync(input with { Slug = "x1", AttributeValues = [new("nope", ["a"])] }, null, default)).Code);
            Assert.Equal(BusinessErrorCode.InvalidData, (await Catalog.SaveItemAsync(input with { Slug = "x2", Price = null }, null, default)).Code);
            Assert.True((await Catalog.SaveItemAsync(input with { Slug = "x3", Price = null, IsPriceOnRequest = true }, null, default)).IsSuccess);

            // Desactivar: deja de aparecer en el listado
            Assert.True((await Catalog.SetItemActiveAsync(item.Value, false, null, default)).IsSuccess);
            var page = (await Catalog.GetItemsAsync(new ItemQuery { CategoryId = categoryId }, default)).Value;
            Assert.DoesNotContain(page.Items, i => i.Id == item.Value);
        }
        finally
        {
            await Repo.DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [Fact]
    public async Task DeleteDev_NoBorraCategoriasReales()
    {
        var result = await Repo.DeleteDevCategoryAsync(await CategoryIdAsync("peliculas"), default);

        Assert.Equal(BusinessErrorCode.Forbidden, result.Code);
    }

    [Fact]
    public async Task Imagen_SeGuardaSeSirveYSeReemplaza()
    {
        var categoryId = await CreateDevCategoryAsync();
        try
        {
            var item = await Catalog.SaveItemAsync(new ItemInput(null, categoryId, "Con imagen", null, null, null, 1m, false, "Key", false, false, true, []), null, default);
            var images = _scope.ServiceProvider.GetRequiredService<ICatalogImageService>();

            using var first = new MemoryStream(CatalogImageCheck.SamplePng(900, 600));
            var path1 = (await Catalog.SetItemImageAsync(item.Value, first, null, default)).Value;
            using var second = new MemoryStream(CatalogImageCheck.SamplePng(900, 600));
            var path2 = (await Catalog.SetItemImageAsync(item.Value, second, null, default)).Value;

            Assert.NotEqual(path1, path2);
            Assert.False(File.Exists(images.PhysicalPath(path1, 480)));    // la anterior se borró
            Assert.True(File.Exists(images.PhysicalPath(path2, 1200)));
            Assert.Equal(path2, (await Repo.GetItemByIdAsync(item.Value, default)).Value!.ImagePath);

            var client = _factory.CreateClient();
            var response = await client.GetAsync(CatalogImageService.Url(path2, 480));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
            Assert.Contains("immutable", response.Headers.CacheControl!.ToString());
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(CatalogImageService.Url(path1, 480))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/media/catalogo/elementos/..%2F..%2Fappsettings-480.webp")).StatusCode);

            // Un archivo que no es imagen no cambia nada
            using var text = new MemoryStream("hola"u8.ToArray());
            Assert.Equal(BusinessErrorCode.InvalidData, (await Catalog.SetItemImageAsync(item.Value, text, null, default)).Code);
            images.Delete(path2);
        }
        finally
        {
            await Repo.DeleteDevCategoryAsync(categoryId, default);
        }
    }

    [Fact]
    public async Task ChecksB21_TodosEnOk()
    {
        var report = await (await _factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.1");

        Assert.NotNull(report);
        Assert.Equal(6, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }
}
