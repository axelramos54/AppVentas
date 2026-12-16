using System.Diagnostics;
using System.Globalization;
using System.Text;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using SkiaSharp;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B2.1 · Conteo por categoría y los 9 tipos de acción.</summary>
public sealed class CatalogCountsCheck(ICatalogRepository repository) : IDevCheck
{
    public string Block => "B2.1";
    public string Name => "Conteo por categoría";
    public string Description => "Lee las categorías activas con su número de elementos y verifica que existan los 9 tipos de acción.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await repository.GetCategoriesAsync(false, ct);
        var types = await repository.GetActionTypesAsync(ct);
        watch.Stop();
        if (categories.IsFailure || types.IsFailure)
            return DevCheckResult.Fail("No se pudo leer el catálogo.", watch.Elapsed, categories.Detail ?? types.Detail);

        var missingTypes = CatalogCodes.ActionTypes.All.Except(types.Value.Select(t => t.Code)).ToList();
        if (missingTypes.Count > 0)
            return DevCheckResult.Fail($"Faltan tipos de acción: {string.Join(", ", missingTypes)}.", watch.Elapsed);

        var real = categories.Value.Where(c => !c.Slug.StartsWith(CatalogCodes.DevSlugPrefix, StringComparison.Ordinal)).ToList();
        var details = string.Join("\n", real.Select(c => $"{c.Name}: {c.ItemCount}"));
        if (real.Count == 0)
            return DevCheckResult.Warning("No hay categorías: ejecuta 04_datos_demo.sql en local (A-011).", watch.Elapsed);
        return DevCheckResult.Ok($"{real.Count} categorías, {real.Sum(c => c.ItemCount)} elementos; 9 tipos de acción.", watch.Elapsed, details);
    }
}

/// <summary>B2.1 · Páginas 1 y 2 sin repetidos y en orden por nombre.</summary>
public sealed class CatalogPagingCheck(ICatalogService catalog) : IDevCheck
{
    public string Block => "B2.1";
    public string Name => "Paginado por nombre";
    public string Description => "En cada categoría con más de una página: páginas 1 y 2 de 24 sin repetidos, ordenadas por nombre, y el total coincide.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        var checkedCount = 0;
        var comparer = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
        foreach (var category in categories.Value.Where(c => c.ItemCount > ItemQuery.DefaultPageSize))
        {
            var p1 = await catalog.GetItemsAsync(new ItemQuery { CategoryId = category.Id, Page = 1 }, ct);
            var p2 = await catalog.GetItemsAsync(new ItemQuery { CategoryId = category.Id, Page = 2 }, ct);
            if (p1.IsFailure || p2.IsFailure) { problems.Add($"{category.Name}: error al paginar."); continue; }
            checkedCount++;

            var ids = p1.Value.Items.Concat(p2.Value.Items).Select(i => i.Id).ToList();
            if (ids.Count != ids.Distinct().Count()) problems.Add($"{category.Name}: hay elementos repetidos entre páginas.");
            if (p1.Value.Items.Count != ItemQuery.DefaultPageSize) problems.Add($"{category.Name}: la página 1 trae {p1.Value.Items.Count}.");
            if (p1.Value.TotalCount != category.ItemCount) problems.Add($"{category.Name}: total {p1.Value.TotalCount} ≠ {category.ItemCount}.");
            var names = p1.Value.Items.Concat(p2.Value.Items).Select(i => i.Name).ToList();
            for (var i = 1; i < names.Count; i++)
            {
                // El orden lo da la intercalación de SQL Server; aquí solo se detecta un desorden evidente.
                if (comparer.Compare(RemoveAccents(names[i - 1]), RemoveAccents(names[i])) > 0)
                {
                    problems.Add($"{category.Name}: «{names[i - 1]}» aparece antes que «{names[i]}».");
                    break;
                }
            }
        }

        watch.Stop();
        if (checkedCount == 0) return DevCheckResult.Warning("Ninguna categoría tiene más de una página (¿faltan los datos demo?).", watch.Elapsed);
        return problems.Count == 0
            ? DevCheckResult.Ok($"{checkedCount} categorías: páginas 1 y 2 sin repetidos y en orden.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas de paginado.", watch.Elapsed, string.Join("\n", problems));
    }

    public static string RemoveAccents(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        return new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    }
}

