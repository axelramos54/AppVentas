using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Admin;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Catálogo en /admin (F2/B2.7, entrega 1): categorías, atributos y botones.
/// Leer exige Catalog.View; cualquier POST, Catalog.Edit (3A). Nada se borra: se desactiva con confirmación (2A).
/// Cada guardado pasa por ICatalogService: valida, invalida la caché y queda en logs.EventLogs.
/// </summary>
[Route("admin/catalogo")]
[HasPermission(Permissions.Catalog.View)]
public sealed class CatalogAdminController(ICatalogService catalog, IconCatalog icons) : CatalogAdminControllerBase(catalog)
{
    private const int PreviewItems = 8;


    /* ===== Categorías ===== */

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? estado, int pagina = 1, CancellationToken ct = default)
    {
        var all = await Catalog.GetAdminCategoriesAsync(ct);
        if (all.IsFailure) return Problem(all);

        var status = estado is "activas" or "inactivas" ? estado : "todas";
        var search = q?.Trim();
        var filtered = all.Value
            .Where(c => status == "todas" || c.IsActive == (status == "activas"))
            .Where(c => string.IsNullOrEmpty(search) || Matches(c.Name, search) || Matches(c.Slug, search))
            .ToList();
        var pages = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)AdminCategoryListViewModel.PageSize));
        var page = Math.Clamp(pagina, 1, pages);

        Prepare("Catálogo");
        return View(new AdminCategoryListViewModel(
            filtered.Skip((page - 1) * AdminCategoryListViewModel.PageSize).Take(AdminCategoryListViewModel.PageSize).ToList(),
            search, status, page, pages, filtered.Count, CanEdit,
            CanReorder: CanEdit && string.IsNullOrEmpty(search) && status == "todas" && pages == 1));
    }

    [HttpGet("nueva")]
    public IActionResult New()
    {
        Prepare("Nueva categoría");
        return View("CategoryForm", new AdminCategoryFormViewModel(new CategoryFormModel(), null, CanEdit));
    }

    [HttpPost("nueva")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> New([Bind(Prefix = "Form")] CategoryFormModel form, CancellationToken ct)
    {
        form.Id = null;
        if (ModelState.IsValid)
        {
            var saved = await Catalog.SaveCategoryAsync(form.ToInput(), UserId, ct);
            if (saved.IsSuccess)
            {
                Toast($"Categoría «{form.Name.Trim()}» creada. Agrega sus atributos y botones.");
                return Redirect($"/admin/catalogo/{saved.Value}/{AdminCategoryTabs.Attributes}");
            }

            AddError(saved);
        }

        Prepare("Nueva categoría");
        return View("CategoryForm", new AdminCategoryFormViewModel(form, null, CanEdit));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Category(int id, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        Prepare(view.Value!.Category.Name);
        return View("CategoryForm", new AdminCategoryFormViewModel(CategoryFormModel.From(view.Value.Category), view.Value.Category, CanEdit));
    }

    [HttpPost("{id:int}")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Category(int id, [Bind(Prefix = "Form")] CategoryFormModel form, IFormFile? image, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        form.Id = id;
        if (ModelState.IsValid)
        {
            var saved = await Catalog.SaveCategoryAsync(form.ToInput(), UserId, ct);
            if (saved.IsSuccess && image is { Length: > 0 })
            {
                await using var stream = image.OpenReadStream();
                var picture = await Catalog.SetCategoryImageAsync(id, stream, UserId, ct);
                if (picture.IsFailure)
                {
                    Toast($"Se guardaron los datos, pero no la imagen: {picture.Detail ?? picture.Message}", "bi-exclamation-circle");
                    return Redirect($"/admin/catalogo/{id}");
                }
            }

            if (saved.IsSuccess)
            {
                Toast($"Categoría «{form.Name.Trim()}» guardada.");
                return Redirect($"/admin/catalogo/{id}");
            }

            AddError(saved);
        }

        Prepare(view.Value!.Category.Name);
        return View("CategoryForm", new AdminCategoryFormViewModel(form, view.Value.Category, CanEdit));
    }

    [HttpPost("{id:int}/activo")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCategoryActive(int id, bool activo, string? volver, CancellationToken ct) =>
        Done(await Catalog.SetActiveAsync(CatalogOrderable.Category, id, id, activo, UserId, ct),
            activo ? "Categoría activada: ya se ve en el sitio." : "Categoría desactivada: ya no se ve en el sitio.",
            LocalOr(volver, $"/admin/catalogo/{id}"));

    [HttpPost("{id:int}/mover")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveCategory(int id, int direccion, CancellationToken ct) =>
        Done(await Catalog.MoveAsync(CatalogOrderable.Category, id, id, direccion, UserId, ct), null, $"/admin/catalogo#categoria-{id}");

    /// <summary>Vista previa del grid con tarjetas reales (9A). Se carga en un iframe del formulario; tam = S, M o L.</summary>
    [HttpGet("{id:int}/vista-previa")]
    public async Task<IActionResult> GridPreview(int id, string? tam, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        var size = CatalogCodes.GridSizes.Contains(tam ?? "") ? tam! : view.Value!.Category.GridSize;
        var items = await Catalog.GetItemsAsync(new ItemQuery { CategoryId = id, PageSize = PreviewItems }, ct);
        return View("GridPreview", new AdminGridPreviewViewModel(view.Value!.Category, size, items.IsSuccess ? items.Value.Items : []));
    }

    /* ===== Atributos ===== */

    [HttpGet("{id:int}/atributos")]
    public async Task<IActionResult> Attributes(int id, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        Prepare($"Atributos · {view.Value!.Category.Name}");
        return View(new AdminAttributesViewModel(Header(view.Value, AdminCategoryTabs.Attributes), view.Value));
    }

    [HttpGet("{id:int}/atributos/nuevo")]
    [HttpGet("{id:int}/atributos/{attributeId:int}")]
    public async Task<IActionResult> Attribute(int id, int? attributeId, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        var form = new AttributeFormModel();
        if (attributeId is { } aid)
        {
            var attribute = view.Value!.Attributes.FirstOrDefault(a => a.Id == aid);
            if (attribute is null) return NotFound();
            form = AttributeFormModel.From(attribute);
        }

        return AttributeView(view.Value!, form);
    }

    [HttpPost("{id:int}/atributos/nuevo")]
    [HttpPost("{id:int}/atributos/{attributeId:int}")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Attribute(int id, int? attributeId, [Bind(Prefix = "Form")] AttributeFormModel form, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        form.Id = attributeId;
        if (attributeId is { } aid)
        {
            // La clave no cambia: se toma la guardada aunque el formulario traiga otra.
            var current = view.Value!.Attributes.FirstOrDefault(a => a.Id == aid);
            if (current is null) return NotFound();
            form.Key = current.Key;
            ModelState.Remove("Form.Key");
        }

        if (ModelState.IsValid)
        {
            var saved = await Catalog.SaveAttributeAsync(form.ToInput(id), UserId, ct);
            if (saved.IsSuccess)
            {
                Toast($"Atributo «{form.Label.Trim()}» guardado.");
                return Redirect($"/admin/catalogo/{id}/{AdminCategoryTabs.Attributes}#atributo-{saved.Value}");
            }

            AddError(saved);
        }

        return AttributeView(view.Value!, form);
    }

    [HttpPost("{id:int}/atributos/{attributeId:int}/activo")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAttributeActive(int id, int attributeId, bool activo, CancellationToken ct) =>
        Done(await Catalog.SetActiveAsync(CatalogOrderable.Attribute, id, attributeId, activo, UserId, ct),
            activo ? "Atributo activado." : "Atributo desactivado: sus valores se conservan.",
            $"/admin/catalogo/{id}/{AdminCategoryTabs.Attributes}#atributo-{attributeId}");

    [HttpPost("{id:int}/atributos/{attributeId:int}/mover")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveAttribute(int id, int attributeId, int direccion, CancellationToken ct) =>
        Done(await Catalog.MoveAsync(CatalogOrderable.Attribute, id, attributeId, direccion, UserId, ct), null,
            $"/admin/catalogo/{id}/{AdminCategoryTabs.Attributes}#atributo-{attributeId}");

    /* ===== Botones ===== */

    [HttpGet("{id:int}/botones")]
    public async Task<IActionResult> Actions(int id, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;
        var types = await Catalog.GetActionTypesAsync(ct);
        if (types.IsFailure) return Problem(types);

        Prepare($"Botones · {view.Value!.Category.Name}");
        return View(new AdminActionsViewModel(Header(view.Value, AdminCategoryTabs.Actions), view.Value, types.Value));
    }

    [HttpGet("{id:int}/botones/nuevo")]
    [HttpGet("{id:int}/botones/{actionId:int}")]
    public async Task<IActionResult> Action(int id, int? actionId, string? tipo, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        ActionFormModel form;
        if (actionId is { } bid)
        {
            var action = view.Value!.Actions.FirstOrDefault(a => a.Id == bid);
            if (action is null) return NotFound();
            form = ActionFormModel.From(action);
        }
        else
        {
            form = new ActionFormModel { ActionTypeCode = tipo ?? "" };
        }

        return await ActionViewAsync(view.Value!, form, ct) ?? NotFound();
    }

    [HttpPost("{id:int}/botones/nuevo")]
    [HttpPost("{id:int}/botones/{actionId:int}")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Action(int id, int? actionId, [Bind(Prefix = "Form")] ActionFormModel form, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        form.Id = actionId;
        if (actionId is { } bid)
        {
            // El tipo no cambia: se toma el guardado.
            var current = view.Value!.Actions.FirstOrDefault(a => a.Id == bid);
            if (current is null) return NotFound();
            form.ActionTypeCode = current.ActionTypeCode;
        }

        if (!string.IsNullOrWhiteSpace(form.Icon) && !icons.Contains(form.Icon.Trim()))
            ModelState.AddModelError("Form.Icon", "Elige un ícono de la lista.");

        if (ModelState.IsValid)
        {
            var saved = await Catalog.SaveActionAsync(form.ToInput(id), UserId, ct);
            if (saved.IsSuccess)
            {
                Toast("Botón guardado. Ya se ve así en el sitio.");
                return Redirect($"/admin/catalogo/{id}/{AdminCategoryTabs.Actions}#boton-{saved.Value}");
            }

            AddError(saved);
        }

        return await ActionViewAsync(view.Value!, form, ct) ?? NotFound();
    }

    [HttpPost("{id:int}/botones/{actionId:int}/activo")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActionEnabled(int id, int actionId, bool activo, CancellationToken ct) =>
        Done(await Catalog.SetActiveAsync(CatalogOrderable.Action, id, actionId, activo, UserId, ct),
            activo ? "Botón activado: ya se ve en el sitio." : "Botón apagado: ya no se ve en el sitio.",
            $"/admin/catalogo/{id}/{AdminCategoryTabs.Actions}#boton-{actionId}");

    [HttpPost("{id:int}/botones/{actionId:int}/mover")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveAction(int id, int actionId, int direccion, CancellationToken ct) =>
        Done(await Catalog.MoveAsync(CatalogOrderable.Action, id, actionId, direccion, UserId, ct), null,
            $"/admin/catalogo/{id}/{AdminCategoryTabs.Actions}#boton-{actionId}");

    /// <summary>Nombres de todos los Bootstrap Icons para el selector (7A). Se cachea en el navegador.</summary>
    [HttpGet("iconos")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Client)]
    public IActionResult Icons() => Json(icons.All);

    /* ===== Apoyo ===== */

    private IActionResult AttributeView(CategoryView view, AttributeFormModel form)
    {
        var name = form.Id is null ? "Nuevo atributo" : $"Atributo «{view.Attributes.First(a => a.Id == form.Id).Label}»";
        Prepare($"{name} · {view.Category.Name}");
        var usedBy = form.Id is null ? [] : AdminActionConfig.UsersOf(form.Key, view.Actions);
        return View("AttributeForm", new AdminAttributeFormViewModel(Header(view, AdminCategoryTabs.Attributes, name), form, usedBy));
    }

    private async Task<IActionResult?> ActionViewAsync(CategoryView view, ActionFormModel form, CancellationToken ct)
    {
        var types = await Catalog.GetActionTypesAsync(ct);
        if (types.IsFailure) return Problem(types);
        var type = types.Value.FirstOrDefault(t => t.Code == form.ActionTypeCode);
        if (type is null) return null;

        var eligible = AdminActionConfig.Eligible(type.Code, view.Attributes);
        var samples = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (type.Code == CatalogCodes.ActionTypes.Format)
        {
            foreach (var attribute in eligible)
            {
                var values = await Catalog.GetFilterValuesAsync(view.Category.Id, attribute.Key, ct);
                samples[attribute.Key] = values.IsSuccess ? values.Value.Take(5).Select(v => v.Value).ToList() : [];
            }
        }

        var name = form.Id is null ? $"Nuevo botón: {type.Name}" : $"Botón «{view.Actions.First(a => a.Id == form.Id).Label}»";
        Prepare($"{name} · {view.Category.Name}");
        return View("ActionForm", new AdminActionFormViewModel(Header(view, AdminCategoryTabs.Actions, name), type, form, eligible, samples));
    }

}
