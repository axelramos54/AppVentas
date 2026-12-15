using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>
/// Reglas de contraseña (decisión 5A, NIST SP 800-63B): longitud mínima, sin reglas de símbolos,
/// y sin contraseñas comunes ni el propio teléfono. F1/B1.5.
/// </summary>
public sealed class PasswordPolicy(IOptions<AuthOptions> options)
{
    public const int MaxLength = 128;

    public int MinLength => Math.Max(8, options.Value.MinPasswordLength);

    /// <summary>Errores en español; vacío si la contraseña es válida.</summary>
    public IReadOnlyList<string> Validate(string? password, string? phone = null)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Escribe una contraseña.");
            return errors;
        }

        if (password.Length < MinLength)
        {
            errors.Add($"Usa al menos {MinLength} caracteres.");
        }

        if (password.Length > MaxLength)
        {
            errors.Add($"Usa como máximo {MaxLength} caracteres.");
        }

        var normalized = password.Trim().ToLowerInvariant();
        if (CommonPasswords.Contains(normalized) || normalized.Distinct().Count() <= 2)
        {
            errors.Add("Esa contraseña es muy común. Elige otra más difícil de adivinar.");
        }

        var digits = new string((phone ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.Length >= 10 && normalized.Contains(digits[^10..], StringComparison.Ordinal))
        {
            errors.Add("No uses tu número de teléfono como contraseña.");
        }

        return errors;
    }

    /// <summary>Contraseñas más comunes (en minúsculas), incluidas variantes en español.</summary>
    private static readonly HashSet<string> CommonPasswords = new(StringComparer.Ordinal)
    {
        "1234567890", "0123456789", "12345678910", "123456789a", "1234567890a", "0987654321", "1122334455",
        "1111111111", "0000000000", "1234512345", "9876543210", "123123123123", "147258369", "1472583690",
        "password", "password1", "password12", "password123", "password1234", "passw0rd", "p@ssw0rd", "p@ssword",
        "qwertyuiop", "qwerty1234", "qwerty12345", "asdfghjkl", "asdfghjklñ", "zxcvbnm123", "1q2w3e4r5t",
        "1qaz2wsx3edc", "qazwsxedc", "iloveyou", "iloveyou1", "abc1234567", "abcdefghij", "abcd123456",
        "contraseña", "contrasena", "contraseña1", "contrasena1", "contraseña123", "contrasena123",
        "teamo12345", "teamomucho", "tequiero123", "mexico1234", "mexico2026", "admin12345", "administrador",
        "administrator", "welcome123", "bienvenido", "bienvenido1", "superman123", "football123", "futbol1234",
        "princesa123", "dragon1234", "sunshine123", "letmein123", "monkey12345", "appventas", "appventas1",
        "appventas123", "changeme123", "cambiame123",
    };
}
