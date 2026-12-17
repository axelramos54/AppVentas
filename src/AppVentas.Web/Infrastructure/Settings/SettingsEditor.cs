using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Settings;

/// <summary>Un ajuste ya revisado: valor normalizado (null = vacío) o el error para mostrar junto al campo.</summary>
public sealed record SettingCheck(string? Value, string? Error)
{
    public bool IsValid => Error is null;
}

/// <summary>Un ajuste que se guardó o falló al guardar.</summary>
public sealed record SettingChange(string Key, string Label);

/// <summary>Resultado de guardar la página de configuración.</summary>
public sealed record SettingsSaveResult(IReadOnlyDictionary<string, string> Errors, IReadOnlyList<SettingChange> Saved, bool Failed)
{
    public bool Succeeded => Errors.Count == 0 && !Failed;
}

/// <summary>
/// Reglas de los ajustes que se editan en /admin/configuracion (F4/B4.1, decisión 1A: Pagos, Legal y Soporte;
/// B5.3 suma los demás grupos). Normaliza y valida antes de llegar al SP.
/// </summary>
public static class SettingRules
{
    /// <summary>Grupos de dbo.SiteSettings que se pueden editar desde B4.1, en el orden de la página.</summary>
    public static readonly IReadOnlyList<string> EditableGroups = ["Pagos", "Legal", "Soporte"];

    /// <summary>Máximo de dbo.SiteSettings.Value.</summary>
    public const int MaxLength = 4000;

    /// <summary>Máximo de los textos cortos (todo lo que no es un texto largo).</summary>
    public const int ShortMaxLength = 300;

    /// <summary>Ajustes que se capturan en un área de texto grande (varios párrafos).</summary>
    public static readonly IReadOnlySet<string> LongTexts = new HashSet<string>(StringComparer.Ordinal)
    {
        SiteSettingKeys.PrivacyNotice,
    };

    /// <summary>Ajustes de varias líneas (área de texto chica).</summary>
    public static readonly IReadOnlySet<string> MultiLine = new HashSet<string>(StringComparer.Ordinal)
    {
        SiteSettingKeys.TransferInstructions,
        SiteSettingKeys.ReceiptInstructions,
    };

    public static bool IsEditable(SiteSettingDto setting) => EditableGroups.Contains(setting.GroupName) && setting.DataType == "Text";

    public static int MaxLengthOf(string key) => LongTexts.Contains(key) ? MaxLength : MultiLine.Contains(key) ? 1000 : ShortMaxLength;

    public static SettingCheck Check(string key, string? raw)
    {
        var value = Normalize(key, raw);
        if (value is null) return new(null, null);
        if (value.Length > MaxLengthOf(key)) return new(value, $"Usa como máximo {MaxLengthOf(key):N0} caracteres (llevas {value.Length:N0}).");

        return key switch
        {
            SiteSettingKeys.TransferClabe => Digits(value) is { Length: 18 } clabe
                ? IsValidClabe(clabe) ? new(clabe, null) : new(value, "La CLABE no es válida: revisa los 18 dígitos (el último es de verificación).")
                : new(value, "La CLABE tiene 18 dígitos."),
            SiteSettingKeys.TransferCard => Digits(value) is { Length: 15 or 16 } card && card.Length == value.Count(c => !char.IsWhiteSpace(c) && c != '-')
                ? IsValidLuhn(card) ? new(card, null) : new(value, "El número de tarjeta no es válido: revisa los dígitos.")
                : new(value, "Escribe los 16 dígitos de la tarjeta, o déjalo vacío."),
            SiteSettingKeys.SupportWhatsApp => Digits(value) is { } wa && (wa.Length == 10 || (wa.Length == 12 && wa.StartsWith("52", StringComparison.Ordinal)))
                && wa.Length == value.Count(char.IsAsciiDigit) && value.All(c => char.IsAsciiDigit(c) || c is ' ' or '-' or '(' or ')' or '+')
                ? new(wa[^10..], null)
                : new(value, "Escribe un número de WhatsApp de 10 dígitos, o déjalo vacío."),
            _ => new(value, null),
        };
    }

