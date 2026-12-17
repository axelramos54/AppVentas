using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.7 · Entrega 2: elementos (lista, filtros, formulario, interruptor), promociones y paquetes.
// Lo que escribe se hace sobre categorías dev- que se borran al final.
public partial class B2_7_CatalogAdminTests
{
    private static async Task<List<int>> CreateDevItemsAsync(AppFactory factory, int categoryId, params (string Name, decimal? Price)[] items)
    {
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var ids = new List<int>();
        foreach (var (name, price) in items)
        {
            var saved = await catalog.SaveItemAsync(new ItemInput(null, categoryId, name, null, null, null, price, price is null, "Link", false, false, true, []), null, default);
            Assert.True(saved.IsSuccess, saved.Detail ?? saved.Message);
            ids.Add(saved.Value);
        }
        return ids;
    }

    private static string Version(string html) => Regex.Match(html, "name=\"Form.RowVersion\" value=\"([^\"]+)\"").Groups[1].Value;

    /// <summary>Estado, dirección final, título y errores visibles de una respuesta, para entender una falla intermitente.</summary>
    private static string Diagnose(HttpResponseMessage response, string html)
    {
        var title = Regex.Match(html, "<title>([^<]*)</title>").Groups[1].Value;
        var errors = Regex.Matches(html, "class=\"[^\"]*(?:validation-summary-errors|field-validation-error|text-danger|av-form-error)[^\"]*\"[^>]*>(.*?)</", RegexOptions.Singleline)
            .Select(m => Regex.Replace(m.Groups[1].Value, "<[^>]+>", " ").Trim()).Where(t => t.Length > 0);
        var toast = Regex.Match(html, "data-av-initial-toast=\"([^\"]*)\"").Groups[1].Value;
        return $"Sin aviso de conflicto. {(int)response.StatusCode} {response.RequestMessage?.RequestUri?.PathAndQuery} · «{title}» · toast «{toast}» · errores: {string.Join(" | ", errors)}";
    }

    [Fact]
    public async Task Elementos_ListaConBusquedaFiltrosYPaginas()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var first = await client.GetStringAsync("/admin/catalogo/1/elementos");
        var beyond = await client.GetStringAsync("/admin/catalogo/1/elementos?pagina=99");
        var search = await client.GetStringAsync("/admin/catalogo/1/elementos?q=AMBAR");
        var onRequest = await client.GetStringAsync("/admin/catalogo/1/elementos?filtro=consultar");

