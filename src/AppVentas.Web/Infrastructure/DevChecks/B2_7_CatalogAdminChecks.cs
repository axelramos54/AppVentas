using System.Diagnostics;
using AppVentas.Web.Areas.Admin.Controllers;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Admin;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B2.7 · Leer el catálogo en el admin exige Catalog.View; cada POST, Catalog.Edit y token antiforgery.</summary>
public sealed class CatalogAdminPermissionsCheck(EndpointDataSource endpoints) : IDevCheck
{
    public string Block => "B2.7";
    public string Name => "Permisos del catálogo en el admin";
    public string Description => "Revisa las acciones registradas de /admin/catalogo (categorías, elementos y ofertas): todas piden Catalog.View; las que guardan (POST) piden además Catalog.Edit y validan el token antiforgery.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var view = PermissionPolicy.PolicyName(Permissions.Catalog.View);
        var edit = PermissionPolicy.PolicyName(Permissions.Catalog.Edit);
        var actions = endpoints.Endpoints
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo is { } type && typeof(CatalogAdminControllerBase).IsAssignableFrom(type))
            .ToList();
        if (actions.Count == 0) return Task.FromResult(DevCheckResult.Fail("No hay acciones del catálogo registradas.", watch.Elapsed));

        var problems = new List<string>();
        var posts = 0;
        foreach (var e in actions)
        {
            var policies = e.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).ToHashSet();
            var name = e.DisplayName ?? "?";
            if (!policies.Contains(view)) problems.Add($"{name}: sin Catalog.View.");
            if (e.Metadata.GetMetadata<IAllowAnonymous>() is not null) problems.Add($"{name}: permite anónimos.");

            var isPost = e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods.Contains("POST") == true;
            if (!isPost) continue;
            posts++;
            if (!policies.Contains(edit)) problems.Add($"{name}: guarda sin Catalog.Edit.");
            if (e.Metadata.GetMetadata<ValidateAntiForgeryTokenAttribute>() is null) problems.Add($"{name}: sin validación antiforgery.");
        }
        watch.Stop();

        return Task.FromResult(problems.Count == 0
            ? DevCheckResult.Ok($"{actions.Count} acciones con Catalog.View; {posts} POST con Catalog.Edit y antiforgery.", watch.Elapsed,
                string.Join("\n", actions.Select(e => e.DisplayName)))
            : DevCheckResult.Fail($"{problems.Count} problemas de permisos.", watch.Elapsed, string.Join("\n", problems)));
    }
}

