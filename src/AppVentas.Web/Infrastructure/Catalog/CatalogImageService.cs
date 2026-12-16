using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>Configuración del catálogo (sección "Catalog"). F2/B2.1.</summary>
public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    /// <summary>Minutos de caché de categorías, atributos y botones (se invalida al guardar).</summary>
    public int CacheMinutes { get; set; } = 10;

    public CatalogImageOptions Images { get; set; } = new();
}

/// <summary>Imágenes del catálogo (decisión 5B): validar, orientar y convertir a WebP en varios anchos.</summary>
public sealed class CatalogImageOptions
{
    /// <summary>Subcarpeta de Storage:RootPath (fuera de wwwroot).</summary>
    public string Folder { get; set; } = "catalogo";

    /// <summary>Tamaño máximo del archivo subido.</summary>
    public long MaxBytes { get; set; } = 2 * 1024 * 1024;

    /// <summary>Límite de píxeles de la imagen original (protege los 256 MB de RAM del hosting).</summary>
    public long MaxPixels { get; set; } = 12_000_000;

    /// <summary>Anchos generados: tarjeta y detalle. Nunca se agranda una imagen más chica.</summary>
    public int[] Widths { get; set; } = [480, 1200];

    /// <summary>Calidad WebP (1–100).</summary>
    public int Quality { get; set; } = 80;

    /// <summary>Días de caché en el navegador (las rutas cambian en cada subida).</summary>
    public int BrowserCacheDays { get; set; } = 30;
}

/// <summary>Una variante generada: ancho real y bytes WebP.</summary>
public sealed record ImageVariant(int TargetWidth, int Width, int Height, byte[] Bytes);

/// <summary>Resultado del procesamiento en memoria (sin disco).</summary>
public sealed record ProcessedImage(string SourceFormat, int SourceWidth, int SourceHeight, IReadOnlyList<ImageVariant> Variants);

public interface ICatalogImageService
{
    /// <summary>Valida y convierte en memoria. No toca el disco.</summary>
    Result<ProcessedImage> Process(byte[] content);

    /// <summary>Lee el archivo subido (≤ MaxBytes), lo procesa y guarda las variantes. Devuelve la ruta lógica.</summary>
    Task<Result<string>> SaveAsync(Stream content, string kind, int ownerId, CancellationToken ct);

    /// <summary>Borra los archivos de una ruta lógica (no falla si no existen).</summary>
    void Delete(string? imagePath);

    /// <summary>Ruta física de una variante, o null si la ruta o el ancho no son válidos.</summary>
    string? PhysicalPath(string imagePath, int width);
}