    /// <summary>Recorta espacios y unifica los saltos de línea; vacío = null.</summary>
    public static string? Normalize(string key, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = raw.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
        return LongTexts.Contains(key) || MultiLine.Contains(key) ? text : text.Replace('\n', ' ');
    }

    /// <summary>CLABE: 18 dígitos; el último es verificador (pesos 3-7-1, módulo 10).</summary>
    public static bool IsValidClabe(string clabe)
    {
        if (clabe.Length != 18 || !clabe.All(char.IsAsciiDigit)) return false;
        int[] weights = [3, 7, 1];
        var sum = 0;
        for (var i = 0; i < 17; i++)
        {
            sum += (clabe[i] - '0') * weights[i % 3] % 10;
        }

        return (10 - sum % 10) % 10 == clabe[17] - '0';
    }

    /// <summary>Algoritmo de Luhn (tarjetas).</summary>
    public static bool IsValidLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt && (d *= 2) > 9) d -= 9;
            sum += d;
            doubleIt = !doubleIt;
        }

        return sum % 10 == 0;
    }

    private static string Digits(string value) => new(value.Where(char.IsAsciiDigit).ToArray());
}

/// <summary>Edición de los ajustes de /admin/configuracion (B4.1). Guarda solo lo que cambió.</summary>
public interface ISettingsEditor
{
    /// <summary>Ajustes editables agrupados en el orden de <see cref="SettingRules.EditableGroups"/>.</summary>
    Task<IReadOnlyList<IGrouping<string, SiteSettingDto>>> GetEditableAsync(CancellationToken ct);

    /// <summary>Valida todo; si algo falla no guarda nada. Las claves que no son editables se ignoran.</summary>
    Task<SettingsSaveResult> SaveAsync(IReadOnlyDictionary<string, string?> values, int? userId, CancellationToken ct);
}

public sealed class SettingsEditor(Data.Repositories.ISiteSettingsRepository repository, ISiteSettingsService settings) : ISettingsEditor
{
    public async Task<IReadOnlyList<IGrouping<string, SiteSettingDto>>> GetEditableAsync(CancellationToken ct)
    {
        var rows = await repository.GetAllAsync(ct);
        if (rows.IsFailure) return [];
        return rows.Value
            .Where(SettingRules.IsEditable)
            .OrderBy(s => SettingRules.EditableGroups.ToList().IndexOf(s.GroupName)).ThenBy(s => s.SortOrder).ThenBy(s => s.Key, StringComparer.Ordinal)
            .GroupBy(s => s.GroupName)
            .ToList();
    }

    public async Task<SettingsSaveResult> SaveAsync(IReadOnlyDictionary<string, string?> values, int? userId, CancellationToken ct)
    {
        var editable = (await GetEditableAsync(ct)).SelectMany(g => g).ToList();
        if (editable.Count == 0) return new(new Dictionary<string, string>(), [], Failed: true);

        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        var pending = new List<(SiteSettingDto Setting, string? Value)>();
        foreach (var setting in editable)
        {
            if (!values.TryGetValue(setting.Key, out var raw)) continue;
            var check = SettingRules.Check(setting.Key, raw);
            if (!check.IsValid)
            {
                errors[setting.Key] = check.Error!;
                continue;
            }

            var current = string.IsNullOrWhiteSpace(setting.Value) ? null : setting.Value;
            if (!string.Equals(current, check.Value, StringComparison.Ordinal)) pending.Add((setting, check.Value));
        }

        if (errors.Count > 0) return new(errors, [], Failed: false);

        var saved = new List<SettingChange>();
        foreach (var (setting, value) in pending)
        {
            // El SP guarda NULL como vacío; la columna admite NULL y la semilla usa ''. Se guarda '' para no cambiar el criterio.
            var result = await settings.SetAsync(setting.Key, value ?? "", userId, ct);
            if (result.IsFailure) return new(errors, saved, Failed: true);
            saved.Add(new(setting.Key, setting.Label));
        }

        return new(errors, saved, Failed: false);
    }
}
