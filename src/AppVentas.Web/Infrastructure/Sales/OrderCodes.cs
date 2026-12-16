using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>
/// Código legible del pedido y token del ticket. F3/B3.1.
/// Código (2A): AV-AAMM-XXXX con año y mes locales y 4 caracteres de un alfabeto sin 0/O ni 1/I (32^4 por mes).
/// Token (3A): 32 bytes aleatorios en Base64Url (43 caracteres); en la BD solo queda su SHA-256.
/// </summary>
public static class OrderCodes
{
    public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const int SuffixLength = 4;
    public const int TokenBytes = 32;
    public const int TokenLength = 43;

    public static string NewCode(DateTime localNow)
    {
        Span<char> suffix = stackalloc char[SuffixLength];
        for (var i = 0; i < suffix.Length; i++) suffix[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return $"AV-{localNow:yy}{localNow:MM}-{suffix}";
    }

    /// <summary>¿Tiene la forma de un código? (mayúsculas; se normaliza antes con <see cref="NormalizeCode"/>).</summary>
    public static bool IsValidCode(string? code) =>
        code is { Length: 12 } && code.StartsWith("AV-", StringComparison.Ordinal) && code[7] == '-'
        && code[3..7].All(char.IsAsciiDigit) && code[8..].All(c => Alphabet.Contains(c));

    /// <summary>Lo que el cliente dicta o escribe: sin espacios y en mayúsculas.</summary>
    public static string NormalizeCode(string? code) => (code ?? "").Trim().ToUpperInvariant();

    public static string NewToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));

    public static bool IsValidToken(string? token) =>
        token is { Length: TokenLength } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static byte[] HashToken(string token) => SHA256.HashData(Encoding.ASCII.GetBytes(token));
}
