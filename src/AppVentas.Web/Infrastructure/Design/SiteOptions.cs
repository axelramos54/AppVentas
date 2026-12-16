using AppVentas.Web.Infrastructure.Settings;

namespace AppVentas.Web.Infrastructure.Design;

/// <summary>Promoción vigente del aside (las promociones llegan en B2.6).</summary>
public sealed record AsidePromotion(string Title, string Description, string Url, string ActionText = "Ver promoción");

/// <summary>
/// Contenido del aside (B1.4: A «Serena» + horario y promoción de B «Contorno»).
/// Desde B2.2 los textos vienen de dbo.SiteSettings (grupo Aside); se editan en B5.3.
/// </summary>
public sealed record AsideViewModel(string StepsTitle, IReadOnlyList<AsideStep> Steps, string? SupportHours, AsidePromotion? Promotion)
{
    /// <summary>Pasos por defecto si la configuración falta o no es válida.</summary>
    public static readonly IReadOnlyList<AsideStep> DefaultSteps =
    [
        new("Elige", "tus servicios y agrégalos al carrito."),
        new("Agenda tu pedido", "y recibe tu ticket."),
        new("Transfiere", "y recibe tus archivos, claves o enlaces."),
    ];

    public const string DefaultStepsTitle = "Cómo comprar en 3 pasos";

    public static AsideViewModel From(SiteSettingsSnapshot settings, AsidePromotion? promotion = null)
    {
        var steps = settings.JsonValue<List<AsideStep>>(SiteSettingKeys.AsideSteps)?
            .Where(s => !string.IsNullOrWhiteSpace(s.Strong) || !string.IsNullOrWhiteSpace(s.Text))
            .ToList();
        return new AsideViewModel(
            settings.Text(SiteSettingKeys.AsideStepsTitle, DefaultStepsTitle),
            steps is { Count: > 0 } ? steps : DefaultSteps,
            settings.OptionalText(SiteSettingKeys.AsideSupportHours),
            promotion);
    }
}
