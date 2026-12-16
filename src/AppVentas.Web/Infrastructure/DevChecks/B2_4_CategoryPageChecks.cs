using System.Diagnostics;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Services;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B2.4 · Páginas 1, 2 y 3 del grid (mismo camino que /api/catalogo/{categoria}/elementos): sin repetidos y en orden por nombre.</summary>
public sealed class CategoryGridPagingCheck(ICatalogService catalog, ICategoryPageService pages) : IDevCheck
{
    public string Block => "B2.4";
    public string Name => "Grid por páginas";
    public string Description => "Pide las páginas 1, 2 y 3 de cada categoría activa (24 por página) y comprueba que no haya repetidos, que vayan por nombre y que la suma coincida con el total; también la recarga de varias páginas de una vez (volver).";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        var lines = new List<string>();
        foreach (var c in categories.Value.Where(c => c.ItemCount > 0))
        {
            var (_, view) = await pages.FindAsync(c.Slug, ct);
            if (view is null) { problems.Add($"{c.Slug}: no se resuelve."); continue; }

            var seen = new List<ItemSummaryDto>();
            var total = 0;
            for (var p = 1; p <= 3; p++)
            {
                var page = await pages.GetPagesAsync(view, CatalogState.Empty, p, 1, ct);
                if (page.IsFailure) { problems.Add($"{c.Slug} p{p}: {page.Message}"); break; }
                if (p == 1) total = page.Value.TotalCount;
                seen.AddRange(page.Value.Items);
            }

            var restored = await pages.GetPagesAsync(view, CatalogState.Empty, 1, 2, ct);
            var names = seen.Select(i => i.Name).ToList();
            if (seen.Select(i => i.Id).Distinct().Count() != seen.Count) problems.Add($"{c.Slug}: hay elementos repetidos entre páginas.");
            if (!names.SequenceEqual(names.OrderBy(n => n, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("es-MX"), true))))
                problems.Add($"{c.Slug}: no está en orden por nombre.");
            if (seen.Count != Math.Min(total, 3 * ItemQuery.DefaultPageSize)) problems.Add($"{c.Slug}: {seen.Count} elementos en 3 páginas, total {total}.");
            if (restored.IsFailure || restored.Value.Items.Count != Math.Min(total, 2 * ItemQuery.DefaultPageSize))
                problems.Add($"{c.Slug}: la recarga de 2 páginas no coincide.");
            lines.Add($"{c.Slug}: total {total}; páginas 1–3 = {seen.Count}");
        }
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{lines.Count} categorías paginadas sin repetidos.", watch.Elapsed, string.Join("\n", lines))
            : DevCheckResult.Fail($"{problems.Count} problemas de paginado.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.4 · La búsqueda encuentra un elemento por su nombre sin acentos ni mayúsculas, y el estado sobrevive a la dirección.</summary>
public sealed class CategorySearchCheck(ICatalogService catalog, ICategoryPageService pages) : IDevCheck
{
    public string Block => "B2.4";
    public string Name => "Búsqueda en la categoría";
    public string Description => "Toma el primer elemento de cada categoría, lo busca en MAYÚSCULAS y sin acentos y comprueba que aparezca; verifica que ?q=… se lea y se vuelva a escribir igual (estado en la dirección).";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        var lines = new List<string>();
        foreach (var c in categories.Value.Where(c => c.ItemCount > 0))
        {
            var (_, view) = await pages.FindAsync(c.Slug, ct);
            var first = await pages.GetPagesAsync(view!, CatalogState.Empty, 1, 1, ct);
            if (first.IsFailure || first.Value.Items.Count == 0) { problems.Add($"{c.Slug}: sin primera página."); continue; }

            var target = first.Value.Items[0];
            var term = CatalogPagingCheck.RemoveAccents(target.Name).ToUpperInvariant();
            var query = new Microsoft.AspNetCore.Http.QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues> { ["q"] = term });
            var state = CatalogState.Parse(query, view!.Actions);
            var found = await pages.GetPagesAsync(view, state, 1, 1, ct);
            if (found.IsFailure || !found.Value.Items.Any(i => i.Id == target.Id)) problems.Add($"{c.Slug}: «{term}» no encontró «{target.Name}».");
            if (state.ToQueryString() != $"q={Uri.EscapeDataString(term)}") problems.Add($"{c.Slug}: la dirección no se reescribe igual.");
            lines.Add($"{c.Slug}: «{term}» → {(found.IsSuccess ? found.Value.TotalCount : 0)} resultados");
        }
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{lines.Count} búsquedas correctas.", watch.Elapsed, string.Join("\n", lines))
            : DevCheckResult.Fail($"{problems.Count} búsquedas fallaron.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.4 · Cada botón activo de cada categoría hace lo que promete (filtro, colección, orden, recomendación).</summary>
public sealed class CategoryActionsBehaviorCheck(ICatalogService catalog, ICategoryPageService pages) : IDevCheck
{
    public string Block => "B2.4";
    public string Name => "Botones de acción";
    public string Description => "Ejecuta cada botón activo de cada categoría: Creador/Género/Formato filtran por su primer valor; Colecciones solo trae colecciones; Más pedidos ordena por pedidos; Estrenos ordena; Recomiéndame devuelve destacados; Promociones solo trae elementos con promoción vigente; Paquete solo sus elegibles con precio (B2.6).";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        var deferred = new List<string>();
        var lines = new List<string>();
        foreach (var c in categories.Value.Where(c => c.ItemCount > 0))
        {
            var (_, view) = await pages.FindAsync(c.Slug, ct);
            foreach (var action in view!.Actions)
            {
                var label = $"{c.Slug} · {action.Label} ({action.ActionTypeCode})";
                if (CategoryPageService.DeferredTypes.Contains(action.ActionTypeCode))
                {
                    deferred.Add(label);
                    continue;
                }

                var problem = await RunActionAsync(view, action, ct);
                if (problem is null) lines.Add($"{label}: Ok"); else problems.Add($"{label}: {problem}");
            }
        }
        watch.Stop();

        var details = string.Join("\n", lines.Concat(problems).Concat(deferred.Select(d => $"{d}: oculto hasta B2.6")));
        if (problems.Count > 0) return DevCheckResult.Fail($"{problems.Count} botones no funcionan.", watch.Elapsed, details);
        if (deferred.Count > 0) return DevCheckResult.Warning($"{lines.Count} botones correctos; {deferred.Count} activos se ocultan hasta B2.6.", watch.Elapsed, details);
        return DevCheckResult.Ok($"{lines.Count} botones correctos.", watch.Elapsed, details);
    }

    private async Task<string?> RunActionAsync(CategoryView view, CategoryActionDto action, CancellationToken ct)
    {
        ActionConfig.TryParse(action.Config, out var config);
        var id = view.Category.Id;
        switch (action.ActionTypeCode)
        {
            case CatalogCodes.ActionTypes.Creator or CatalogCodes.ActionTypes.Genre or CatalogCodes.ActionTypes.Format:
            {
                var values = await catalog.GetFilterValuesAsync(id, config.Attribute!, ct);
                if (values.IsFailure || values.Value.Count == 0) return "sin valores para filtrar.";
                var value = values.Value[0];
                var state = CatalogState.Empty with { Filters = new Dictionary<string, IReadOnlyList<string>> { [config.Attribute!] = [value.Value] } };
                var page = await pages.GetPagesAsync(view, state, 1, 1, ct);
                return page.IsSuccess && page.Value.TotalCount == value.ItemCount ? null : $"«{value.Value}» debía dar {value.ItemCount}.";
            }
            case CatalogCodes.ActionTypes.Collections:
            {
                var page = await pages.GetPagesAsync(view, CatalogState.Empty with { OnlyCollections = true }, 1, 1, ct);
                return page.IsSuccess && page.Value.Items.Count > 0 && page.Value.Items.All(i => i.IsCollection) ? null : "no trae solo colecciones.";
            }
            case CatalogCodes.ActionTypes.Popular:
            {
                var page = await pages.GetPagesAsync(view, CatalogState.Empty with { Sort = ItemSort.Popular }, 1, 1, ct);
                var counts = page.IsSuccess ? page.Value.Items.Select(i => i.OrderCount).ToList() : [];
                return page.IsSuccess && counts.SequenceEqual(counts.OrderByDescending(n => n)) ? null : "no ordena por pedidos.";
            }
            case CatalogCodes.ActionTypes.New:
            {
                var page = await pages.GetPagesAsync(view, CatalogState.Empty with { Sort = ItemSort.Newest }, 1, 1, ct);
                var byName = await pages.GetPagesAsync(view, CatalogState.Empty, 1, 1, ct);
                return page.IsSuccess && byName.IsSuccess && page.Value.TotalCount == byName.Value.TotalCount ? null : "el orden por novedad falla.";
            }
            case CatalogCodes.ActionTypes.Recommend:
            {
                var count = config.Count ?? ToolbarAction.DefaultRecommendCount;
                var items = await catalog.GetRecommendedAsync(id, count, ct);
                return items.IsSuccess && items.Value.Count is > 0 && items.Value.Count <= count && items.Value.All(i => i.IsFeatured)
                    ? null : "no devuelve destacados.";
            }
            case CatalogCodes.ActionTypes.Promotions:
            {
                var offers = await catalog.GetOffersAsync(id, ct);
                if (offers.IsFailure) return "no se pudieron leer las promociones.";
                if (offers.Value.Promotions.Count == 0) return null; // sin promociones vigentes la tarjeta no se muestra
                var page = await pages.GetPagesAsync(view, CatalogState.Empty with { OnlyPromotions = true }, 1, 1, ct);
                return page.IsSuccess && page.Value.Items.Count > 0 && page.Value.Items.All(i => i.PromoPrice < i.Price) ? null : "no trae solo elementos en promoción.";
            }
            case CatalogCodes.ActionTypes.Bundle:
            {
                var offers = await catalog.GetOffersAsync(id, ct);
                if (offers.IsFailure) return "no se pudieron leer los paquetes.";
                foreach (var bundle in offers.Value.Bundles)
                {
                    var page = await pages.GetPagesAsync(view, CatalogState.Empty with { Bundle = bundle.Slug }, 1, 1, ct);
                    if (page.IsFailure || page.Value.TotalCount != bundle.EligibleCount || page.Value.Items.Any(i => i.IsPriceOnRequest))
                        return $"«{bundle.Name}» debía mostrar {bundle.EligibleCount} elegibles.";
                }
                return null;
            }
            default:
                return $"tipo desconocido «{action.ActionTypeCode}».";
        }
    }
}
