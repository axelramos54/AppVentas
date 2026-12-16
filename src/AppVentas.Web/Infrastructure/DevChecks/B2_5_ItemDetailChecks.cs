using System.Diagnostics;
using AppVentas.Web.Controllers;
using AppVentas.Web.Controllers.Api;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Services;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B2.5 · Las direcciones del detalle existen: entrada directa y fragmento de la hoja (por metadatos, sin HTTP).</summary>
public sealed class ItemDetailRoutesCheck(EndpointDataSource endpoints) : IDevCheck
{
    public string Block => "B2.5";
    public string Name => "Direcciones del detalle";
    public string Description => "Revisa que estén registradas /servicios/{categoria}/{elemento} (categoría con la hoja abierta) y /api/catalogo/{categoria}/detalle/{elemento} (contenido de la hoja).";

    private static readonly (Type Controller, string Template)[] Expected =
    [
        (typeof(ServicesController), "servicios/{categoria}/{elemento}"),
        (typeof(CatalogApiController), "api/catalogo/{categoria}/detalle/{elemento}"),
    ];

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var routes = endpoints.Endpoints.OfType<RouteEndpoint>()
            .Select(e => (e.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.AsType(), e.RoutePattern.RawText?.Trim('/')))
            .ToHashSet();
        var missing = Expected.Where(x => !routes.Contains((x.Controller, x.Template))).Select(x => x.Template).ToList();
        watch.Stop();

        return Task.FromResult(missing.Count == 0
            ? DevCheckResult.Ok("2 direcciones del detalle registradas.", watch.Elapsed, string.Join("\n", Expected.Select(x => x.Template)))
            : DevCheckResult.Fail($"Faltan: {string.Join(", ", missing)}.", watch.Elapsed));
    }
}

/// <summary>B2.5 · El detalle de un elemento de cada categoría trae los mismos datos que su tarjeta, atributos y enlaces válidos.</summary>
public sealed class ItemDetailDataCheck(ICatalogService catalog, ICategoryPageService pages) : IDevCheck
{
    public string Block => "B2.5";
    public string Name => "Datos del detalle";
    public string Description => "Abre el primer elemento de cada categoría: nombre, precio y entrega iguales a su tarjeta; atributos presentes; los enlaces que filtran y «Más de…» (máximo 2) usan claves de botones activos.";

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
            if (first.IsFailure || first.Value.Items.Count == 0) { problems.Add($"{c.Slug}: sin elementos."); continue; }

            var card = first.Value.Items[0];
            var (lookup, detail) = await pages.GetDetailAsync(view!, card.Slug, ct);
            if (lookup != CategoryLookup.Found || detail is null) { problems.Add($"{c.Slug}/{card.Slug}: no se abre."); continue; }

            var keys = CatalogState.FilterKeys(view!.Actions).ToHashSet(StringComparer.Ordinal);
            if (detail.Item.Name != card.Name || detail.Item.Price != card.Price || detail.Item.DeliveryType != card.DeliveryType)
                problems.Add($"{c.Slug}/{card.Slug}: los datos no coinciden con la tarjeta.");
            if (view.Attributes.Count > 0 && detail.Attributes.Count == 0) problems.Add($"{c.Slug}/{card.Slug}: sin atributos.");
            if (detail.Attributes.Any(a => a.FilterKey is { } k && !keys.Contains(k))) problems.Add($"{c.Slug}/{card.Slug}: un atributo filtra sin botón activo.");
            if (detail.CreatorLinks.Count > CategoryPageService.MaxCreatorLinks || detail.CreatorLinks.Any(l => !keys.Contains(l.Key)))
                problems.Add($"{c.Slug}/{card.Slug}: «Más de…» no es válido.");
            if (detail.Url != ItemCard.DetailUrl(c.Slug, card.Slug)) problems.Add($"{c.Slug}/{card.Slug}: dirección distinta.");

            lines.Add($"{detail.Url}: {detail.PriceText}; {detail.Delivery.Text}; {detail.Attributes.Count} atributos; {detail.CreatorLinks.Count} «Más de…»");
        }
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{lines.Count} detalles correctos.", watch.Elapsed, string.Join("\n", lines))
            : DevCheckResult.Fail($"{problems.Count} problemas en el detalle.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.5 · Un elemento inexistente o de otra categoría no se abre (la dirección responde con el 404 amable del sitio).</summary>
public sealed class ItemDetailNotFoundCheck(ICatalogService catalog, ICategoryPageService pages) : IDevCheck
{
    public string Block => "B2.5";
    public string Name => "Detalle inexistente";
    public string Description => "Pide un elemento que no existe y un elemento real bajo otra categoría: ninguno debe abrirse (404 amable, no error).";

    public const string MissingSlug = "dev-no-existe-b25";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);
        var withItems = categories.Value.Where(c => c.ItemCount > 0).ToList();
        if (withItems.Count == 0) return DevCheckResult.Warning("No hay elementos para probar.", watch.Elapsed);

        var problems = new List<string>();
        var (_, first) = await pages.FindAsync(withItems[0].Slug, ct);
        var missing = await pages.GetDetailAsync(first!, MissingSlug, ct);
        if (missing.Lookup != CategoryLookup.Found || missing.Model is not null) problems.Add("Un elemento inexistente se abrió o dio error.");

        if (withItems.Count > 1)
        {
            var (_, second) = await pages.FindAsync(withItems[1].Slug, ct);
            var other = await pages.GetPagesAsync(second!, CatalogState.Empty, 1, 1, ct);
            if (other.IsSuccess && other.Value.Items.Count > 0)
            {
                var crossed = await pages.GetDetailAsync(first!, other.Value.Items[0].Slug, ct);
                if (crossed.Model is not null) problems.Add("Un elemento de otra categoría se abrió.");
            }
        }
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok("Inexistente y de otra categoría → 404.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
    }
}
