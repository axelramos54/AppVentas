using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Promociones y paquetes de una categoría en /admin (F2/B2.7, entrega 2, 10A): estado (vigente, programada, vencida o inactiva),
/// selector de elementos y vista previa de precios y del ahorro máximo. Las fechas se capturan en hora de la Ciudad de México y se guardan en UTC.
/// </summary>
[Route("admin/catalogo/{id:int}/ofertas")]
public sealed class CatalogOffersAdminController(ICatalogService catalog, IOptions<RegionalSettings> regional, TimeProvider clock)
    : CatalogAdminControllerBase(catalog)
{
    private const string PromotionsAnchor = "promociones";
    private const string BundlesAnchor = "paquetes";

    [HttpGet("")]
    public async Task<IActionResult> Index(int id, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        var promotions = await Catalog.GetAdminPromotionsAsync(id, ct);
        if (promotions.IsFailure) return Problem(promotions);
        var bundles = await Catalog.GetAdminBundlesAsync(id, ct);
        if (bundles.IsFailure) return Problem(bundles);

        Prepare($"Ofertas · {view.Value!.Category.Name}");
        return View("~/Areas/Admin/Views/CatalogAdmin/Offers.cshtml",
            new AdminOffersViewModel(Header(view.Value, AdminCategoryTabs.Offers), promotions.Value, bundles.Value, Now));
    }

    /* ===== Promociones ===== */

    [HttpGet("promociones/nueva")]
    [HttpGet("promociones/{promotionId:int}")]
    public async Task<IActionResult> Promotion(int id, int? promotionId, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        var form = new PromotionFormModel();
        OfferStatus? status = null;
        if (promotionId is { } pid)
        {
            var found = await Catalog.GetAdminPromotionAsync(id, pid, ct);
            if (found.IsFailure) return Problem(found);
            if (found.Value is null) return NotFound();
            form = PromotionFormModel.From(found.Value, regional.Value.ToLocal);
            status = OfferStatuses.Of(found.Value.IsActive, found.Value.StartsAt, found.Value.EndsAt, Now);
        }

        return await OfferFormAsync(view.Value!, form, status, "PromotionForm", ct);
    }

    [HttpPost("promociones/nueva")]
    [HttpPost("promociones/{promotionId:int}")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Promotion(int id, int? promotionId, [Bind(Prefix = "Form")] PromotionFormModel form, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        OfferStatus? status = null;
        if (promotionId is { } pid)
        {
            var found = await Catalog.GetAdminPromotionAsync(id, pid, ct);
            if (found.IsFailure) return Problem(found);
            if (found.Value is null) return NotFound();
            status = OfferStatuses.Of(found.Value.IsActive, found.Value.StartsAt, found.Value.EndsAt, Now);
        }

        form.Id = promotionId;
        if (form.DiscountType == "Percent" && form.DiscountValue is >= 100)
            ModelState.AddModelError("Form.DiscountValue", "Un porcentaje debe ser menor que 100.");
        ValidateOffer(form, minItems: 1);

        if (ModelState.IsValid)
        {
            var saved = await Catalog.SavePromotionAsync(form.ToInput(id, regional.Value.ToUtc), UserId, ct);
            if (saved.IsSuccess)
            {
                Toast(promotionId is null ? $"Promoción «{form.Name.Trim()}» creada." : $"Promoción «{form.Name.Trim()}» guardada.");
                return Redirect($"/admin/catalogo/{id}/ofertas#promocion-{saved.Value}");
            }

            AddError(saved);
        }

        return await OfferFormAsync(view.Value!, form, status, "PromotionForm", ct);
    }

    [HttpPost("promociones/{promotionId:int}/activo")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPromotionActive(int id, int promotionId, bool activo, CancellationToken ct) =>
        Done(await Catalog.SetActiveAsync(CatalogOrderable.Promotion, id, promotionId, activo, UserId, ct),
            activo ? "Promoción activada." : "Promoción desactivada: los precios vuelven a la normalidad.",
            $"/admin/catalogo/{id}/ofertas#promocion-{promotionId}");

    /* ===== Paquetes ===== */

    [HttpGet("paquetes/nuevo")]
    [HttpGet("paquetes/{bundleId:int}")]
    public async Task<IActionResult> Bundle(int id, int? bundleId, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        var form = new BundleFormModel();
        OfferStatus? status = null;
        if (bundleId is { } bid)
        {
            var found = await Catalog.GetAdminBundleAsync(id, bid, ct);
            if (found.IsFailure) return Problem(found);
            if (found.Value is null) return NotFound();
            form = BundleFormModel.From(found.Value, regional.Value.ToLocal);
            status = OfferStatuses.Of(found.Value.IsActive, found.Value.StartsAt, found.Value.EndsAt, Now);
        }

        return await OfferFormAsync(view.Value!, form, status, "BundleForm", ct);
    }

    [HttpPost("paquetes/nuevo")]
    [HttpPost("paquetes/{bundleId:int}")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Bundle(int id, int? bundleId, [Bind(Prefix = "Form")] BundleFormModel form, CancellationToken ct)
    {
        var view = await LoadAsync(id, ct);
        if (view.Result is not null) return view.Result;

        OfferStatus? status = null;
        if (bundleId is { } bid)
        {
            var found = await Catalog.GetAdminBundleAsync(id, bid, ct);
            if (found.IsFailure) return Problem(found);
            if (found.Value is null) return NotFound();
            status = OfferStatuses.Of(found.Value.IsActive, found.Value.StartsAt, found.Value.EndsAt, Now);
        }

        form.Id = bundleId;
        ValidateOffer(form, minItems: form.ItemCount);

        if (ModelState.IsValid)
        {
            var saved = await Catalog.SaveBundleAsync(form.ToInput(id, regional.Value.ToUtc), UserId, ct);
            if (saved.IsSuccess)
            {
                Toast(bundleId is null ? $"Paquete «{form.Name.Trim()}» creado." : $"Paquete «{form.Name.Trim()}» guardado.");
                return Redirect($"/admin/catalogo/{id}/ofertas#paquete-{saved.Value}");
            }

            AddError(saved);
        }

        return await OfferFormAsync(view.Value!, form, status, "BundleForm", ct);
    }

    [HttpPost("paquetes/{bundleId:int}/activo")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetBundleActive(int id, int bundleId, bool activo, CancellationToken ct) =>
        Done(await Catalog.SetActiveAsync(CatalogOrderable.Bundle, id, bundleId, activo, UserId, ct),
            activo ? "Paquete activado." : "Paquete desactivado: ya no se ofrece en el sitio.",
            $"/admin/catalogo/{id}/ofertas#paquete-{bundleId}");

    [HttpPost("paquetes/{bundleId:int}/mover")]
    [HasPermission(Permissions.Catalog.Edit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveBundle(int id, int bundleId, int direccion, CancellationToken ct) =>
        Done(await Catalog.MoveAsync(CatalogOrderable.Bundle, id, bundleId, direccion, UserId, ct), null,
            $"/admin/catalogo/{id}/ofertas#paquete-{bundleId}");

    /* ===== Apoyo ===== */

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private void ValidateOffer(OfferFormModel form, int minItems)
    {
        if (!CatalogCodes.OfferScopes.Contains(form.Scope)) ModelState.AddModelError("Form.Scope", "Elige a qué aplica.");
        if (form.Scope == "Items" && form.ItemIds.Distinct().Count() < minItems)
        {
            ModelState.AddModelError("Form.ItemIds", minItems <= 1
                ? "Elige al menos un elemento."
                : $"Elige al menos {minItems} elementos (los que lleva el paquete).");
        }

        if (form.StartsAt is { } s && form.EndsAt is { } e && e <= s)
            ModelState.AddModelError("Form.EndsAt", "Debe terminar después de empezar.");
    }

    private async Task<IActionResult> OfferFormAsync<TForm>(CategoryView view, TForm form, OfferStatus? status, string viewName, CancellationToken ct)
        where TForm : OfferFormModel
    {
        var items = await Catalog.GetItemPickListAsync(view.Category.Id, ct);
        if (items.IsFailure) return Problem(items);

        var isPromotion = form is PromotionFormModel;
        var crumb = form.Id is null ? (isPromotion ? "Nueva promoción" : "Nuevo paquete") : form.Name;
        Prepare($"{(form.Id is null ? crumb : (isPromotion ? "Promoción «" : "Paquete «") + form.Name + "»")} · {view.Category.Name}");
        return View($"~/Areas/Admin/Views/CatalogAdmin/{viewName}.cshtml",
            new AdminOfferFormViewModel<TForm>(Header(view, AdminCategoryTabs.Offers, crumb), form, items.Value, status));
    }
}