/// <summary>B2.1 · Búsqueda sin acentos ni mayúsculas, por nombre y por atributo.</summary>
public sealed class CatalogSearchCheck(ICatalogService catalog, ICatalogRepository repository) : IDevCheck
{
    public string Block => "B2.1";
    public string Name => "Búsqueda";
    public string Description => "Busca el nombre de un elemento en mayúsculas y sin acentos, y el valor de uno de sus atributos: ambos deben encontrarlo.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);
        var category = categories.Value.FirstOrDefault(c => c.ItemCount > 0);
        if (category is null) return DevCheckResult.Warning("No hay elementos para buscar.", watch.Elapsed);

        // Un elemento con acento en el nombre, si hay; si no, el primero.
        var page = await catalog.GetItemsAsync(new ItemQuery { CategoryId = category.Id, PageSize = ItemQuery.MaxPageSize }, ct);
        if (page.IsFailure || page.Value.Items.Count == 0) return DevCheckResult.Fail("No se pudo leer la categoría.", watch.Elapsed);
        var item = page.Value.Items.FirstOrDefault(i => CatalogPagingCheck.RemoveAccents(i.Name) != i.Name) ?? page.Value.Items[0];

        var byName = CatalogPagingCheck.RemoveAccents(item.Name).ToUpperInvariant();
        var nameResult = await catalog.GetItemsAsync(new ItemQuery { CategoryId = category.Id, Search = byName, PageSize = ItemQuery.MaxPageSize }, ct);

        var attributes = await repository.GetItemAttributesAsync(item.Id, ct);
        var value = attributes.IsSuccess ? attributes.Value.FirstOrDefault(a => a.DataType == "Text")?.Value : null;
        var valueResult = value is null ? null
            : await catalog.GetItemsAsync(new ItemQuery { CategoryId = category.Id, Search = value.ToLowerInvariant(), PageSize = ItemQuery.MaxPageSize }, ct);
        var none = await catalog.GetItemsAsync(new ItemQuery { CategoryId = category.Id, Search = "zzz-no-existe-" + Guid.NewGuid().ToString("N")[..6] }, ct);
        watch.Stop();

        var problems = new List<string>();
        if (nameResult.IsFailure || !nameResult.Value.Items.Any(i => i.Id == item.Id)) problems.Add($"«{byName}» no encontró «{item.Name}».");
        if (value is not null && (valueResult!.IsFailure || !valueResult.Value.Items.Any(i => i.Id == item.Id)))
            problems.Add($"El valor «{value}» no encontró «{item.Name}».");
        if (none.IsFailure || none.Value.TotalCount != 0) problems.Add("Una búsqueda sin coincidencias devolvió resultados.");

