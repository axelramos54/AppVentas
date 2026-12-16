using System.Diagnostics;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Services;
using AppVentas.Web.ViewComponents;
using Microsoft.AspNetCore.Http;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Categoría temporal dev- con 4 elementos (A $100, B $59, C $200, D «Consultar precio») para los checks de B2.6.</summary>
internal static class OffersFixture
{
    public static async Task<(int CategoryId, IReadOnlyDictionary<string, int> Items)?> CreateAsync(ICatalogService catalog, ICatalogRepository repository, CancellationToken ct)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check ofertas " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, 999, "M", false), null, ct);
        if (category.IsFailure) return null;

        var items = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (slug, price) in new (string, decimal?)[] { ("a", 100m), ("b", 59m), ("c", 200m), ("d", null) })
        {
            var saved = await catalog.SaveItemAsync(new ItemInput(null, category.Value, "Elemento " + slug, slug, null, null, price, price is null,
                "Key", false, false, true, []), null, ct);
            if (saved.IsFailure)
            {
                await repository.DeleteDevCategoryAsync(category.Value, CancellationToken.None);
                return null;
            }
            items[slug] = saved.Value;
        }
        return (category.Value, items);
    }
}

/// <summary>B2.6 · Precio vigente: porcentaje redondeado a pesos, precio fijo, el más bajo gana, vencidas y futuras no cuentan.</summary>
public sealed class PromotionPriceRulesCheck(ICatalogService catalog, ICatalogRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B2.6";
    public string Name => "Precio con promoción";
    public string Description => "Con una categoría temporal dev-: 15 % en toda la categoría, $80 fijo en dos elementos, una vencida, una futura y una que no rebaja. Revisa el precio de cada elemento (redondeo a pesos y el más bajo gana), el filtro «Promociones» y las reglas al guardar; después la borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;
        if (await OffersFixture.CreateAsync(catalog, repository, ct) is not { } fixture)
            return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed);

        var (categoryId, items) = fixture;
        try
        {
            var problems = new List<string>();
            var now = DateTime.UtcNow;
            PromotionInput Promo(string name, string type, decimal value, string scope, params string[] slugs) =>
                new(null, categoryId, name, null, type, value, scope, null, null, true, slugs.Select(s => items[s]).ToList());

            foreach (var input in new[]
            {
                Promo("Quince", "Percent", 15, "Category"),
                Promo("Fijo 80", "FixedPrice", 80, "Items", "a", "c"),
                Promo("Vencida", "Percent", 50, "Category") with { StartsAt = now.AddDays(-5), EndsAt = now.AddDays(-1) },
                Promo("Futura", "Percent", 60, "Category") with { StartsAt = now.AddDays(1) },
                Promo("No rebaja", "FixedPrice", 300, "Items", "c"),
            })
            {
                var saved = await catalog.SavePromotionAsync(input, null, ct);
                if (saved.IsFailure) problems.Add($"No se guardó «{input.Name}»: {saved.Message} {saved.Detail}");
            }

            // Reglas al guardar.
            if ((await catalog.SavePromotionAsync(Promo("Cien", "Percent", 100, "Category"), null, ct)).IsSuccess)
                problems.Add("Aceptó un 100 % de descuento.");
            if ((await catalog.SavePromotionAsync(Promo("Sin precio", "Percent", 10, "Items", "d"), null, ct)).IsSuccess)
                problems.Add("Aceptó un elemento «Consultar precio» en una promoción.");

            var prices = await catalog.GetItemPricesAsync(items.Values.ToList(), ct);
            if (prices.IsFailure) return DevCheckResult.Fail("No se pudieron leer los precios.", watch.Elapsed, prices.Detail);
            var expected = new Dictionary<string, decimal?> { ["a"] = 80m, ["b"] = 50m, ["c"] = 80m, ["d"] = null };
            var lines = new List<string>();
            foreach (var (slug, id) in items)
            {
                var row = prices.Value.FirstOrDefault(p => p.Id == id);
                lines.Add($"{slug}: normal {row?.Price?.ToString("0.##") ?? "—"} → vigente {row?.CurrentPrice?.ToString("0.##") ?? "—"}");
                if (row is null || row.PromoPrice != expected[slug]) problems.Add($"Elemento {slug}: se esperaba {expected[slug]?.ToString("0.##") ?? "sin promoción"} y fue {row?.PromoPrice?.ToString("0.##") ?? "sin promoción"}.");
            }

            var offers = await catalog.GetOffersAsync(categoryId, ct);
            if (offers.IsFailure || offers.Value.Promotions.Count != 2)
                problems.Add($"Promociones vigentes: se esperaban 2 (quince y fijo) y fueron {(offers.IsSuccess ? offers.Value.Promotions.Count : -1)}.");

            var page = await catalog.GetItemsAsync(new ItemQuery { CategoryId = categoryId, OnlyPromotions = true }, ct);
            if (page.IsFailure || page.Value.TotalCount != 3 || page.Value.Items.Any(i => i.PromoPrice is null))
                problems.Add("El filtro «Promociones» debía traer 3 elementos con promoción.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok("Redondeo, precio fijo, el más bajo gana; vencidas, futuras y las que no rebajan no cuentan.", watch.Elapsed, string.Join("\n", lines))
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems.Concat(lines)));
        }
        finally
        {
            await repository.DeleteDevCategoryAsync(categoryId, CancellationToken.None);
        }
    }
}

