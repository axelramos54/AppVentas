using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using AppVentas.Web.Data;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.DevChecks;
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
builder.Services.AddDevHub(builder.Configuration);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Permite que las pruebas de integración referencien la aplicación.
public partial class Program;
