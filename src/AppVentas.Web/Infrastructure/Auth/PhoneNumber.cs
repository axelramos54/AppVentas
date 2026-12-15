using System.Text.RegularExpressions;

namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>
/// Normaliza teléfonos a E.164 (decisión 3A). 10 dígitos → México (+52); también acepta "+código…" y "52" + 10 dígitos.
/// Ignora espacios, guiones, puntos y paréntesis. F1/B1.5.
/// </summary>
public static partial class PhoneNumber
{
    public const string MexicoPrefix = "+52";

    public static bool TryNormalize(string? input, out string e164)
    {
        e164 = "";
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var compact = SeparatorsRegex().Replace(input.Trim(), "");
        string candidate;
        if (compact.StartsWith('+'))
        {
            candidate = compact;
        }
        else if (compact.Length == 10 && compact.All(char.IsAsciiDigit))
        {
            candidate = MexicoPrefix + compact;
        }
        else if (compact.Length == 12 && compact.StartsWith("52", StringComparison.Ordinal) && compact.All(char.IsAsciiDigit))
        {
            candidate = "+" + compact;
        }
        else
        {
            return false;
        }

        if (!E164Regex().IsMatch(candidate))
        {
            return false;
        }

        e164 = candidate;
        return true;
    }

    /// <summary>Oculta el teléfono para logs: +52******1234.</summary>
    public static string Mask(string? phone)
    {
        if (string.IsNullOrEmpty(phone) || phone.Length <= 7)
        {
            return "***";
        }

        return phone[..3] + new string('*', phone.Length - 7) + phone[^4..];
    }

    [GeneratedRegex(@"[\s\-\.\(\)]")]
    private static partial Regex SeparatorsRegex();

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex E164Regex();
}
