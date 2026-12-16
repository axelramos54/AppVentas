using System.Diagnostics;
using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Services;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B2.3 · /servicios arma una tarjeta por categoría activa, en orden, con su conteo y disponibilidad.</summary>
public sealed class ServicesPageCheck(IServicesPageService page, Data.Repositories.ICatalogRepository repository) : IDevCheck
{
    public string Block => "B2.3";
    public string Name => "Página Servicios";
    public string Description => "Arma /servicios: textos presentes; una tarjeta por categoría activa (sin inactivas), en orden por SortOrder y nombre; las que no tienen elementos activos salen como «Próximamente».";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var model = await page.BuildAsync(ct);
        var all = await repository.GetCategoriesAsync(true, ct); // directo a la BD, sin caché
        watch.Stop();

        if (model.CatalogUnavailable || all.IsFailure) return DevCheckResult.Fail("No se pudo leer el catálogo.", watch.Elapsed, all.Detail);

        var expected = all.Value.Where(c => c.IsActive).OrderBy(c => c.SortOrder).ThenBy(c => c.Name, StringComparer.CurrentCulture).Select(c => c.Slug).ToList();
        var actual = model.Categories.Select(c => c.Category.Slug).ToList();
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.Description)) problems.Add("Faltan textos del encabezado.");
        if (!actual.SequenceEqual(expected)) problems.Add($"Orden o conjunto distinto: [{string.Join(", ", actual)}] vs. [{string.Join(", ", expected)}].");
        if (model.Categories.Any(c => c.IsAvailable != (c.Category.ItemCount > 0))) problems.Add("Disponibilidad incoherente con el número de elementos.");

        var soon = model.Categories.Count(c => !c.IsAvailable);
        var summary = string.Join(", ", model.Categories.Select(c => $"{c.Category.Name} ({(c.IsAvailable ? c.CountText : CategoryCardModel.ComingSoonText)})"));
        return problems.Count == 0
            ? DevCheckResult.Ok($"{model.Categories.Count} categorías ({soon} próximamente): {summary}.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas en Servicios.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.3 · Cada categoría activa se resuelve por su slug; una inexistente no (→ 404). Sin HTTP ni escritura.</summary>
public sealed class CategoryRoutesCheck(ICatalogService catalog) : IDevCheck
{
    public string Block => "B2.3";
    public string Name => "Direcciones de categoría";
    public string Description => "Resuelve /servicios/{slug} para cada categoría activa y comprueba que un slug inexistente no se encuentre (404). Confirma que la analítica acepta CategoryClick.";

    public const string MissingSlug = "dev-no-existe-b23";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        foreach (var c in categories.Value)
        {
            var found = await catalog.GetCategoryAsync(c.Slug, ct);
            if (found.IsFailure || found.Value?.Category.Id != c.Id) problems.Add($"{ItemCard.CategoryUrl(c.Slug)} no se resuelve.");
        }
        var missing = await catalog.GetCategoryAsync(MissingSlug, ct);
        if (missing.IsFailure || missing.Value is not null) problems.Add($"{ItemCard.CategoryUrl(MissingSlug)} debería dar 404.");
        if (!AnalyticsController.IsValid(new ClientAnalyticsEvent { Type = "CategoryClick", Category = "peliculas" }))
            problems.Add("/api/analitica no acepta CategoryClick.");
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{categories.Value.Count} direcciones resueltas; slug inexistente → 404; CategoryClick aceptado.", watch.Elapsed,
                string.Join("\n", categories.Value.Select(c => ItemCard.CategoryUrl(c.Slug))))
            : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
    }
}
