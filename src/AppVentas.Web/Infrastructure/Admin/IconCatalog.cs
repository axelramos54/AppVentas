using System.Text.RegularExpressions;

namespace AppVentas.Web.Infrastructure.Admin;

/// <summary>
/// Nombres de todos los Bootstrap Icons (decisión B2.7 7A), leídos una vez del CSS autoalojado
/// (wwwroot/lib/bootstrap-icons). Sin paquetes ni listas a mano: si se actualiza la fuente, la lista se actualiza sola.
/// </summary>
public sealed partial class IconCatalog(IWebHostEnvironment environment)
{
    public const string RelativePath = "lib/bootstrap-icons/font/bootstrap-icons.min.css";

    private readonly Lazy<IReadOnlyList<string>> _icons = new(() => Load(environment.WebRootPath));

    /// <summary>Clases «bi-…» ordenadas; vacía si no se encontró el CSS.</summary>
    public IReadOnlyList<string> All => _icons.Value;

    public bool Contains(string? icon) => icon is not null && All.Contains(icon, StringComparer.Ordinal);

    public static IReadOnlyList<string> Parse(string css) =>
        IconRegex().Matches(css).Select(m => "bi-" + m.Groups[1].Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

    private static IReadOnlyList<string> Load(string? webRoot)
    {
        var path = webRoot is null ? null : Path.Combine(webRoot, RelativePath);
        return path is not null && File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
    }

    [GeneratedRegex(@"\.bi-([a-z0-9-]+)::?before", RegexOptions.CultureInvariant)]
    private static partial Regex IconRegex();
}