/// <summary>B2.7 · Reglas del admin con una categoría temporal dev-: concurrencia, orden, activar y atributos en uso.</summary>
public sealed class CatalogAdminRulesCheck(ICatalogService catalog, ICatalogRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B2.7";
    public string Name => "Reglas al editar";
    public string Description => "Con una categoría temporal dev-: rechaza guardar con una versión vieja (otro guardó antes), sube y baja atributos y botones, impide cambiar la clave o desactivar un atributo que usa un botón activo, y no activa un botón mal configurado; después la borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var created = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check admin " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", false), null, ct);
        if (created.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, created.Detail ?? created.Message);
        var id = created.Value;

        try
        {
            var problems = new List<string>();

            // 1. Concurrencia (4A): dos guardados con la misma versión → el segundo es un conflicto.
            var first = (await catalog.GetAdminCategoryAsync(id, ct)).Value!.Category;
            var a = await catalog.SaveCategoryAsync(new CategoryInput(id, first.Name, first.Slug, "Uno", null, "M", false, first.RowVer), null, ct);
            var b = await catalog.SaveCategoryAsync(new CategoryInput(id, first.Name, first.Slug, "Dos", null, "L", false, first.RowVer), null, ct);
            if (a.IsFailure) problems.Add($"El primer guardado falló: {a.Detail ?? a.Message}");
            if (b.Code != BusinessErrorCode.Conflict) problems.Add($"Guardar con una versión vieja: se esperaba conflicto y fue {b.Code}.");
            var after = (await catalog.GetAdminCategoryAsync(id, ct)).Value!.Category;
            if (after.Description != "Uno" || after.SortOrder != first.SortOrder) problems.Add("El guardado rechazado cambió datos o el orden.");

            // 2. Atributos y botones: crear al final y mover.
            var genre = await catalog.SaveAttributeAsync(new CategoryAttributeInput(null, id, "genre", "Género", "Text", true, false, null, true), null, ct);
            var year = await catalog.SaveAttributeAsync(new CategoryAttributeInput(null, id, "year", "Año", "Year", false, false, null, true), null, ct);
            var genreButton = await catalog.SaveActionAsync(new CategoryActionInput(null, id, CatalogCodes.ActionTypes.Genre, null, null, true, null, "{\"attribute\":\"genre\"}"), null, ct);
            var popular = await catalog.SaveActionAsync(new CategoryActionInput(null, id, CatalogCodes.ActionTypes.Popular, null, null, true, null, null), null, ct);
            if (genre.IsFailure || year.IsFailure || genreButton.IsFailure || popular.IsFailure)
                return DevCheckResult.Fail("No se pudieron crear atributos o botones.", watch.Elapsed, string.Join(" ", new Result[] { genre, year, genreButton, popular }.Select(r => r.Detail ?? r.Message)));

            var view = (await catalog.GetAdminCategoryAsync(id, ct)).Value!;
            if (!view.Attributes.Select(x => x.Key).SequenceEqual(["genre", "year"])) problems.Add("Los atributos nuevos no quedaron al final, en orden.");
            var moved = await catalog.MoveAsync(CatalogOrderable.Attribute, id, year.Value, -1, null, ct);
            var top = await catalog.MoveAsync(CatalogOrderable.Attribute, id, year.Value, -1, null, ct);
            view = (await catalog.GetAdminCategoryAsync(id, ct)).Value!;
            if (!moved.Value || top.Value || !view.Attributes.Select(x => x.Key).SequenceEqual(["year", "genre"]))
                problems.Add("Subir un atributo no lo dejó primero o lo movió más allá del extremo.");
            await catalog.MoveAsync(CatalogOrderable.Action, id, popular.Value, -1, null, ct);
            view = (await catalog.GetAdminCategoryAsync(id, ct)).Value!;
            if (view.Actions[0].Id != popular.Value) problems.Add("Subir un botón no lo dejó primero.");
            var foreign = await catalog.MoveAsync(CatalogOrderable.Action, id + 1_000_000, popular.Value, 1, null, ct);
            if (foreign.Code != BusinessErrorCode.NotFound) problems.Add("Movió un botón usando otra categoría.");

            // 3. Atributo en uso por un botón activo.
            var deactivate = await catalog.SetActiveAsync(CatalogOrderable.Attribute, id, genre.Value, false, null, ct);
            if (deactivate.IsSuccess) problems.Add("Desactivó un atributo que usa un botón activo.");
            var genreDto = view.Attributes.First(x => x.Id == genre.Value);
            var notFilterable = await catalog.SaveAttributeAsync(new CategoryAttributeInput(genre.Value, id, "genre", "Género", "Text", false, false, null, true, genreDto.RowVer), null, ct);
            if (notFilterable.IsSuccess) problems.Add("Dejó sin filtrar un atributo que usa un botón activo.");
            var rekey = await catalog.SaveAttributeAsync(new CategoryAttributeInput(genre.Value, id, "genero", "Género", "Text", true, false, null, true, genreDto.RowVer), null, ct);
            if (rekey.IsSuccess) problems.Add("Cambió la clave de un atributo.");

            // Con el botón apagado sí se puede; y el botón ya no se puede encender mal configurado.
            var off = await catalog.SetActiveAsync(CatalogOrderable.Action, id, genreButton.Value, false, null, ct);
            var deactivated = await catalog.SetActiveAsync(CatalogOrderable.Attribute, id, genre.Value, false, null, ct);
            var on = await catalog.SetActiveAsync(CatalogOrderable.Action, id, genreButton.Value, true, null, ct);
            if (off.IsFailure || deactivated.IsFailure) problems.Add("Con el botón apagado no se pudo desactivar el atributo.");
            if (on.IsSuccess) problems.Add("Encendió un botón cuyo atributo está desactivado.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok("Concurrencia, orden, atributos en uso y botones mal configurados: correctos.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            await repository.DeleteDevCategoryAsync(id, CancellationToken.None);
        }
    }
}