/// <summary>B2.6 · Paquetes: elegibles, ahorro máximo y cotización (N exactos, sin repetidos, elegibles, con ahorro).</summary>
public sealed class BundleQuoteCheck(ICatalogService catalog, ICatalogRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B2.6";
    public string Name => "Paquetes y cotización";
    public string Description => "Con una categoría temporal dev-: «2 por $150» en toda la categoría y «2 por $200» en dos elementos. Revisa elegibles (sin «Consultar precio»), ahorro máximo y la cotización: correcta, incompleta, repetida, no elegible y sin ahorro; después la borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;
        if (await OffersFixture.CreateAsync(catalog, repository, ct) is not { } fixture)
            return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed);

        var (categoryId, items) = fixture;
        try
        {
            var problems = new List<string>();
            var all = await catalog.SaveBundleAsync(new BundleInput(null, categoryId, "Dos por 150", "dos-150", null, 2, 150, "Category", null, null, 1, true, []), null, ct);
            var some = await catalog.SaveBundleAsync(new BundleInput(null, categoryId, "Dos por 200", "dos-200", null, 2, 200, "Items", null, null, 2, true, [items["a"], items["b"]]), null, ct);
            var expired = await catalog.SaveBundleAsync(new BundleInput(null, categoryId, "Vencido", "vencido", null, 2, 10, "Category",
                DateTime.UtcNow.AddDays(-3), DateTime.UtcNow.AddDays(-1), 3, true, []), null, ct);
            if (all.IsFailure || some.IsFailure || expired.IsFailure) return DevCheckResult.Fail("No se pudieron guardar los paquetes.", watch.Elapsed, all.Detail ?? some.Detail ?? expired.Detail);

            var duplicate = await catalog.SaveBundleAsync(new BundleInput(null, categoryId, "Otro", "dos-150", null, 2, 99, "Category", null, null, 4, true, []), null, ct);
            if (duplicate.Code != BusinessErrorCode.Conflict) problems.Add($"Slug repetido: se esperaba conflicto y fue {duplicate.Code}.");
            var tooFew = await catalog.SaveBundleAsync(new BundleInput(null, categoryId, "Pocos", "pocos", null, 3, 99, "Items", null, null, 5, true, [items["a"]]), null, ct);
            if (tooFew.IsSuccess) problems.Add("Aceptó un paquete con menos elementos que los que se eligen.");

            var offers = await catalog.GetOffersAsync(categoryId, ct);
            var bundles = offers.IsSuccess ? offers.Value.Bundles : [];
            var first = bundles.FirstOrDefault(b => b.Slug == "dos-150");
            if (bundles.Count != 2) problems.Add($"Paquetes vigentes: se esperaban 2 y fueron {bundles.Count}.");
            if (first is null || first.EligibleCount != 3 || first.MaxSavings != 150)
                problems.Add($"«Dos por 150»: se esperaban 3 elegibles y ahorro máximo $150 (fue {first?.EligibleCount} y {first?.MaxSavings}).");

            var grid = await catalog.GetItemsAsync(new ItemQuery { CategoryId = categoryId, BundleSlug = "dos-200" }, ct);
            if (grid.IsFailure || grid.Value.TotalCount != 2) problems.Add("El modo armado de «Dos por 200» debía mostrar 2 elementos.");

            async Task Expect(string bundle, string[] slugs, bool ok, string what)
            {
                var quote = await catalog.QuoteBundleAsync(categoryId, bundle, slugs, ct);
                if (quote.IsSuccess != ok) problems.Add($"{what}: se esperaba {(ok ? "aceptar" : "rechazar")} ({quote.Detail ?? quote.Message}).");
            }

            await Expect("dos-150", ["a", "b"], true, "Selección correcta");
            await Expect("dos-150", ["a"], false, "Incompleta");
            await Expect("dos-150", ["a", "a"], false, "Repetida");
            await Expect("dos-150", ["a", "d"], false, "Con «Consultar precio»");
            await Expect("dos-200", ["a", "c"], false, "Fuera de la lista");
            await Expect("dos-200", ["a", "b"], false, "Sin ahorro ($159 contra $200)");
            await Expect("vencido", ["a", "b"], false, "Paquete vencido");

            var quote = await catalog.QuoteBundleAsync(categoryId, "dos-150", ["c", "a"], ct);
            if (quote.IsFailure || quote.Value.NormalTotal != 300 || quote.Value.Savings != 150) problems.Add("La cotización de C + A debía sumar $300 y ahorrar $150.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok("Elegibles, ahorro máximo y 7 cotizaciones correctas.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            await repository.DeleteDevCategoryAsync(categoryId, CancellationToken.None);
        }
    }
}

