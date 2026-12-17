using AppVentas.Web.Infrastructure.Settings;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Models.ViewModels;

/// <summary>Un campo de /admin/configuracion (B4.1).</summary>
public sealed record AdminSettingField(
    string Key,
    string Label,
    string? Description,
    string? Value,
    string? Error,
    int MaxLength,
    bool IsLong,
    bool IsMultiLine,
    DateTime? UpdatedAt)
{
    /// <summary>Id seguro para el HTML (las claves llevan punto).</summary>
    public string Id => "s-" + Key.Replace('.', '-');
}

public sealed record AdminSettingGroup(string Name, string Icon, string Intro, IReadOnlyList<AdminSettingField> Fields);

/// <summary>Página de configuración: grupos editables con sus valores (o lo que se escribió si hubo errores).</summary>
public sealed record AdminSettingsViewModel(IReadOnlyList<AdminSettingGroup> Groups, bool Unavailable)
{
    public int ErrorCount => Groups.Sum(g => g.Fields.Count(f => f.Error is not null));

    public static AdminSettingsViewModel From(
        IReadOnlyList<IGrouping<string, SiteSettingDto>> groups,
        IReadOnlyDictionary<string, string?>? values,
        IReadOnlyDictionary<string, string>? errors,
        bool unavailable) =>
        new(groups.Select(g => new AdminSettingGroup(g.Key, IconOf(g.Key), IntroOf(g.Key), g.Select(s => new AdminSettingField(
                s.Key,
                s.Label,
                s.Description,
                values is not null && values.TryGetValue(s.Key, out var typed) ? typed : s.Value,
                errors is not null && errors.TryGetValue(s.Key, out var error) ? error : null,
                SettingRules.MaxLengthOf(s.Key),
                SettingRules.LongTexts.Contains(s.Key),
                SettingRules.MultiLine.Contains(s.Key),
                s.UpdatedAt)).ToList())).ToList(),
            unavailable);

    private static string IconOf(string group) => group switch
    {
        "Pagos" => "bi-bank",
        "Legal" => "bi-file-earmark-text",
        "Soporte" => "bi-whatsapp",
        _ => "bi-sliders",
    };

    private static string IntroOf(string group) => group switch
    {
        "Pagos" => "Se muestran en el ticket para que el cliente transfiera. Sin banco, titular y CLABE, el ticket dice «En breve te enviaremos los datos».",
        "Legal" => "Texto de /privacidad. Un párrafo por línea; una línea que empieza con «## » es un subtítulo.",
        "Soporte" => "Número para el botón «¿Algo no funciona?» del ticket. Vacío = no se muestra.",
        _ => "",
    };
}
