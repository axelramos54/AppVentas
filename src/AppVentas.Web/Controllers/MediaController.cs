using AppVentas.Web.Infrastructure.Catalog;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace AppVentas.Web.Controllers;

/// <summary>
/// Imágenes del catálogo guardadas fuera de wwwroot (F2/B2.1): /media/catalogo/{tipo}/{id}-{token}-{ancho}.webp.
/// Públicas y con caché larga: cada subida usa un token nuevo, así que la URL nunca cambia de contenido.
/// </summary>
[Route("media/catalogo")]
public sealed class MediaController(ICatalogImageService images, IOptions<CatalogOptions> options) : Controller
{
    [HttpGet("{kind}/{file}")]
    public IActionResult CatalogImage(string kind, string file)
    {
        // file = "{id}-{token}-{ancho}.webp"
        if (!file.EndsWith(".webp", StringComparison.Ordinal)) return NotFound();
        var name = file[..^".webp".Length];
        var dash = name.LastIndexOf('-');
        if (dash <= 0 || !int.TryParse(name[(dash + 1)..], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var width))
        {
            return NotFound();
        }

        var path = images.PhysicalPath($"{kind}/{name[..dash]}", width);
        if (path is null || !System.IO.File.Exists(path)) return NotFound();

        var days = Math.Max(0, options.Value.Images.BrowserCacheDays);
        Response.Headers[HeaderNames.CacheControl] = $"public, max-age={days * 86400}, immutable";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        return PhysicalFile(path, "image/webp");
    }
}
