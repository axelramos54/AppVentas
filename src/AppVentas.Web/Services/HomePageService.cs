using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Web.Services;

/// <summary>Arma el Inicio (F2/B2.2): textos de configuración y estantes de destacados.</summary>
public interface IHomePageService
{
    Task<HomeViewModel> BuildAsync(CancellationToken ct);
}

public sealed class HomePageService(
    ISiteSettingsService settings,
    ICatalogService catalog,
    ILogger<HomePageService> logger) : IHomePageService
{
    public const int DefaultShelfItems = 10;
    public const int MaxShelfItems = 24;

    public async Task<HomeViewModel> BuildAsync(CancellationToken ct)
    {
        var s = await settings.GetAsync(ct);
        var max = s.Int(SiteSettingKeys.ShelfMaxItems, DefaultShelfItems, 1, MaxShelfItems);

        var shelves = new List<HomeShelf>();
        var categories = await catalog.GetCategoriesAsync(ct);
        if (categories.IsFailure)
        {
            // El Inicio sigue mostrando el texto principal aunque el catálogo no responda.
            logger.LogWarning("No se pudieron leer las categorías para el Inicio: {Detail}", categories.Detail);
        }
        else
        {
            foreach (var category in categories.Value)
            {
                var featured = await catalog.GetFeaturedAsync(category.Id, max, ct);
                if (featured.IsSuccess && featured.Value.Count > 0) shelves.Add(new HomeShelf(category, featured.Value));
            }
        }

        return new HomeViewModel(
            s.Text(SiteSettingKeys.HeroEyebrow, "Servicios digitales"),
            s.Text(SiteSettingKeys.HeroTitle, "Encuentra lo que necesitas, listo para usar."),
            s.Text(SiteSettingKeys.HeroDescription, "Servicios digitales organizados por categorías."),
            s.Text(SiteSettingKeys.HeroButton, "Ver servicios"),
            shelves);
    }
}
