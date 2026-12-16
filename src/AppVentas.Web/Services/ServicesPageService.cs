using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Web.Services;

/// <summary>Arma /servicios (F2/B2.3): textos de configuración y tarjetas de las categorías activas.</summary>
public interface IServicesPageService
{
    Task<ServicesViewModel> BuildAsync(CancellationToken ct);
}

public sealed class ServicesPageService(
    ISiteSettingsService settings,
    ICatalogService catalog,
    ILogger<ServicesPageService> logger) : IServicesPageService
{
    public const string DefaultTitle = "Servicios";
    public const string DefaultDescription = "Elige una categoría para explorar todo lo que tenemos.";

    public async Task<ServicesViewModel> BuildAsync(CancellationToken ct)
    {
        var s = await settings.GetAsync(ct);
        var categories = await catalog.GetCategoriesAsync(ct); // activas, por SortOrder y nombre (SP)
        if (categories.IsFailure)
            logger.LogWarning("No se pudieron leer las categorías para Servicios: {Detail}", categories.Detail);

        return new ServicesViewModel(
            s.Text(SiteSettingKeys.ServicesTitle, DefaultTitle),
            s.Text(SiteSettingKeys.ServicesDescription, DefaultDescription),
            categories.IsSuccess ? categories.Value.Select(c => new CategoryCardModel(c)).ToList() : [],
            categories.IsFailure);
    }
}
