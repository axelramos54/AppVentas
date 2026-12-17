using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

// F2/B2.7 · Administración del catálogo (entrega 1): permisos, lista, formularios con token y versión de fila,
// mover y activar, atributos y botones, íconos, vista previa del grid y checks.
// Lo que escribe se hace sobre categorías dev- que se borran al final.
[Collection(DatabaseCollection.Name)]
public partial class B2_7_CatalogAdminTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    private static FormUrlEncodedContent Form(string html, params (string Key, string Value)[] fields) =>
        new(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value))
            .Append(new("__RequestVerificationToken", AppFactory.AntiforgeryToken(html))));

    private static async Task<int> CreateDevCategoryAsync(AppFactory factory, string gridSize = "M")
    {
        using var scope = factory.Services.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var slug = CatalogCodes.DevSlugPrefix + Guid.NewGuid().ToString("N")[..8];
        var id = await catalog.SaveCategoryAsync(new CategoryInput(null, "Admin " + slug, slug, null, null, gridSize, true), null, default);
        Assert.True(id.IsSuccess, id.Detail ?? id.Message);
        return id.Value;
    }

    private static async Task DeleteAsync(AppFactory factory, int id)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICatalogRepository>().DeleteDevCategoryAsync(id, default);
    }

    [Fact]
    public async Task SinSesion_VaAlInicioDeSesion()
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }).GetAsync("/admin/catalogo");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/cuenta/entrar", response.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task SinCatalogView_403()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateSignedInClient(Permissions.Admin.Access);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/admin/catalogo")).StatusCode);
    }

    [Fact]
    public async Task SoloLectura_VeSinEditarYNoPuedeGuardar()
    {
        await using var factory = new AppFactory();
        var client = factory.CreateSignedInClient(Permissions.Admin.Access, Permissions.Catalog.View);

        var list = await client.GetStringAsync("/admin/catalogo");
        var form = await client.GetStringAsync("/admin/catalogo/1");
        var post = await client.PostAsync("/admin/catalogo/1/activo", Form(form, ("activo", "false")));

        Assert.Contains("data-av-row=\"peliculas\"", list);
        Assert.DoesNotContain("/admin/catalogo/nueva", list);
        Assert.DoesNotContain("data-av-move", list);
        Assert.Contains("Solo lectura", form);
        Assert.Contains("<fieldset disabled=\"disabled\">", form);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
    }

    [Fact]
    public async Task Lista_CategoriasEnOrdenConBusquedaYEstado()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var all = await client.GetStringAsync("/admin/catalogo");
        var search = await client.GetStringAsync("/admin/catalogo?q=MUSICA");
        var inactive = await client.GetStringAsync("/admin/catalogo?estado=inactivas");

        var rows = Regex.Matches(all, "data-av-row=\"([a-z0-9-]+)\"").Select(m => m.Groups[1].Value).Where(s => !s.StartsWith("dev-")).ToList();
        Assert.Equal(["peliculas", "musica", "programas", "aplicaciones"], rows);
        Assert.Matches("data-av-menu-item=\"catalogo\"[^>]*aria-current=\"page\"|aria-current=\"page\"[^>]*data-av-menu-item=\"catalogo\"", all);
        Assert.Contains("data-av-row=\"musica\"", search);                       // sin acentos ni mayúsculas
        Assert.DoesNotContain("data-av-row=\"peliculas\"", search);
        Assert.DoesNotContain("data-av-move", search);                             // con búsqueda no se ordena
        Assert.DoesNotContain("data-av-row=\"peliculas\"", inactive);
    }

    [Fact]
    public async Task Crear_Editar_ConflictoDeVersion()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var slug = CatalogCodes.DevSlugPrefix + Guid.NewGuid().ToString("N")[..8];
        var page = await client.GetStringAsync("/admin/catalogo/nueva");

        var created = await client.PostAsync("/admin/catalogo/nueva",
            Form(page, ("Form.Name", "Prueba Ñandú"), ("Form.Slug", slug), ("Form.GridSize", "L"), ("Form.IsActive", "true")));
        var id = int.Parse(Regex.Match(created.RequestMessage!.RequestUri!.AbsolutePath, @"/admin/catalogo/(\d+)/atributos").Groups[1].Value);
        try
        {
            var edit = await client.GetStringAsync($"/admin/catalogo/{id}");
            var version = Regex.Match(edit, "name=\"Form.RowVersion\" value=\"([^\"]+)\"").Groups[1].Value;
            (string, string)[] Fields(string description) =>
                [("Form.Name", "Prueba Ñandú"), ("Form.Slug", slug), ("Form.Description", description), ("Form.GridSize", "S"), ("Form.IsActive", "true"), ("Form.RowVersion", version)];

            var first = await client.PostAsync($"/admin/catalogo/{id}", Form(edit, Fields("Primera")));
            var second = await client.PostAsync($"/admin/catalogo/{id}", Form(edit, Fields("Segunda")));
            var secondHtml = await second.Content.ReadAsStringAsync();
            var public1 = await client.GetStringAsync($"/servicios/{slug}");

            Assert.Equal($"/admin/catalogo/{id}", first.RequestMessage!.RequestUri!.AbsolutePath);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.Contains("Otra persona guardó cambios en esta categoría", secondHtml);
            Assert.Matches(@">\s*Segunda</textarea>", secondHtml);                        // conserva lo que escribió
            Assert.Contains("Primera", public1);                                         // se ve de inmediato
            Assert.Contains("--av-card-min: var(--av-card-s)", public1);
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Crear_SlugRepetido_ErrorEnElFormulario()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var page = await client.GetStringAsync("/admin/catalogo/nueva");

        var response = await client.PostAsync("/admin/catalogo/nueva", Form(page, ("Form.Name", "Otra"), ("Form.Slug", "peliculas"), ("Form.GridSize", "M")));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Ya existe una categoría con ese slug.", html);
    }

    [Fact]
    public async Task SinToken_400()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var response = await client.PostAsync("/admin/catalogo/1/mover", new FormUrlEncodedContent([new("direccion", "1")]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Atributos_CrearMoverYClaveFija()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            var page = await client.GetStringAsync($"/admin/catalogo/{id}/atributos/nuevo");
            await client.PostAsync($"/admin/catalogo/{id}/atributos/nuevo", Form(page, ("Form.Label", "Género"), ("Form.Key", "genre"), ("Form.DataType", "Text"), ("Form.IsFilterable", "true"), ("Form.IsActive", "true")));
            var saved = await client.PostAsync($"/admin/catalogo/{id}/atributos/nuevo", Form(page, ("Form.Label", "Año"), ("Form.Key", "year"), ("Form.DataType", "Year"), ("Form.IsActive", "true")));
            var list = await saved.Content.ReadAsStringAsync();
            var yearId = Regex.Match(list, "id=\"atributo-(\\d+)\"[^>]*data-av-row=\"year\"").Groups[1].Value;

            var moved = await client.PostAsync($"/admin/catalogo/{id}/atributos/{yearId}/mover", Form(list, ("direccion", "-1")));
            var order = Regex.Matches(await moved.Content.ReadAsStringAsync(), "data-av-row=\"([a-z_]+)\"").Select(m => m.Groups[1].Value);

            var edit = await client.GetStringAsync($"/admin/catalogo/{id}/atributos/{yearId}");
            var version = Regex.Match(edit, "name=\"Form.RowVersion\" value=\"([^\"]+)\"").Groups[1].Value;
            await client.PostAsync($"/admin/catalogo/{id}/atributos/{yearId}",
                Form(edit, ("Form.Label", "Año de estreno"), ("Form.Key", "otra_clave"), ("Form.DataType", "Year"), ("Form.IsActive", "true"), ("Form.RowVersion", version)));

            using var scope = factory.Services.CreateScope();
            var attributes = (await scope.ServiceProvider.GetRequiredService<ICatalogService>().GetAdminCategoryAsync(id, default)).Value!.Attributes;
            Assert.Equal(["year", "genre"], order);
            Assert.Equal(["year", "genre"], attributes.Select(a => a.Key));                // la clave no cambió
            Assert.Equal("Año de estreno", attributes[0].Label);
            Assert.Contains("readonly", edit);
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Botones_AgregarConfigurarYApagarSinRecargar()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            using (var scope = factory.Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<ICatalogService>()
                    .SaveAttributeAsync(new CategoryAttributeInput(null, id, "quality", "Calidad", "Text", true, false, null, true), null, default);
            }

            var types = await client.GetStringAsync($"/admin/catalogo/{id}/botones");
            var form = await client.GetStringAsync($"/admin/catalogo/{id}/botones/nuevo?tipo=Format");
            var badIcon = await client.PostAsync($"/admin/catalogo/{id}/botones/nuevo?tipo=Format",
                Form(form, ("Form.ActionTypeCode", "Format"), ("Form.Icon", "bi-no-existe"), ("Form.Attribute", "quality"), ("Form.IsEnabled", "true")));
            var saved = await client.PostAsync($"/admin/catalogo/{id}/botones/nuevo?tipo=Format",
                Form(form, ("Form.ActionTypeCode", "Format"), ("Form.Label", "Resolución"), ("Form.Icon", "bi-badge-4k"), ("Form.Attribute", "quality"), ("Form.IsEnabled", "true")));
            var list = await saved.Content.ReadAsStringAsync();
            var actionId = Regex.Match(list, "id=\"boton-(\\d+)\"").Groups[1].Value;

            using var request = new HttpRequestMessage(HttpMethod.Post, $"/admin/catalogo/{id}/botones/{actionId}/activo") { Content = Form(list, ("activo", "false")) };
            request.Headers.Accept.ParseAdd("application/json");
            var toggled = await client.SendAsync(request);
            var json = await toggled.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Contains("data-av-add-type=\"Format\"", types);
            Assert.Contains("Elige un ícono de la lista.", await badIcon.Content.ReadAsStringAsync());
            Assert.Contains("<i class=\"bi bi-badge-4k\"></i><span>Resolución</span>", list);
            Assert.Contains("Atributo: Calidad", list);
            Assert.Equal(HttpStatusCode.OK, toggled.StatusCode);
            Assert.Equal("Botón apagado: ya no se ve en el sitio.", json.GetProperty("message").GetString());
            Assert.Contains("aria-checked=\"false\"", await client.GetStringAsync($"/admin/catalogo/{id}/botones"));
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Botones_ActivarMalConfigurado_400ConMotivo()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();
        var id = await CreateDevCategoryAsync(factory);
        try
        {
            int actionId;
            using (var scope = factory.Services.CreateScope())
            {
                var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
                var attribute = await catalog.SaveAttributeAsync(new CategoryAttributeInput(null, id, "genre", "Género", "Text", true, false, null, true), null, default);
                actionId = (await catalog.SaveActionAsync(new CategoryActionInput(null, id, "Genre", null, null, false, null, "{\"attribute\":\"genre\"}"), null, default)).Value;
                await catalog.SetActiveAsync(CatalogOrderable.Attribute, id, attribute.Value, false, null, default);
            }

            var page = await client.GetStringAsync($"/admin/catalogo/{id}/botones");
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/admin/catalogo/{id}/botones/{actionId}/activo") { Content = Form(page, ("activo", "true")) };
            request.Headers.Accept.ParseAdd("application/json");
            var response = await client.SendAsync(request);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Contains("Elige un atributo de la categoría.", page);                  // aviso en la fila
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.StartsWith("Configura el botón «Género» antes de activarlo", json.GetProperty("message").GetString());
        }
        finally
        {
            await DeleteAsync(factory, id);
        }
    }

    [Fact]
    public async Task Botones_FormatoMuestraValoresReales()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var html = await client.GetStringAsync("/admin/catalogo/1/botones/6");

        Assert.Contains("data-design=\"Segmented\"", html);
        Assert.Contains("<span>4K</span>", html);
        Assert.Contains("data-av-icon-open", html);
    }

    [Fact]
    public async Task Iconos_TodosLosDeBootstrap()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var icons = await client.GetFromJsonAsync<string[]>("/admin/catalogo/iconos");

        Assert.NotNull(icons);
        Assert.True(icons.Length > 1500, $"{icons.Length} íconos");
        Assert.Contains("bi-film", icons);
        Assert.All(icons, i => Assert.Matches("^bi-[a-z0-9-]+$", i));
    }

    [Fact]
    public async Task VistaPrevia_TarjetasRealesConElTamanoElegido()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var small = await client.GetStringAsync("/admin/catalogo/2/vista-previa?tam=S");
        var invalid = await client.GetStringAsync("/admin/catalogo/2/vista-previa?tam=XL");

        Assert.Contains("--av-card-min: var(--av-card-s)", small);
        Assert.Equal(8, Regex.Matches(small, "class=\"av-item-cell\"").Count);
        Assert.Contains("/css/site.css", small);
        Assert.Contains("--av-card-min: var(--av-card-m)", invalid);                        // Música es M
    }

    [Fact]
    public async Task CategoriaInexistente_404()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/admin/catalogo/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/admin/catalogo/1/botones/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/admin/catalogo/1/botones/nuevo?tipo=NoExiste")).StatusCode);
    }

    [Fact]
    public async Task ChecksB27_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B2.7");

        Assert.NotNull(report);
        Assert.Equal(4, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }
}