        return problems.Count == 0
            ? DevCheckResult.Ok($"«{byName}» y «{value?.ToLowerInvariant() ?? "—"}» encuentran «{item.Name}».", watch.Elapsed)
            : DevCheckResult.Fail("La búsqueda no funciona como se espera.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.1 · Cada botón activo de cada categoría filtra u ordena como dice su tipo.</summary>
public sealed class CatalogFiltersCheck(ICatalogService catalog, ICatalogRepository repository) : IDevCheck
{
    public string Block => "B2.1";
    public string Name => "Filtros por tipo de acción";
    public string Description => "Para cada botón activo: Creador/Género/Formato filtran por su atributo (el conteo coincide), Colecciones, Novedades, Populares y Recomiéndame se comportan como su tipo; la configuración es válida.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure) return DevCheckResult.Fail("No se pudieron leer las categorías.", watch.Elapsed, categories.Detail);

        var problems = new List<string>();
        var tested = new SortedSet<string>(StringComparer.Ordinal);
        var count = 0;
        foreach (var summary in categories.Value.Where(c => c.ItemCount > 0))
        {
            var view = await catalog.GetCategoryAsync(summary.Slug, ct);
            if (view.IsFailure || view.Value is null) { problems.Add($"{summary.Name}: no se pudo leer."); continue; }
            foreach (var action in view.Value.Actions)
            {
                count++;
                var where = $"{summary.Name} · {action.Label}";
                var configProblems = ActionConfig.Validate(action.ActionTypeCode, action.Config, view.Value.Attributes);
                if (configProblems.Count > 0) { problems.Add($"{where}: {string.Join(" ", configProblems)}"); continue; }
                ActionConfig.TryParse(action.Config, out var config);
                var problem = await TestAsync(summary, action.ActionTypeCode, config, ct);
                if (problem is not null) problems.Add($"{where}: {problem}");
                else tested.Add(action.ActionTypeCode);
            }
        }

        watch.Stop();
        if (count == 0) return DevCheckResult.Warning("No hay botones activos que probar (¿faltan los datos demo?).", watch.Elapsed);
        return problems.Count == 0
            ? DevCheckResult.Ok($"{count} botones correctos. Tipos probados: {string.Join(", ", tested)}.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} botones fallaron.", watch.Elapsed, string.Join("\n", problems));
    }

    private async Task<string?> TestAsync(CategoryDto category, string type, ActionConfig config, CancellationToken ct)
    {
        var all = new ItemQuery { CategoryId = category.Id, PageSize = ItemQuery.MaxPageSize };
        switch (type)
        {
            case var t when CatalogCodes.ActionTypes.AttributeFilters.Contains(t):
            {
                var values = await repository.GetAttributeValuesAsync(category.Id, config.Attribute!, ct);
                if (values.IsFailure || values.Value.Count == 0) return "el atributo no tiene valores.";
                var value = values.Value[0];
                var page = await catalog.GetItemsAsync(all with { Filters = [new AttributeFilter(config.Attribute!, [value.Value])] }, ct);
                if (page.IsFailure) return page.Message;
                return page.Value.TotalCount == value.ItemCount ? null
                    : $"«{value.Value}» devolvió {page.Value.TotalCount}, se esperaban {value.ItemCount}.";
            }
            case CatalogCodes.ActionTypes.Collections:
            {
                var page = await catalog.GetItemsAsync(all with { OnlyCollections = true }, ct);
                if (page.IsFailure) return page.Message;
                return page.Value.TotalCount > 0 && page.Value.Items.All(i => i.IsCollection) ? null : "no devolvió solo colecciones.";
            }
            case CatalogCodes.ActionTypes.New:
            {
                var page = await catalog.GetItemsAsync(all with { Sort = ItemSort.Newest, SortAttributeKey = config.Attribute }, ct);
                if (page.IsFailure) return page.Message;
                if (config.Attribute is not null) return page.Value.Items.Count > 0 ? null : "sin resultados.";
                var dates = page.Value.Items.Select(i => i.CreatedAt).ToList();
                return dates.SequenceEqual(dates.OrderByDescending(d => d)) ? null : "no está ordenado por fecha de alta.";
            }
            case CatalogCodes.ActionTypes.Popular:
            {
                var page = await catalog.GetItemsAsync(all with { Sort = ItemSort.Popular }, ct);
                if (page.IsFailure) return page.Message;
                var counts = page.Value.Items.Select(i => i.OrderCount).ToList();
                return counts.SequenceEqual(counts.OrderByDescending(c => c)) ? null : "no está ordenado por pedidos.";
            }
            case CatalogCodes.ActionTypes.Recommend:
            {
                var wanted = config.Count ?? 3;
                var items = await catalog.GetRecommendedAsync(category.Id, wanted, ct);
                if (items.IsFailure) return items.Message;
                return items.Value.Count == Math.Min(wanted, category.ItemCount) ? null : $"devolvió {items.Value.Count} de {wanted}.";
            }
            default:
                return null; // Promotions y Bundle se prueban en B2.6
        }
    }
}

/// <summary>B2.1 · Procesamiento de imágenes en memoria (SkiaSharp): sin disco ni BD.</summary>
public sealed class CatalogImageCheck(ICatalogImageService images) : IDevCheck
{
    public string Block => "B2.1";
    public string Name => "Imágenes (WebP)";
    public string Description => "Genera un PNG de 1600 × 900 en memoria, lo convierte a WebP en 480 y 1200 px, y rechaza un archivo que no es imagen.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var png = SamplePng(1600, 900);
        var processed = images.Process(png);
        var rejected = images.Process(Encoding.UTF8.GetBytes("no soy una imagen"));
        watch.Stop();

        if (processed.IsFailure) return Task.FromResult(DevCheckResult.Fail("No se pudo procesar el PNG.", watch.Elapsed, processed.Message));
        var problems = new List<string>();
        foreach (var v in processed.Value.Variants)
        {
            if (CatalogImageService.DetectFormat(v.Bytes) != "WebP") problems.Add($"La variante {v.TargetWidth} no es WebP.");
            if (v.Width != Math.Min(v.TargetWidth, 1600)) problems.Add($"La variante {v.TargetWidth} mide {v.Width} px.");
        }
        if (rejected.IsSuccess) problems.Add("Aceptó un archivo que no es imagen.");

