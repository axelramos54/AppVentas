using System.Diagnostics;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.Design;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Archivos del sistema de diseño (B1.4), en el orden en que se cargan.</summary>
public static class DesignAssets
{
    /// <summary>Orden obligatorio de §1.3: tokens → overrides → components (→ CSS por página).</summary>
    public static IReadOnlyList<string> StylesheetOrder { get; } =
        ["/css/tokens.css", "/css/bootstrap-overrides.css", "/css/components.css"];

    public static IReadOnlyList<string> RequiredFiles { get; } =
    [
        "css/tokens.css",
        "css/bootstrap-overrides.css",
        "css/components.css",
        "css/site.css",
        "js/site.js",
        "favicon.svg",
        "fonts/inter/files/inter-latin-wght-normal.woff2",
        "fonts/inter/files/inter-latin-ext-wght-normal.woff2",
        "fonts/inter/LICENSE", // A-013: la licencia OFL 1.1 acompaña a la fuente
        "lib/bootstrap/dist/css/bootstrap.min.css",
        "lib/bootstrap-icons/font/bootstrap-icons.min.css",
    ];
}

/// <summary>B1.4 · Los CSS, la fuente y los íconos existen; tokens.css tiene los colores de estado del catálogo.</summary>
public sealed class DesignAssetsCheck(IWebHostEnvironment environment) : IDevCheck
{
    public string Block => "B1.4";
    public string Name => "Archivos CSS y fuente";
    public string Description => "Comprueba que existan los CSS del sistema de diseño, Inter, Bootstrap Icons y el favicon, y que tokens.css tenga los colores de estado.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var files = environment.WebRootFileProvider;

        var missing = DesignAssets.RequiredFiles
            .Where(path => files.GetFileInfo(path) is not { Exists: true, Length: > 0 })
            .ToList();
        if (missing.Count > 0)
        {
            return DevCheckResult.Fail($"Faltan {missing.Count} archivos en wwwroot.", watch.Elapsed, string.Join("\n", missing));
        }

        var tokens = files.GetFileInfo("css/tokens.css");
        string css;
        await using (var stream = tokens.CreateReadStream())
        using (var reader = new StreamReader(stream))
        {
            css = await reader.ReadToEndAsync(ct);
        }

        var notInCss = DesignCatalog.OrderStatuses
            .SelectMany(s => new[] { s.LightFg, s.LightBg, s.DarkFg, s.DarkBg })
            .Where(hex => !css.Contains(hex, StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToList();
        watch.Stop();

        return notInCss.Count == 0
            ? DevCheckResult.Ok($"{DesignAssets.RequiredFiles.Count} archivos presentes; los 28 colores de estado coinciden con tokens.css.", watch.Elapsed)
            : DevCheckResult.Fail("tokens.css no coincide con DesignCatalog (colores de estado).", watch.Elapsed, string.Join(", ", notInCss));
    }
}

/// <summary>B1.4 · Todos los pares de texto/fondo del catálogo cumplen AA (4.5:1).</summary>
public sealed class DesignContrastCheck : IDevCheck
{
    public string Block => "B1.4";
    public string Name => "Contraste de colores";
    public string Description => "Calcula el contraste WCAG de los tokens y de los 7 estados de pedido en ambos temas (mínimo 4.5:1).";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var pairs = DesignCatalog.ContrastPairs;
        var failing = pairs.Where(p => !p.Passes).ToList();
        var min = pairs.MinBy(p => p.Ratio)!;
        watch.Stop();

        return Task.FromResult(failing.Count == 0
            ? DevCheckResult.Ok($"{pairs.Count} pares cumplen AA; el menor es {min.Ratio:0.00}:1 ({min.Name}, {min.Theme}).", watch.Elapsed)
            : DevCheckResult.Fail($"{failing.Count} pares no cumplen 4.5:1.", watch.Elapsed,
                string.Join("\n", failing.Select(p => $"{p.Name} ({p.Theme}): {p.Ratio:0.00}:1"))));
    }
}