/// <summary>B2.7 · El selector de íconos tiene todos los Bootstrap Icons, incluidos los de cada tipo de botón.</summary>
public sealed class IconCatalogCheck(IconCatalog icons, ICatalogService catalog) : IDevCheck
{
    public string Block => "B2.7";
    public string Name => "Selector de íconos";
    public string Description => "Lee los nombres del CSS local de Bootstrap Icons: más de 1,500 íconos e incluye el ícono por defecto de cada tipo de botón y el de cada botón guardado. Solo lectura.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var types = await catalog.GetActionTypesAsync(ct);
        if (types.IsFailure) return DevCheckResult.Fail("No se pudieron leer los tipos de botón.", watch.Elapsed, types.Detail);

        var problems = new List<string>();
        if (icons.All.Count < 1500) problems.Add($"Solo se encontraron {icons.All.Count} íconos en {IconCatalog.RelativePath}.");
        problems.AddRange(types.Value.Where(t => !icons.Contains(t.DefaultIcon)).Select(t => $"El ícono de «{t.Name}» ({t.DefaultIcon}) no existe."));

        var categories = await catalog.GetAdminCategoriesAsync(ct);
        var used = 0;
        if (categories.IsSuccess)
        {
            foreach (var c in categories.Value)
            {
                var view = await catalog.GetAdminCategoryAsync(c.Id, ct);
                foreach (var a in view.Value?.Actions ?? [])
                {
                    used++;
                    if (!icons.Contains(a.Icon)) problems.Add($"{c.Slug}: el botón «{a.Label}» usa {a.Icon}, que no existe.");
                }
            }
        }
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{icons.All.Count} íconos; los {types.Value.Count} tipos y {used} botones guardados usan íconos válidos.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} íconos con problemas.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B2.7 · Elementos, promociones y paquetes en el admin, con una categoría temporal dev-.</summary>
public sealed class CatalogOffersAdminRulesCheck(ICatalogService catalog, ICatalogRepository repository, DevWriteGuard guard, TimeProvider clock) : IDevCheck
{
    public string Block => "B2.7";
    public string Name => "Elementos y ofertas al editar";
    public string Description => "Con una categoría temporal dev-: crea elementos, rechaza guardar un elemento, una promoción o un paquete con una versión vieja, filtra la lista del admin, calcula el estado de una promoción programada, mueve paquetes y apaga un elemento; después la borra.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var created = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check ofertas " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", false), null, ct);
        if (created.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, created.Detail ?? created.Message);
        var id = created.Value;

