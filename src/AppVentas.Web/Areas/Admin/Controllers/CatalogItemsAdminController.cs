using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Elementos de una categoría en /admin (F2/B2.7, entrega 2): lista con búsqueda, filtros y paginación con interruptor por fila (6A)
/// y formulario en una página con secciones, autocompletado de atributos e imagen con vista previa (5A).
/// </summary>
[Route("admin/catalogo/{id:int}/elementos")]
public sealed class CatalogItemsAdminController(ICatalogService catalog) : CatalogAdminControllerBase(catalog)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int id, string? q, string? estado, string? filtro, int pagina = 1, CancellationToken ct = default)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        var status = AdminItemListViewModel.Statuses.Any(s => s.Value == estado) ? estado! : "todos";
        var filter = AdminItemListViewModel.FilterCode(filtro) is null ? null : filtro;
        var query = new AdminItemQuery(id, q, AdminItemListViewModel.StatusCode(status), AdminItemListViewModel.FilterCode(filter), Math.Max(1, pagina));
        var page = await Catalog.GetAdminItemsAsync(query, ct);
        if (page.IsFailure) return Problem(page);

        // Página fuera de rango (p. ej., tras desactivar el último de la página): a la última que existe.
        if (page.Value.Items.Count == 0 && page.Value.Page > 1)
        {
            var last = await Catalog.GetAdminItemsAsync(query with { Page = 1 }, ct);
            if (last.IsSuccess && last.Value.TotalCount > 0)
                page = await Catalog.GetAdminItemsAsync(query with { Page = last.Value.PageCount }, ct);
            if (page.IsFailure) return Problem(page);
        }

        Prepare($"Elementos · {view.Value!.Category.Name}");
        return View("~/Areas/Admin/Views/CatalogAdmin/Items.cshtml",
            new AdminItemListViewModel(Header(view.Value, AdminCategoryTabs.Items), page.Value, q?.Trim(), status, filter));
    }

    [HttpGet("nuevo")]
    [HttpGet("{itemId:int}")]
    public async Task<IActionResult> Item(int id, int? itemId, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        AdminItemView? item = null;
        if (itemId is { } iid)
        {
            var found = await Catalog.GetAdminItemAsync(id, iid, ct);
            if (found.IsFailure) return Problem(found);
            if (found.Value is null) return NotFound();
            item = found.Value;
        }

        return await FormAsync(view.Value!, item is null ? new ItemFormModel() : ItemFormModel.From(item), item, ct);
    }

    [HttpPost("nuevo")]
    [HttpPost("{itemId:int}")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Item(int id, int? itemId, [Bind(Prefix = "Form")] ItemFormModel form, IFormFile? image, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        AdminItemView? item = null;
        if (itemId is { } iid)
        {
            var found = await Catalog.GetAdminItemAsync(id, iid, ct);
            if (found.IsFailure) return Problem(found);
            if (found.Value is null) return NotFound();
            item = found.Value;
        }

        form.Id = itemId;
        if (!form.IsPriceOnRequest && form.Price is null)
            ModelState.AddModelError("Form.Price", "Escribe el precio o marca «Consultar precio».");
        foreach (var (field, message) in form.ValidateValues(view.Value!.Attributes))
            ModelState.AddModelError(field, message);

        if (ModelState.IsValid)
        {
            var saved = await Catalog.SaveItemAsync(form.ToInput(id, view.Value.Attributes), UserId, ct);
            if (saved.IsSuccess)
            {
                var list = $"/admin/catalogo/{id}/elementos";
                if (image is { Length: > 0 })
                {
                    await using var stream = image.OpenReadStream();
                    var picture = await Catalog.SetItemImageAsync(saved.Value, stream, UserId, ct);
                    if (picture.IsFailure)
                    {
                        Toast($"Se guardaron los datos, pero no la imagen: {picture.Detail ?? picture.Message}", "bi-exclamation-circle");
                        return Redirect($"{list}/{saved.Value}");
                    }
                }

                Toast(itemId is null ? $"Elemento «{form.Name.Trim()}» creado." : $"Elemento «{form.Name.Trim()}» guardado.");
                return Redirect($"{list}?q={Uri.EscapeDataString(form.Name.Trim())}#elemento-{saved.Value}");
            }

            AddError(saved);
        }

        return await FormAsync(view.Value, form, item, ct);
    }

    [HttpPost("{itemId:int}/activo")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, int itemId, bool activo, string? volver, CancellationToken ct) =>
        Done(await Catalog.SetActiveAsync(CatalogOrderable.Item, id, itemId, activo, UserId, ct),
            activo ? "Elemento activado: ya se ve en el sitio." : "Elemento desactivado: ya no se ve en el sitio.",
            LocalOr(volver, $"/admin/catalogo/{id}/elementos#elemento-{itemId}"));

    private async Task<IActionResult> FormAsync(CategoryView view, ItemFormModel form, AdminItemView? item, CancellationToken ct)
    {
        var suggestions = await Catalog.GetAttributeSuggestionsAsync(view.Category.Id, ct);
        var keys = view.Attributes.ToDictionary(a => a.Id, a => a.Key);
        IReadOnlyDictionary<string, IReadOnlyList<string>> byKey = suggestions.IsSuccess
            ? suggestions.Value.Where(s => keys.ContainsKey(s.AttributeId))
                .GroupBy(s => keys[s.AttributeId])
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(s => s.Value).ToList(), StringComparer.Ordinal)
            : new Dictionary<string, IReadOnlyList<string>>();

        // Atributos activos y, si el elemento ya tiene valores en uno inactivo, también ese (para no perderlos al guardar).
        var attributes = view.Attributes.Where(a => a.IsActive || form.Values.ContainsKey(a.Key)).ToList();
        var name = item is null ? "Nuevo elemento" : $"«{item.Item.Name}»";
        Prepare($"{(item is null ? name : "Elemento " + name)} · {view.Category.Name}");
        return View("~/Areas/Admin/Views/CatalogAdmin/ItemForm.cshtml",
            new AdminItemFormViewModel(Header(view, AdminCategoryTabs.Items, item is null ? name : item.Item.Name), form, attributes, byKey, item?.Item));
    }
}