/// <summary>
/// B1.4 · Pide la página pública por HTTP y valida el layout: script de tema antes de los estilos,
/// orden de los CSS, nav, aside y pie. Usa /dev/api/diseno/layout (misma vista que el Inicio).
/// </summary>
public sealed partial class LayoutThemeScriptCheck(
    IHttpClientFactory httpClientFactory,
    IHttpContextAccessor httpContextAccessor,
    IServer server,
    IWebHostEnvironment environment) : IDevCheck
{
    public const string ProbePath = "/dev/api/diseno/layout";

    public string Block => "B1.4";
    public string Name => "Layout y script de tema";
    public string Description => "Lee la página pública y comprueba el script de tema antes de los CSS, el orden tokens → overrides → components, y que nav, aside y pie estén presentes.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var request = httpContextAccessor.HttpContext?.Request;
        if (request is null)
        {
            return DevCheckResult.Warning("Sin petición HTTP en curso: no se puede calcular la dirección de la app.", watch.Elapsed);
        }

        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var baseUrl = DevApiEndpointCheck.FindHttpAddress(addresses) ?? $"{request.Scheme}://{request.Host}";
        var url = $"{baseUrl.TrimEnd('/')}{request.PathBase}{ProbePath}";
        var client = httpClientFactory.CreateClient(DevServiceCollectionExtensions.SelfHttpClientName);

        string html;
        try
        {
            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                return DevCheckResult.Fail($"GET {url} respondió {(int)response.StatusCode}.", watch.Elapsed);
            }

            html = await response.Content.ReadAsStringAsync(ct);
        }
        catch (HttpRequestException ex)
        {
            return DevCheckResult.Fail($"No se pudo leer {url}.", watch.Elapsed, ex.InnerException?.Message ?? ex.Message);
        }

        var problems = Validate(html, path => environment.WebRootFileProvider.GetFileInfo(path.TrimStart('/')).Exists);
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok("Script de tema antes de los CSS; orden tokens → overrides → components; nav, aside y pie presentes.", watch.Elapsed, url)
            : DevCheckResult.Fail($"{problems.Count} problemas en el layout.", watch.Elapsed, string.Join("\n", problems));
    }

    /// <summary>Valida el HTML del layout público. Público para las pruebas unitarias.</summary>
    public static List<string> Validate(string html, Func<string, bool> fileExists)
    {
        var problems = new List<string>();

        var themeScript = html.IndexOf("data-av-theme-script", StringComparison.Ordinal);
        var firstStylesheet = html.IndexOf("rel=\"stylesheet\"", StringComparison.Ordinal);
        if (themeScript < 0)
        {
            problems.Add("Falta el script de tema (data-av-theme-script).");
        }
        else if (firstStylesheet >= 0 && themeScript > firstStylesheet)
        {
            problems.Add("El script de tema va después de un CSS: habría parpadeo al recargar en oscuro.");
        }

        if (!html.Contains("localStorage.getItem('av-theme')", StringComparison.Ordinal))
        {
            problems.Add("El script de tema no lee localStorage 'av-theme'.");
        }

        var hrefs = StylesheetRegex().Matches(html).Select(m => m.Groups["href"].Value.Split('?')[0]).ToList();
        var positions = DesignAssets.StylesheetOrder.Select(css => hrefs.IndexOf(css)).ToList();
        for (var i = 0; i < positions.Count; i++)
        {
            if (positions[i] < 0) problems.Add($"Falta {DesignAssets.StylesheetOrder[i]} en el layout.");
        }

        if (positions.All(p => p >= 0) && !positions.SequenceEqual(positions.Order()))
        {
            problems.Add("Los CSS no van en el orden tokens → bootstrap-overrides → components.");
        }

        foreach (var href in hrefs.Where(h => h.StartsWith('/') && !h.EndsWith(".styles.css", StringComparison.Ordinal)))
        {
            if (!fileExists(href)) problems.Add($"El layout enlaza {href}, que no existe.");
        }

        foreach (var (marker, text) in new[]
        {
            ("data-av-nav", "la barra de navegación"),
            ("data-av-aside", "el aside"),
            ("class=\"av-footer\"", "el pie"),
            ("data-av-theme-menu", "el selector de tema"),
            ("data-av-cart", "el indicador del carrito"),
        })
        {
            if (!html.Contains(marker, StringComparison.Ordinal)) problems.Add($"Falta {text} ({marker}).");
        }

        return problems;
    }

    [GeneratedRegex("<link[^>]*rel=\"stylesheet\"[^>]*href=\"(?<href>[^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex StylesheetRegex();
}