        try
        {
            var problems = new List<string>();
            ItemInput Item(int? itemId, string name, decimal? price, byte[]? version = null) =>
                new(itemId, id, name, null, null, null, price, price is null, "Link", false, false, true, [], version);

            // 1. Elementos: crear tres y un «Consultar precio»; la lista del admin filtra.
            var ids = new List<int>();
            foreach (var (name, price) in new (string, decimal?)[] { ("Alfa", 100m), ("Beta", 150m), ("Gama", 200m), ("Delta", null) })
            {
                var item = await catalog.SaveItemAsync(Item(null, name, price), null, ct);
                if (item.IsFailure) return DevCheckResult.Fail($"No se pudo crear el elemento «{name}».", watch.Elapsed, item.Detail ?? item.Message);
                ids.Add(item.Value);
            }
            var onRequest = await catalog.GetAdminItemsAsync(new AdminItemQuery(id, Filter: "OnRequest"), ct);
            var search = await catalog.GetAdminItemsAsync(new AdminItemQuery(id, Search: "beta"), ct);
            if (onRequest.Value?.Items.Select(i => i.Name).SequenceEqual(["Delta"]) != true) problems.Add("El filtro «Consultar precio» no devolvió solo ese elemento.");
            if (search.Value?.Items.Select(i => i.Name).SequenceEqual(["Beta"]) != true) problems.Add("La búsqueda del admin no encontró el elemento.");

            // 2. Concurrencia en elementos.
            var alfa = (await catalog.GetAdminItemAsync(id, ids[0], ct)).Value!.Item;
            var a1 = await catalog.SaveItemAsync(Item(ids[0], "Alfa uno", 100m, alfa.RowVer), null, ct);
            var a2 = await catalog.SaveItemAsync(Item(ids[0], "Alfa dos", 100m, alfa.RowVer), null, ct);
            if (a1.IsFailure || a2.Code != BusinessErrorCode.Conflict) problems.Add($"Elemento con versión vieja: se esperaba conflicto y fue {a2.Code}.");

            // 3. Promoción programada y concurrencia.
            var now = clock.GetUtcNow().UtcDateTime;
            PromotionInput Promo(int? promoId, string name, byte[]? version = null) =>
                new(promoId, id, name, null, "Percent", 10m, "Items", now.AddDays(1), null, true, [ids[1], ids[2]], null, version);
            var promo = await catalog.SavePromotionAsync(Promo(null, "Mañana"), null, ct);
            if (promo.IsFailure) return DevCheckResult.Fail("No se pudo crear la promoción.", watch.Elapsed, promo.Detail ?? promo.Message);
            var saved = (await catalog.GetAdminPromotionAsync(id, promo.Value, ct)).Value!;
            if (OfferStatuses.Of(saved.IsActive, saved.StartsAt, saved.EndsAt, now) != OfferStatus.Scheduled) problems.Add("Una promoción que empieza mañana no quedó como programada.");
            if (!saved.ItemIds.Order().SequenceEqual([ids[1], ids[2]])) problems.Add("La promoción no guardó sus elementos.");
            var p1 = await catalog.SavePromotionAsync(Promo(promo.Value, "Mañana 1", saved.RowVer), null, ct);
            var p2 = await catalog.SavePromotionAsync(Promo(promo.Value, "Mañana 2", saved.RowVer), null, ct);
            if (p1.IsFailure || p2.Code != BusinessErrorCode.Conflict) problems.Add($"Promoción con versión vieja: se esperaba conflicto y fue {p2.Code}.");

            // 4. Paquetes: se crean al final, se mueven y respetan la versión.
            BundleInput Bundle(int? bundleId, string name, byte[]? version = null) =>
                new(bundleId, id, name, null, null, 2, 199m, "Category", null, null, null, true, [], version);
            var first = await catalog.SaveBundleAsync(Bundle(null, "Primero " + suffix), null, ct);
            var second = await catalog.SaveBundleAsync(Bundle(null, "Segundo " + suffix), null, ct);
            if (first.IsFailure || second.IsFailure) return DevCheckResult.Fail("No se pudieron crear los paquetes.", watch.Elapsed, first.Detail ?? second.Detail);
            var moved = await catalog.MoveAsync(CatalogOrderable.Bundle, id, second.Value, -1, null, ct);
            var bundles = (await catalog.GetAdminBundlesAsync(id, ct)).Value ?? [];
            if (!moved.Value || bundles.Select(b => b.Id).FirstOrDefault() != second.Value) problems.Add("Subir un paquete no lo dejó primero.");
            var b0 = (await catalog.GetAdminBundleAsync(id, first.Value, ct)).Value!;
            var b1 = await catalog.SaveBundleAsync(Bundle(first.Value, "Primero 1 " + suffix, b0.RowVer), null, ct);
            var b2 = await catalog.SaveBundleAsync(Bundle(first.Value, "Primero 2 " + suffix, b0.RowVer), null, ct);
            if (b1.IsFailure || b2.Code != BusinessErrorCode.Conflict) problems.Add($"Paquete con versión vieja: se esperaba conflicto y fue {b2.Code}.");
            var afterEdit = (await catalog.GetAdminBundlesAsync(id, ct)).Value ?? [];
            if (afterEdit.Select(b => b.Id).FirstOrDefault() != second.Value) problems.Add("Editar un paquete le cambió el orden.");

            // 5. Apagar un elemento lo saca de la lista de activos.
            var off = await catalog.SetActiveAsync(CatalogOrderable.Item, id, ids[3], false, null, ct);
            var active = await catalog.GetAdminItemsAsync(new AdminItemQuery(id, Status: "Active"), ct);
            if (off.IsFailure || active.Value?.Items.Any(i => i.Id == ids[3]) != false) problems.Add("Apagar un elemento no lo sacó de los activos.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok("Elementos, filtros, concurrencia, estado de promociones y orden de paquetes: correctos.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            await repository.DeleteDevCategoryAsync(id, CancellationToken.None);
        }
    }
}