/// <summary>
/// Imágenes del catálogo con SkiaSharp (aprobado en B2.1). Ruta lógica: "{tipo}/{id}-{token}";
/// archivos: {Storage:RootPath}/{Folder}/{tipo}/{id}-{token}-{ancho}.webp. El original no se guarda.
/// </summary>
public sealed partial class CatalogImageService(
    IOptions<CatalogOptions> options,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    ILogger<CatalogImageService> logger) : ICatalogImageService
{
    public const string ItemsKind = "elementos";
    public const string CategoriesKind = "categorias";

    private CatalogImageOptions Settings => options.Value.Images;

    public string RootFolder
    {
        get
        {
            var storageRoot = configuration["Storage:RootPath"];
            if (string.IsNullOrWhiteSpace(storageRoot)) storageRoot = "almacen";
            return Path.GetFullPath(Path.Combine(environment.ContentRootPath, storageRoot, Settings.Folder));
        }
    }

    /// <summary>URL pública de una variante (MediaController).</summary>
    public static string Url(string imagePath, int width) => $"/media/catalogo/{imagePath}-{width}.webp";

    public static string? DetectFormat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return "JPEG";
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "PNG";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return "WebP";
        return null;
    }

    public Result<ProcessedImage> Process(byte[] content)
    {
        if (content.Length == 0) return Invalid("El archivo está vacío.");
        if (content.Length > Settings.MaxBytes) return Invalid($"La imagen pesa más de {Settings.MaxBytes / (1024 * 1024.0):0.#} MB.");
        var format = DetectFormat(content);
        if (format is null) return Invalid("Solo se aceptan imágenes JPG, PNG o WebP.");

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null) return Invalid("La imagen está dañada o no se puede leer.");

        var expected = format switch { "JPEG" => SKEncodedImageFormat.Jpeg, "PNG" => SKEncodedImageFormat.Png, _ => SKEncodedImageFormat.Webp };
        if (codec.EncodedFormat != expected) return Invalid("El contenido no coincide con el tipo de imagen.");

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if ((long)width * height > Settings.MaxPixels) return Invalid($"La imagen es demasiado grande ({width} × {height} px).");

        // Decodificación reducida cuando el formato lo permite (JPEG: 1/2, 1/4, 1/8): menos memoria.
        var maxWidth = Settings.Widths.DefaultIfEmpty(1200).Max();
        var rotated = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var displayWidth = rotated ? height : width;
        // La escala más pequeña que el códec soporte y que no quede por debajo del ancho mayor pedido.
        var needed = Math.Min(maxWidth, displayWidth);
        var decodeSize = new SKSizeI(width, height);
        foreach (var scale in new[] { 0.125f, 0.25f, 0.5f })
        {
            var size = codec.GetScaledDimensions(scale);
            if (size.Width >= 1 && size.Height >= 1 && (rotated ? size.Height : size.Width) >= needed)
            {
                decodeSize = size;
                break;
            }
        }
        var info = new SKImageInfo(decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul);

        using var decoded = new SKBitmap(info);
        var status = codec.GetPixels(info, decoded.GetPixels());
        if (status is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return Invalid("La imagen está dañada o no se puede leer.");
        }

        using var oriented = Orient(decoded, codec.EncodedOrigin);
        var variants = new List<ImageVariant>();
        foreach (var target in Settings.Widths.Distinct().Order())
        {
            var w = Math.Min(target, oriented.Width);
            var h = Math.Max(1, (int)Math.Round(oriented.Height * (w / (double)oriented.Width)));
            using var resized = w == oriented.Width ? oriented.Copy() : oriented.Resize(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul),
                new SKSamplingOptions(SKCubicResampler.Mitchell));
            if (resized is null) return Invalid("No se pudo redimensionar la imagen.");
            using var image = SKImage.FromBitmap(resized);
            using var encoded = image.Encode(SKEncodedImageFormat.Webp, Math.Clamp(Settings.Quality, 1, 100));
            if (encoded is null) return Invalid("No se pudo convertir la imagen a WebP.");
            variants.Add(new ImageVariant(target, w, h, encoded.ToArray()));
        }

        return Result<ProcessedImage>.Success(new ProcessedImage(format, displayWidth, rotated ? width : height, variants));
    }

    public async Task<Result<string>> SaveAsync(Stream content, string kind, int ownerId, CancellationToken ct)
    {
        if (kind is not (ItemsKind or CategoriesKind)) throw new ArgumentOutOfRangeException(nameof(kind));

        // Lee como máximo MaxBytes + 1 para detectar archivos demasiado grandes sin cargarlos completos.
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > Settings.MaxBytes)
            {
                return Result<string>.Failure(BusinessErrorCode.InvalidData, $"La imagen pesa más de {Settings.MaxBytes / (1024 * 1024.0):0.#} MB.");
            }
        }

        var processed = Process(buffer.ToArray());
        if (processed.IsFailure) return Result<string>.Failure(processed.Code, processed.Message, processed.Detail);

        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4));
        var imagePath = $"{kind}/{ownerId}-{token}";
        var folder = Path.Combine(RootFolder, kind);
        Directory.CreateDirectory(folder);
        foreach (var variant in processed.Value.Variants)
        {
            await File.WriteAllBytesAsync(PhysicalPath(imagePath, variant.TargetWidth)!, variant.Bytes, ct);
        }

        return Result<string>.Success(imagePath);
    }

    public void Delete(string? imagePath)
    {
        if (string.IsNullOrEmpty(imagePath) || !ImagePathRegex().IsMatch(imagePath)) return;
        foreach (var width in Settings.Widths)
        {
            var file = PhysicalPath(imagePath, width);
            try
            {
                if (file is not null && File.Exists(file)) File.Delete(file);
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "No se pudo borrar la imagen {File}.", file);
            }
        }
    }

    public string? PhysicalPath(string imagePath, int width)
    {
        if (!ImagePathRegex().IsMatch(imagePath) || !Settings.Widths.Contains(width)) return null;
        return Path.Combine(RootFolder, imagePath.Replace('/', Path.DirectorySeparatorChar) + $"-{width}.webp");
    }

    /// <summary>Rutas lógicas válidas: "elementos/12-ab12cd34" o "categorias/3-…" (sin "..", sin otras carpetas).</summary>
    [GeneratedRegex("^(elementos|categorias)/[0-9]{1,10}-[0-9a-f]{8}$")]
    public static partial Regex ImagePathRegex();

    /// <summary>Aplica la orientación EXIF para que la imagen quede derecha. También la usan los comprobantes (B3.4).</summary>
    internal static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return source.Copy();

        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (w, h) = swap ? (source.Height, source.Width) : (source.Width, source.Height);
        var result = new SKBitmap(new SKImageInfo(w, h, source.ColorType, source.AlphaType));
        using var canvas = new SKCanvas(result);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1, w / 2f, 0); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180, w / 2f, h / 2f); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1, 0, h / 2f); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.Translate(w, 0); canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(w, h); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, h); canvas.RotateDegrees(270); break;
        }

        using var sourceImage = SKImage.FromBitmap(source);
        canvas.DrawImage(sourceImage, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        return result;
    }

    private static Result<ProcessedImage> Invalid(string message) => Result<ProcessedImage>.Failure(BusinessErrorCode.InvalidData, message);
}
