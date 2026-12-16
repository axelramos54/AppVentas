using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.ViewComponents;

/// <summary>
/// Aside del sitio público (F1/B1.4). Desde B2.2 lee dbo.SiteSettings (grupo Aside).
/// Desde B2.6 muestra la promoción vigente (catalog.usp_Promotions_GetHighlighted, decisión 4A); sin promoción no hay tarjeta.
/// </summary>
public sealed class AsideViewComponent(ISiteSettingsService settings, ICatalogService catalog) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var ct = HttpContext.RequestAborted;
        var promotion = await catalog.GetHighlightedPromotionAsync(ct);
        return View(AsideViewModel.From(await settings.GetAsync(ct), promotion.IsSuccess ? ToAside(promotion.Value) : null));
    }

    /// <summary>Tarjeta del aside: nombre, descuento y fin (hora de México), con enlace al filtro de la categoría.</summary>
    public static AsidePromotion? ToAside(PromotionDto? promo)
    {
        if (promo?.CategorySlug is null) return null;
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(promo.Description)) parts.Add(promo.Description.Trim());
        else parts.Add(promo.DiscountType == "Percent" ? $"{promo.MaxPercent} % de descuento en {promo.CategoryName}." : $"Precio especial en {promo.CategoryName}.");
        if (promo.EndsAt is { } end) parts.Add($"Termina el {ItemCard.ShortDate(end)}.");
        return new AsidePromotion(promo.Name, string.Join(" ", parts),
            $"{ItemCard.CategoryUrl(promo.CategorySlug)}?{CatalogState.PromotionsParam}=1");
    }
}
