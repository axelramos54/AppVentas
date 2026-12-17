using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AppVentas.Tests.Integration;

// F1/B1.6 · Área /admin: protección, menú según rol, panel provisional y enlaces cruzados con /dev.
[Collection(DatabaseCollection.Name)]
public partial class B1_6_AdminTests(TestDatabaseFixture db)
{
    private readonly TestDatabaseFixture _db = db;

    [Fact]
    public async Task Admin_SinSesion_RedirigeAEntrar()
    {
        await using var factory = new AppFactory();
        var response = await factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }).GetAsync("/admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("http://localhost/cuenta/entrar?returnUrl=%2Fadmin", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Admin_Cliente_Recibe403()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync([Roles.Customer]);

        var response = await client.GetAsync("/admin");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Admin_Administrador_VeMenuSinDesarrolladorYNoEntraADev()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync([Roles.Administrator]);

        var html = await client.GetStringAsync("/admin");

        Assert.Contains("data-av-sidebar", html);
        Assert.Contains("/css/admin.css", html);
        Assert.Contains("data-av-menu-item=\"panel\"", html);
        Assert.DoesNotContain("data-av-menu-item=\"desarrollador\"", html);
        // Tantas tarjetas como módulos aún no disponibles (B2.7 habilitó Catálogo; F3 y F5 irán habilitando más).
        Assert.Equal(AppVentas.Web.Infrastructure.Admin.AdminMenu.Items.Count(i => !i.IsAvailable && i.Group == AppVentas.Web.Infrastructure.Admin.AdminMenuGroup.General), ModuleCardRegex().Matches(html).Count);
        Assert.Contains("Disponible en F5", html);
        Assert.Contains("data-av-admin-user", html);
        Assert.Contains("52******", html); // usuario enmascarado (Razor codifica el «+» como &#x2B;)
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/dev")).StatusCode);
    }

    [Fact]
    public async Task Admin_Desarrollador_VeMenuCompletoYEnlacesCruzados()
    {
        await using var factory = new AppFactory();
        var client = await factory.CreateDevClientAsync();

        var admin = await client.GetStringAsync("/admin");
        var dev = await client.GetStringAsync("/dev");

        Assert.Contains("data-av-menu-item=\"desarrollador\"", admin);
        Assert.Contains("href=\"/dev\"", admin);
        Assert.Contains("aria-current=\"page\"", admin);
        Assert.Contains("data-av-admin-link", dev);
    }

    [Fact]
    public async Task Entrar_ConAdminAccess_LlevaAAdmin()
    {
        await using var factory = new AppFactory();
        await factory.CreateDevClientAsync([Roles.Administrator]);

        var response = await AppFactory.LoginAsync(factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }),
            factory.DevPhone, factory.DevPassword);

        Assert.Equal("/admin", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task ChecksB16_TodosEnOk()
    {
        await using var factory = new AppFactory();
        var report = await (await factory.CreateDevClientAsync()).GetFromJsonAsync<DevCheckReportDto>("/dev/api/checks?bloque=B1.6");

        Assert.NotNull(report);
        Assert.Equal(2, report.Total);
        Assert.All(report.Results, r => Assert.True(r.Status == "Ok", $"{r.Name}: {r.Status} · {r.Message} · {r.Details}"));
    }

    [GeneratedRegex("data-av-module=\"")]
    private static partial Regex ModuleCardRegex();
}