        var detail = string.Join(", ", processed.Value.Variants.Select(v => $"{v.Width}×{v.Height} = {v.Bytes.Length / 1024.0:0.#} KB"));
        return Task.FromResult(problems.Count == 0
            ? DevCheckResult.Ok($"PNG 1600×900 → WebP {detail}; rechaza texto.", watch.Elapsed)
            : DevCheckResult.Fail("El procesamiento no es el esperado.", watch.Elapsed, string.Join("\n", problems)));
    }

    /// <summary>PNG con degradado frío (sirve también a las pruebas).</summary>
    public static byte[] SamplePng(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
        {
            paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(width, height),
                [new SKColor(0x5B, 0x8D, 0xB8), new SKColor(0xE8, 0xEE, 0xF3)], SKShaderTileMode.Clamp);
            canvas.DrawRect(0, 0, width, height, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

/// <summary>B2.1 · Escritura: crea una categoría dev- con atributo, botón, elemento e imagen; valida reglas y la borra.</summary>
public sealed class CatalogWriteCheck(ICatalogService catalog, ICatalogRepository repository, ICatalogImageService images, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B2.1";
    public string Name => "Guardar en el catálogo";
    public string Description => "Con una categoría temporal dev-: guarda atributo, botón y elemento con atributos e imagen; rechaza slug repetido, precio faltante y configuración inválida; después la borra con sus archivos.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, 999, "M", false), null, ct);
        if (category.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, category.Message);

        string? imagePath = null;
        try
        {
            var problems = new List<string>();
            var attr = await catalog.SaveAttributeAsync(new CategoryAttributeInput(null, category.Value, "creator", "Autor", "Text", true, true, 1, true), null, ct);
            if (attr.IsFailure) return Fail("atributo", attr);

            var badAction = await catalog.SaveActionAsync(new CategoryActionInput(null, category.Value, CatalogCodes.ActionTypes.Creator, null, null, true, 1, "{\"attribute\":\"nope\"}"), null, ct);
            if (badAction.IsSuccess) problems.Add("Aceptó un botón con un atributo inexistente.");
            var action = await catalog.SaveActionAsync(new CategoryActionInput(null, category.Value, CatalogCodes.ActionTypes.Creator, null, null, true, 1, "{\"attribute\":\"creator\"}"), null, ct);
            if (action.IsFailure) return Fail("botón", action);

            var input = new ItemInput(null, category.Value, "Elemento de Prueba Ñandú", null, "Corto", null, 99.5m, false, "Key", false, true, true,
                [new AttributeFilter("creator", ["Persona Uno", "Persona Dos"])]);
            var item = await catalog.SaveItemAsync(input, null, ct);
            if (item.IsFailure) return Fail("elemento", item);

            var duplicate = await catalog.SaveItemAsync(input, null, ct);
            if (duplicate.Code != BusinessErrorCode.Conflict) problems.Add($"Slug repetido: se esperaba conflicto y fue {duplicate.Code}.");
            var noPrice = await catalog.SaveItemAsync(input with { Slug = "otro", Price = null }, null, ct);
            if (noPrice.IsSuccess) problems.Add("Aceptó un elemento sin precio ni «Consultar precio».");
            var onRequest = await catalog.SaveItemAsync(input with { Slug = "consultar", Price = null, IsPriceOnRequest = true }, null, ct);
            if (onRequest.IsFailure) problems.Add($"«Consultar precio» falló: {onRequest.Message}");

            using (var png = new MemoryStream(CatalogImageCheck.SamplePng(800, 600)))
            {
                var image = await catalog.SetItemImageAsync(item.Value, png, null, ct);
                if (image.IsFailure) problems.Add($"Imagen: {image.Message}");
                else
                {
                    imagePath = image.Value;
                    if (images.PhysicalPath(imagePath, 480) is not { } file || !File.Exists(file)) problems.Add("No se guardó la variante de 480 px.");
                }
            }

            var saved = await repository.GetItemByIdAsync(item.Value, ct);
            var values = await repository.GetItemAttributesAsync(item.Value, ct);
            if (saved.Value?.Slug != "elemento-de-prueba-nandu") problems.Add($"Slug generado: {saved.Value?.Slug}.");
            if (values.Value.Count != 2) problems.Add($"Se guardaron {values.Value.Count} valores de atributo (se esperaban 2).");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok("Guarda, genera el slug, valida reglas, procesa la imagen y limpia.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            images.Delete(imagePath);
            await repository.DeleteDevCategoryAsync(category.Value, CancellationToken.None);
        }

        DevCheckResult Fail(string what, Result r) => DevCheckResult.Fail($"No se pudo guardar el {what}.", watch.Elapsed, r.Message + " " + r.Detail);
    }
}