/// <summary>B2.6 · Lo que ve el visitante: tarjetas solo con ofertas vigentes, precios rebajados y la promoción del aside.</summary>
public sealed class OffersDisplayCheck(ICatalogService catalog, ICategoryPageService pages) : IDevCheck
{
    public string Block => "B2.6";
    public string Name => "Ofertas en el sitio";
    public string Description => "En cada categoría: la tarjeta «Promociones» y las de paquetes aparecen solo si su botón está activo y hay ofertas vigentes; el filtro trae solo rebajados; la promoción del aside es de una categoría con el botón activo. Solo lectura.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        var lines = new List<string>();
        var promotionCategories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in categories.Value.Where(c => c.ItemCount > 0))
        {
            var (_, view) = await pages.FindAsync(c.Slug, ct);
            var model = await pages.BuildAsync(view!, new QueryCollection(), ct);
            var offers = await catalog.GetOffersAsync(c.Id, ct);
            if (model.IsFailure || offers.IsFailure) { problems.Add($"{c.Slug}: no se pudo armar la página."); continue; }

            var promoOn = view!.Actions.Any(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Promotions);
            var bundleOn = view.Actions.Any(a => a.ActionTypeCode == CatalogCodes.ActionTypes.Bundle);
            if (promoOn) promotionCategories.Add(c.Slug);
            var m = model.Value;
            if ((m.PromotionsAction is not null) != (promoOn && offers.Value.Promotions.Count > 0)) problems.Add($"{c.Slug}: la tarjeta «Promociones» no corresponde.");
            if ((m.BundleAction is not null) != (bundleOn && offers.Value.Bundles.Count > 0)) problems.Add($"{c.Slug}: las tarjetas de paquete no corresponden.");
            if (m.Toolbar.Any(t => CategoryPageService.FeaturedTypes.Contains(t.Type))) problems.Add($"{c.Slug}: Promociones o Paquete quedaron en la barra.");

            if (m.PromotionsAction is not null)
            {
                var page = await pages.GetPagesAsync(view, CatalogState.Empty with { OnlyPromotions = true }, 1, 1, ct);
                if (page.IsFailure || page.Value.Items.Any(i => i.PromoPrice is null || i.PromoPrice >= i.Price))
                    problems.Add($"{c.Slug}: el filtro trae elementos sin rebaja.");
            }

            lines.Add($"{c.Slug}: {offers.Value.Promotions.Count} promociones ({(promoOn ? "botón activo" : "botón apagado")}), "
                + $"{offers.Value.Bundles.Count} paquetes ({(bundleOn ? "botón activo" : "botón apagado")})");
        }

        var highlighted = await catalog.GetHighlightedPromotionAsync(ct);
        if (highlighted.IsFailure) problems.Add("No se pudo leer la promoción del aside.");
        else if (highlighted.Value is { } promo)
        {
            if (!promotionCategories.Contains(promo.CategorySlug ?? "")) problems.Add($"El aside anuncia «{promo.Name}» de una categoría sin el botón activo.");
            var aside = AsideViewComponent.ToAside(promo);
            lines.Add($"Aside: «{promo.Name}» → {aside?.Url}");
        }
        else lines.Add("Aside: sin promoción vigente (no se muestra la tarjeta).");
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{lines.Count - 1} categorías con sus ofertas correctas.", watch.Elapsed, string.Join("\n", lines))
            : DevCheckResult.Fail($"{problems.Count} problemas con las ofertas.", watch.Elapsed, string.Join("\n", problems.Concat(lines)));
    }
}
