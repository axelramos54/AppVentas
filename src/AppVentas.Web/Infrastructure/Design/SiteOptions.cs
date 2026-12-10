namespace AppVentas.Web.Infrastructure.Design;

/// <summary>
/// Datos del sitio que usa el layout (F1/B1.4). Provisional: en B2.2 pasan a la configuración en BD
/// y en B5.3 se editan desde el admin (dbo.SiteSettings). Sección "Site" de appsettings.json.
/// </summary>
public sealed class SiteOptions
{
    public const string SectionName = "Site";

    /// <summary>Horario de atención del aside. Vacío = no se muestra.</summary>
    public string? SupportHours { get; set; }
}

/// <summary>Promoción vigente del aside (las promociones llegan en B2.6).</summary>
public sealed record AsidePromotion(string Title, string Description, string Url, string ActionText = "Ver promoción");

/// <summary>Contenido del aside (B1.4: A «Serena» + horario y promoción de B «Contorno»).</summary>
public sealed record AsideViewModel(string? SupportHours, AsidePromotion? Promotion);
