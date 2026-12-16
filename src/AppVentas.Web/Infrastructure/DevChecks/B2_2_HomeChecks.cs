using System.Diagnostics;
using AppVentas.Web.Controllers;
using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B2.2 · dbo.SiteSettings tiene todas las claves del Inicio y del aside con valores válidos.</summary>
public sealed class SiteSettingsCheck(Data.Repositories.ISiteSettingsRepository repository) : IDevCheck
{
    public string Block => "B2.2";
    public string Name => "Configuración del sitio";
    public string Description => "Lee dbo.SiteSettings: existen todas las claves del Inicio y del aside, el número de elementos por estante es entero y los pasos del aside son JSON válido.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var rows = await repository.GetAllAsync(ct);
        watch.Stop();
        if (rows.IsFailure) return DevCheckResult.Fail("No se pudo leer dbo.SiteSettings.", watch.Elapsed, rows.Detail);

        var snapshot = new SiteSettingsSnapshot(rows.Value.ToDictionary(r => r.Key, StringComparer.Ordinal));
        var problems = SiteSettingKeys.All.Where(k => !snapshot.All.ContainsKey(k)).Select(k => $"Falta {k}.").ToList();
        if (snapshot.All.ContainsKey(SiteSettingKeys.ShelfMaxItems) && snapshot.Int(SiteSettingKeys.ShelfMaxItems, -1) < 1)
            problems.Add($"{SiteSettingKeys.ShelfMaxItems} no es un entero positivo.");
        var steps = snapshot.JsonValue<List<AsideStep>>(SiteSettingKeys.AsideSteps);
        if (steps is not { Count: > 0 }) problems.Add($"{SiteSettingKeys.AsideSteps} no tiene pasos válidos.");

        return problems.Count == 0
            ? DevCheckResult.Ok($"{rows.Value.Count} ajustes; {steps!.Count} pasos en el aside.", watch.Elapsed,
                string.Join("\n", rows.Value.Select(r => $"{r.Key} = {r.Value}")))
            : DevCheckResult.Fail($"{problems.Count} problemas de configuración.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.2 · El Inicio arma un estante por categoría con destacados, ordenados y dentro del máximo.</summary>
public sealed class HomeShelvesCheck(IHomePageService home, ICatalogService catalog, ISiteSettingsService settings) : IDevCheck
{
    public string Block => "B2.2";
    public string Name => "Estantes del Inicio";
    public string Description => "Arma el Inicio: textos principales presentes; un estante por categoría con destacados; solo destacados, por más pedidos y sin pasar el máximo configurado.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var model = await home.BuildAsync(ct);
        var categories = await catalog.GetCategoriesAsync(ct);
        var max = (await settings.GetAsync(ct)).Int(SiteSettingKeys.ShelfMaxItems, HomePageService.DefaultShelfItems, 1, HomePageService.MaxShelfItems);
        watch.Stop();

        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.ButtonText)) problems.Add("Faltan textos principales.");
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        foreach (var shelf in model.Shelves)
        {
            if (shelf.Items.Count > max) problems.Add($"{shelf.Category.Name}: {shelf.Items.Count} elementos (máximo {max}).");
            if (!shelf.Items.All(i => i.IsFeatured)) problems.Add($"{shelf.Category.Name}: incluye elementos no destacados.");
            var counts = shelf.Items.Select(i => i.OrderCount).ToList();
            if (!counts.SequenceEqual(counts.OrderByDescending(c => c))) problems.Add($"{shelf.Category.Name}: no está ordenado por pedidos.");
        }

        if (model.Shelves.Count == 0 && categories.Value.Any(c => c.ItemCount > 0))
            return DevCheckResult.Warning("Hay elementos pero ningún destacado: el Inicio no muestra estantes.", watch.Elapsed);

        var summary = string.Join(", ", model.Shelves.Select(s => $"{s.Category.Name} ({s.Items.Count})"));
        return problems.Count == 0
            ? DevCheckResult.Ok($"{model.Shelves.Count} estantes: {summary}.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas en los estantes.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.2 · /servicios/** existe con sus 3 direcciones (provisionales hasta B2.3–B2.5) y el aside lee la configuración.</summary>
public sealed class ServicesRoutesCheck(Microsoft.AspNetCore.Routing.EndpointDataSource endpoints, ISiteSettingsService settings) : IDevCheck
{
    public string Block => "B2.2";
    public string Name => "Direcciones de Servicios";
    public string Description => "Revisa que /servicios, /servicios/{categoria} y /servicios/{categoria}/{elemento} estén registradas (sin llamadas HTTP) y que el aside se arme desde la configuración.";

    public static readonly string[] ExpectedTemplates = ["servicios", "servicios/{categoria}", "servicios/{categoria}/{elemento}"];

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var templates = endpoints.Endpoints
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo == typeof(ServicesController))
            .Select(e => e.RoutePattern.RawText?.Trim('/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var aside = AsideViewModel.From(await settings.GetAsync(ct));
        watch.Stop();

        var missing = ExpectedTemplates.Where(t => !templates.Contains(t)).ToList();
        if (missing.Count > 0) return DevCheckResult.Fail($"Faltan rutas: {string.Join(", ", missing)}.", watch.Elapsed);
        if (aside.Steps.Count == 0) return DevCheckResult.Fail("El aside no tiene pasos.", watch.Elapsed);
        return DevCheckResult.Ok($"3 direcciones de /servicios registradas; aside con {aside.Steps.Count} pasos.", watch.Elapsed,
            string.Join("\n", ExpectedTemplates));
    }
}

/// <summary>B2.2 · /api/analitica solo acepta los clics permitidos con slugs válidos (sin escribir en la BD).</summary>
public sealed class ClientAnalyticsValidationCheck : IDevCheck
{
    public string Block => "B2.2";
    public string Name => "Analítica de clics";
    public string Description => "Valida en memoria las reglas de /api/analitica: acepta clics en tarjeta y «Ver todo» con slugs válidos; rechaza tipos desconocidos, slugs inválidos y datos de más.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        (ClientAnalyticsEvent Event, bool Expected)[] cases =
        [
            (new() { Type = "ShelfItemClick", Category = "peliculas", Item = "sombras-de-ambar" }, true),
            (new() { Type = "ShelfViewAll", Category = "musica" }, true),
            (new() { Type = "ShelfViewAll", Category = "musica", Item = "sobra" }, false),
            (new() { Type = "ShelfItemClick", Category = "peliculas" }, false),
            (new() { Type = "OrderCreated", Category = "peliculas" }, false),
            (new() { Type = "ShelfViewAll", Category = "<script>" }, false),
        ];
        var wrong = cases.Where(c => AnalyticsController.IsValid(c.Event) != c.Expected)
            .Select(c => $"{c.Event.Type}/{c.Event.Category}/{c.Event.Item}: se esperaba {(c.Expected ? "aceptar" : "rechazar")}.")
            .ToList();
        watch.Stop();

        return Task.FromResult(wrong.Count == 0
            ? DevCheckResult.Ok($"{cases.Length} casos correctos; tipos permitidos: {string.Join(", ", AnalyticsController.AllowedTypes.Keys)}.", watch.Elapsed)
            : DevCheckResult.Fail($"{wrong.Count} casos incorrectos.", watch.Elapsed, string.Join("\n", wrong)));
    }
}