        Assert.Equal(25, Regex.Matches(first, "data-av-row=\"").Count);
        Assert.Contains("aria-current=\"page\"", beyond);                                  // página fuera de rango → la última
        Assert.InRange(Regex.Matches(beyond, "data-av-row=\"").Count, 1, 25);
        Assert.Contains("data-av-row=\"ecos-de-ambar\"", search);                          // sin acentos ni mayúsculas
        Assert.DoesNotContain("data-av-row=\"ecos-de-cristal\"", search);
        Assert.Contains("data-av-row=\"", onRequest);
        Assert.DoesNotContain("data-av-row=\"ecos-de-ambar\"", onRequest);           // tiene precio fijo
    }

    [Fact]
    public async Task Elemento_CrearEditarConflictoYAtributos()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
                Assert.True((await catalog.SaveAttributeAsync(new CategoryAttributeInput(null, id, "cast", "Reparto", "Text", true, true, null, true), null, default)).IsSuccess);
                Assert.True((await catalog.SaveAttributeAsync(new CategoryAttributeInput(null, id, "year", "Año", "Year", false, false, null, true), null, default)).IsSuccess);
            }
            var page = await client.GetStringAsync($"/admin/catalogo/{id}/elementos/nuevo");

            var badYear = await client.PostAsync($"/admin/catalogo/{id}/elementos/nuevo",
                Form(page, ("Form.Name", "Ñu uno"), ("Form.Price", "120"), ("Form.DeliveryType", "Key"), ("Form.IsActive", "true"), ("Form.Values[year]", "20x")));
            var noPrice = await client.PostAsync($"/admin/catalogo/{id}/elementos/nuevo",
                Form(page, ("Form.Name", "Ñu uno"), ("Form.DeliveryType", "Key"), ("Form.IsActive", "true")));
            var created = await client.PostAsync($"/admin/catalogo/{id}/elementos/nuevo",
                Form(page, ("Form.Name", "Ñu uno"), ("Form.Price", "120"), ("Form.DeliveryType", "Key"), ("Form.IsActive", "true"),
                    ("Form.Values[cast]", "Ana, Gael, Ana"), ("Form.Values[year]", "2024")));

            Assert.Contains("Escribe un año de cuatro dígitos.", await badYear.Content.ReadAsStringAsync());
            Assert.Contains("precio", (await noPrice.Content.ReadAsStringAsync()).ToLowerInvariant());
            Assert.Equal($"/admin/catalogo/{id}/elementos", created.RequestMessage!.RequestUri!.AbsolutePath);
            var list = await created.Content.ReadAsStringAsync();
            var itemId = int.Parse(Regex.Match(list, "id=\"elemento-(\\d+)\"").Groups[1].Value);

            var edit = await client.GetStringAsync($"/admin/catalogo/{id}/elementos/{itemId}");
            Assert.Contains("value=\"Ana, Gael\"", edit);                                   // varios valores, sin repetidos
            Assert.Contains("value=\"2024\"", edit);
            (string, string)[] Fields(string name) =>
                [("Form.Name", name), ("Form.Price", "130"), ("Form.DeliveryType", "Key"), ("Form.IsActive", "true"), ("Form.RowVersion", Version(edit))];
            var one = await client.PostAsync($"/admin/catalogo/{id}/elementos/{itemId}", Form(edit, Fields("Ñu dos")));
            var two = await client.PostAsync($"/admin/catalogo/{id}/elementos/{itemId}", Form(edit, Fields("Ñu tres")));
            var twoHtml = await two.Content.ReadAsStringAsync();

            Assert.Contains("q=", one.RequestMessage!.RequestUri!.Query);
            Assert.Contains("Otra persona guardó cambios en este elemento", twoHtml);
            Assert.Contains("value=\"Ñu tres\"", twoHtml);                                  // conserva lo que escribió
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/admin/catalogo/1/elementos/{itemId}")).StatusCode); // de otra categoría
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Elemento_InterruptorSinRecargar()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            var item = (await CreateDevItemsAsync(factory, id, ("Uno", 50m)))[0];
            var list = await client.GetStringAsync($"/admin/catalogo/{id}/elementos");
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/admin/catalogo/{id}/elementos/{item}/activo") { Content = Form(list, ("activo", "false")) };
            request.Headers.Accept.ParseAdd("application/json");

            var toggled = await client.SendAsync(request);
            var json = await toggled.Content.ReadFromJsonAsync<JsonElement>();
            var inactive = await client.GetStringAsync($"/admin/catalogo/{id}/elementos?estado=inactivos");
            var active = await client.GetStringAsync($"/admin/catalogo/{id}/elementos?estado=activos");

            Assert.Equal(HttpStatusCode.OK, toggled.StatusCode);
            Assert.Contains("desactivado", json.GetProperty("message").GetString());
            Assert.Contains($"id=\"elemento-{item}\"", inactive);
            Assert.DoesNotContain($"id=\"elemento-{item}\"", active);
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Promocion_CrearProgramadaYValidaciones()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            var items = await CreateDevItemsAsync(factory, id, ("Uno", 100m), ("Dos", 200m));
            var page = await client.GetStringAsync($"/admin/catalogo/{id}/ofertas/promociones/nueva");
            var tomorrow = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-ddTHH:mm");

            var hundred = await client.PostAsync($"/admin/catalogo/{id}/ofertas/promociones/nueva",
                Form(page, ("Form.Name", "Toda"), ("Form.DiscountType", "Percent"), ("Form.DiscountValue", "100"), ("Form.Scope", "Category"), ("Form.IsActive", "true")));
            var noItems = await client.PostAsync($"/admin/catalogo/{id}/ofertas/promociones/nueva",
                Form(page, ("Form.Name", "Sin"), ("Form.DiscountType", "Percent"), ("Form.DiscountValue", "10"), ("Form.Scope", "Items"), ("Form.IsActive", "true")));
            var created = await client.PostAsync($"/admin/catalogo/{id}/ofertas/promociones/nueva",
                Form(page, ("Form.Name", "Mañana"), ("Form.DiscountType", "Percent"), ("Form.DiscountValue", "15"), ("Form.Scope", "Items"),
                    ("Form.ItemIds", items[1].ToString()), ("Form.StartsAt", tomorrow), ("Form.IsActive", "true"), ("Form.IsActive", "false")));
            var offers = await created.Content.ReadAsStringAsync();
            var promoId = int.Parse(Regex.Match(offers, "id=\"promocion-(\\d+)\"").Groups[1].Value);
            var edit = await client.GetStringAsync($"/admin/catalogo/{id}/ofertas/promociones/{promoId}");

            Assert.Contains("Un porcentaje debe ser menor que 100.", await hundred.Content.ReadAsStringAsync());
            Assert.Contains("Form.ItemIds", await noItems.Content.ReadAsStringAsync());
            Assert.Equal($"/admin/catalogo/{id}/ofertas", created.RequestMessage!.RequestUri!.AbsolutePath);
            Assert.Contains("is-scheduled", offers);
            Assert.Contains("Programada", offers);
            Assert.Contains($"value=\"{tomorrow}\"", edit);                                // ida y vuelta en hora local
            Assert.Matches($"value=\"{items[1]}\"[^>]*checked|checked[^>]*value=\"{items[1]}\"", edit);
            Assert.Contains("data-av-offer-items", edit);
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Paquetes_CrearMoverYConflicto()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            await CreateDevItemsAsync(factory, id, ("Uno", 100m), ("Dos", 200m), ("Tres", 300m));
            var page = await client.GetStringAsync($"/admin/catalogo/{id}/ofertas/paquetes/nuevo");
            (string, string)[] Fields(string name, int count = 2) =>
                [("Form.Name", name), ("Form.ItemCount", count.ToString()), ("Form.Price", "299"), ("Form.Scope", "Category"), ("Form.IsActive", "true")];

            var a = await client.PostAsync($"/admin/catalogo/{id}/ofertas/paquetes/nuevo", Form(page, Fields("Dos por 299")));
            var b = await client.PostAsync($"/admin/catalogo/{id}/ofertas/paquetes/nuevo", Form(page, Fields("Tres por 299", 3)));
            var offers = await b.Content.ReadAsStringAsync();
            var ids = Regex.Matches(offers, "id=\"paquete-(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            Assert.Equal(2, ids.Count);
            Assert.True(a.IsSuccessStatusCode);

            var moved = await client.PostAsync($"/admin/catalogo/{id}/ofertas/paquetes/{ids[1]}/mover", Form(offers, ("direccion", "-1")));
            var after = Regex.Matches(await moved.Content.ReadAsStringAsync(), "id=\"paquete-(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value)).ToList();
            Assert.Equal([ids[1], ids[0]], after);

            var edit = await client.GetStringAsync($"/admin/catalogo/{id}/ofertas/paquetes/{ids[0]}");
            Assert.Contains("value=\"dos-por-299\"", edit);
            var fields = Fields("Dos por 250").Append(("Form.RowVersion", Version(edit))).Append(("Form.Slug", "dos-por-299")).ToArray();
            var one = await client.PostAsync($"/admin/catalogo/{id}/ofertas/paquetes/{ids[0]}", Form(edit, fields));
            var two = await client.PostAsync($"/admin/catalogo/{id}/ofertas/paquetes/{ids[0]}", Form(edit, fields));
            var order = Regex.Matches(await one.Content.ReadAsStringAsync(), "id=\"paquete-(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value)).ToList();

            Assert.Equal([ids[1], ids[0]], order);                                         // editar no cambia el orden
            // Diagnóstico (2026-12-16): falló una vez sin poder reproducirse; si vuelve a pasar, el mensaje dice qué página llegó.
            var twoHtml = await two.Content.ReadAsStringAsync();
            Assert.True(twoHtml.Contains("Otra persona guardó cambios en este paquete", StringComparison.Ordinal), Diagnose(two, twoHtml));
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task ElementosYOfertas_SoloLecturaNoGuarda()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Catalog.View);

        var items = await client.GetStringAsync("/admin/catalogo/1/elementos");
        var offers = await client.GetStringAsync("/admin/catalogo/1/ofertas");
        var post = await client.PostAsync("/admin/catalogo/1/elementos/2/activo", Form(items, ("activo", "false")));
        var promo = await client.PostAsync("/admin/catalogo/1/ofertas/promociones/nueva", Form(offers, ("Form.Name", "x")));

        Assert.DoesNotContain("/elementos/nuevo", items);
        Assert.DoesNotContain("/promociones/nueva", offers);
        Assert.DoesNotContain("/paquetes/nuevo", offers);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, promo.StatusCode);
    }
}
