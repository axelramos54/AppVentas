using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using AppVentas.Web.Data;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Realtime;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Controllers.Api;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// Cultura regional (es-MX): fechas, números y moneda. Ver Regional:* en appsettings.json.
var culture = new CultureInfo(builder.Configuration["Regional:Culture"] ?? "es-MX");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture(culture);
    options.SupportedCultures = [culture];
    options.SupportedUICultures = [culture];
});

builder.Services.AddControllersWithViews();

// Razor escribe acentos y "ñ" tal cual (sin entidades &#xF3;); <, >, & y comillas se siguen codificando.
builder.Services.Configure<WebEncoderOptions>(options =>
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
builder.Services.Configure<RegionalSettings>(builder.Configuration.GetSection(RegionalSettings.SectionName));
builder.Services.AddDataAccess();
builder.Services.AddAppLogging(builder.Configuration);
builder.Services.AddDevHub(builder.Configuration);
builder.Services.AddAppAuth(builder.Configuration, builder.Environment); // B1.5
builder.Services.AddCatalog(builder.Configuration); // B2.1
builder.Services.AddSiteSettings(); // B2.2
builder.Services.AddClientAnalytics(); // B2.2 · /api/analitica
builder.Services.AddSales(builder.Configuration, builder.Environment); // B3.1: pedidos, Data Protection con llaves en almacen/llaves

var app = builder.Build();

// Errores (B1.3): página amigable en todos los entornos (decisión 2A); el detalle se consulta en /dev/errores.
app.UseAppErrorHandling();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// En Development, /dev/api y /hubs/admin no se redirigen a HTTPS: los checks "Endpoint JSON de checks" (B1.2) y "Hub del panel
// protegido" (B3.5) se llaman a sí mismos por HTTP para no depender del certificado de desarrollo (corrección B1.2 y B3.5,
// opción A). El navegador sigue entrando por HTTPS. Fuera de Development, todo se redirige.
app.UseWhen(
    context => !(app.Environment.IsDevelopment()
                 && (context.Request.Path.StartsWithSegments("/dev/api") || context.Request.Path.StartsWithSegments(AdminHub.Path))),
    branch => branch.UseHttpsRedirection());
app.UseRequestLocalization();
app.UseRouting();

app.UseDevGate(); // B1.5: /dev da 404 fuera de Development (antes de pedir sesión)
app.UseAppAuth(); // B1.5: rate limiter, autenticación, cambio de contraseña obligatorio y autorización

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<AdminHub>(AdminHub.Path); // B3.5: avisos del panel (Orders.View)

app.Run();

// Permite que las pruebas de integración referencien la aplicación.
public partial class Program;
