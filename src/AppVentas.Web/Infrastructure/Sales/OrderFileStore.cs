using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AppVentas.Web.Infrastructure.Catalog;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Archivos de los pedidos (sección "OrderFiles"). F3/B3.4, decisiones 1A y 2A.</summary>
public sealed class OrderFileOptions
{
    public const string SectionName = "OrderFiles";

    /// <summary>Subcarpeta de Storage:RootPath (fuera de wwwroot).</summary>
    public string Folder { get; set; } = "pedidos";

    /// <summary>Comprobante: imagen o PDF (1A).</summary>
    public long ReceiptMaxBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Entrega de tipo archivo (2A): se escribe directo a disco, sin cargarla completa en memoria.</summary>
    public long DeliveryMaxBytes { get; set; } = 25 * 1024 * 1024;

    /// <summary>Límite de píxeles de un comprobante en imagen (protege los 256 MB de RAM del hosting).</summary>
    public long ReceiptMaxPixels { get; set; } = 24_000_000;

    /// <summary>Ancho máximo con que se guarda un comprobante en imagen (se lee bien y pesa poco).</summary>
    public int ReceiptMaxWidth { get; set; } = 2000;

    public int ReceiptQuality { get; set; } = 85;
}

/// <summary>Archivo guardado: ruta lógica (la que va a la BD), nombre original, tipo y tamaño.</summary>
public sealed record StoredOrderFile(string Path, string? OriginalName, string ContentType, int SizeBytes);

public interface IOrderFileStore
{
    /// <summary>Comprobante (1A): JPG, PNG o WebP (se vuelve a guardar como WebP, sin metadatos) o PDF validado.</summary>
    Task<Result<StoredOrderFile>> SaveReceiptAsync(Stream content, string? fileName, CancellationToken ct);

    /// <summary>Entrega (2A): cualquier tipo, hasta DeliveryMaxBytes, copiada por partes a disco.</summary>
    Task<Result<StoredOrderFile>> SaveDeliveryAsync(Stream content, string? fileName, CancellationToken ct);

    /// <summary>Ruta física de una ruta lógica válida que existe; null en otro caso.</summary>
    string? PhysicalPath(string? logicalPath);

    /// <summary>Borra un archivo (por ejemplo, si la BD rechazó el registro). No falla si no existe.</summary>
    void Delete(string? logicalPath);
}

/// <summary>
/// Guarda comprobantes y entregas en {Storage:RootPath}/pedidos/{comprobantes|entregas}/AAAAMM/{aleatorio}.{ext}.
/// El tipo se decide por el contenido, nunca por la extensión. Nada de esto se sirve como archivo estático: solo el admin lo descarga (B3.4)
/// y el cliente, sus entregas (B3.6).
/// </summary>
public sealed partial class OrderFileStore(
    IOptions<OrderFileOptions> options,
    IConfiguration configuration,
    IWebHostEnvironment environment,
    TimeProvider clock,
    ILogger<OrderFileStore> logger) : IOrderFileStore
{
    public const string ReceiptsKind = "comprobantes";
    public const string DeliveriesKind = "entregas";

    private OrderFileOptions Settings => options.Value;

    public string RootFolder
    {
        get
        {
            var storageRoot = configuration["Storage:RootPath"];
            if (string.IsNullOrWhiteSpace(storageRoot)) storageRoot = "almacen";
            return Path.GetFullPath(Path.Combine(environment.ContentRootPath, storageRoot, Settings.Folder));
        }
    }

    public static string Megabytes(long bytes) => $"{bytes / (1024 * 1024.0):0.#} MB";

    /// <summary>"jpeg", "png", "webp" o "pdf" según los primeros bytes; null si no es ninguno.</summary>
    public static string? DetectReceiptFormat(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 5 && head[..5].SequenceEqual("%PDF-"u8)) return "pdf";
        return CatalogImageService.DetectFormat(head)?.ToLowerInvariant();
    }

    public async Task<Result<StoredOrderFile>> SaveReceiptAsync(Stream content, string? fileName, CancellationToken ct)
    {
        var read = await ReadLimitedAsync(content, Settings.ReceiptMaxBytes, ct);
        if (read is null) return Invalid($"El comprobante pesa más de {Megabytes(Settings.ReceiptMaxBytes)}.");
        if (read.Length == 0) return Invalid("El archivo está vacío.");

        var format = DetectReceiptFormat(read);
        if (format is null) return Invalid("El comprobante debe ser una imagen (JPG, PNG o WebP) o un PDF.");

        if (format == "pdf")
        {
            // Un PDF válido termina con %%EOF (se tolera basura al final, como hacen los lectores).
            var tail = read.AsSpan(Math.Max(0, read.Length - 1024));
            if (tail.IndexOf("%%EOF"u8) < 0) return Invalid("El PDF está incompleto o dañado.");
            return await WriteAsync(ReceiptsKind, "pdf", read, fileName, "application/pdf", ct);
        }

        var webp = ToWebp(read);
        if (webp.IsFailure) return Result<StoredOrderFile>.Failure(webp.Code, webp.Message, webp.Detail);
        return await WriteAsync(ReceiptsKind, "webp", webp.Value, fileName, "image/webp", ct);
    }

    public async Task<Result<StoredOrderFile>> SaveDeliveryAsync(Stream content, string? fileName, CancellationToken ct)
    {
        var folder = MonthFolder();
        var ext = SafeExtension(fileName);
        var name = NewName(ext);
        var physical = Path.Combine(RootFolder, DeliveriesKind, folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(physical)!);

        long total = 0;
        try
        {
            await using (var file = new FileStream(physical, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                int n;
                while ((n = await content.ReadAsync(buffer, ct)) > 0)
                {
                    total += n;
                    if (total > Settings.DeliveryMaxBytes) break;
                    await file.WriteAsync(buffer.AsMemory(0, n), ct);
                }
            }

            if (total > Settings.DeliveryMaxBytes)
            {
                TryDelete(physical);
                return Invalid($"El archivo pesa más de {Megabytes(Settings.DeliveryMaxBytes)}. Para algo más grande usa un enlace externo.");
            }

            if (total == 0)
            {
                TryDelete(physical);
                return Invalid("El archivo está vacío.");
            }
        }
        catch
        {
            TryDelete(physical);
            throw;
        }

        return Result<StoredOrderFile>.Success(new StoredOrderFile($"{DeliveriesKind}/{folder}/{name}", CleanName(fileName), "application/octet-stream", (int)total));
    }

    public string? PhysicalPath(string? logicalPath)
    {
        if (string.IsNullOrEmpty(logicalPath) || !LogicalPathRegex().IsMatch(logicalPath)) return null;
        var path = Path.Combine(RootFolder, logicalPath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path) ? path : null;
    }

    public void Delete(string? logicalPath)
    {
        var path = PhysicalPath(logicalPath);
        if (path is not null) TryDelete(path);
    }

    /// <summary>Nombre del archivo para descargar: el original sin rutas ni caracteres raros, o uno genérico.</summary>
    public static string? CleanName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var name = Path.GetFileName(fileName.Replace('\\', '/').Split('/')[^1]).Trim();
        name = new string(name.Where(c => !char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?')).ToArray());
        if (name.Length == 0) return null;
        return name.Length <= 200 ? name : name[..(200 - Path.GetExtension(name).Length)] + Path.GetExtension(name);
    }

    /// <summary>Rutas lógicas válidas (sin "..", sin otras carpetas).</summary>
    [GeneratedRegex("^(comprobantes|entregas)/[0-9]{6}/[0-9a-f]{32}(\\.[a-z0-9]{1,10})?$")]
    public static partial Regex LogicalPathRegex();

    private Result<byte[]> ToWebp(byte[] content)
    {
        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null) return Result<byte[]>.Failure(BusinessErrorCode.InvalidData, "La imagen está dañada o no se puede leer.");
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if ((long)width * height > Settings.ReceiptMaxPixels)
            return Result<byte[]>.Failure(BusinessErrorCode.InvalidData, $"La imagen es demasiado grande ({width} × {height} px).");

        // Decodificación reducida cuando el formato lo permite (menos memoria), sin bajar del ancho máximo.
        var rotated = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var decodeSize = new SKSizeI(width, height);
        foreach (var scale in new[] { 0.125f, 0.25f, 0.5f })
        {
            var size = codec.GetScaledDimensions(scale);
            if (size.Width >= 1 && size.Height >= 1 && (rotated ? size.Height : size.Width) >= Math.Min(Settings.ReceiptMaxWidth, rotated ? height : width))
            {
                decodeSize = size;
                break;
            }
        }

        var info = new SKImageInfo(decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        var status = codec.GetPixels(info, decoded.GetPixels());
        if (status is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            return Result<byte[]>.Failure(BusinessErrorCode.InvalidData, "La imagen está dañada o no se puede leer.");

        using var oriented = CatalogImageService.Orient(decoded, codec.EncodedOrigin);
        var w = Math.Min(Settings.ReceiptMaxWidth, oriented.Width);
        var h = Math.Max(1, (int)Math.Round(oriented.Height * (w / (double)oriented.Width)));
        using var resized = w == oriented.Width ? oriented.Copy()
            : oriented.Resize(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul), new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (resized is null) return Result<byte[]>.Failure(BusinessErrorCode.InvalidData, "No se pudo procesar la imagen.");
        // Volver a codificar descarta los metadatos (ubicación, cámara…).
        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, Math.Clamp(Settings.ReceiptQuality, 1, 100));
        return encoded is null
            ? Result<byte[]>.Failure(BusinessErrorCode.InvalidData, "No se pudo convertir la imagen.")
            : Result<byte[]>.Success(encoded.ToArray());
    }

    private async Task<Result<StoredOrderFile>> WriteAsync(string kind, string ext, byte[] bytes, string? fileName, string contentType, CancellationToken ct)
    {
        var folder = MonthFolder();
        var name = NewName("." + ext);
        var physical = Path.Combine(RootFolder, kind, folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(physical)!);
        await File.WriteAllBytesAsync(physical, bytes, ct);
        return Result<StoredOrderFile>.Success(new StoredOrderFile($"{kind}/{folder}/{name}", CleanName(fileName), contentType, bytes.Length));
    }

    /// <summary>Lee hasta max bytes; null si el contenido es más grande.</summary>
    private static async Task<byte[]?> ReadLimitedAsync(Stream content, long max, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = await content.ReadAsync(chunk, ct)) > 0)
        {
            buffer.Write(chunk, 0, n);
            if (buffer.Length > max) return null;
        }

        return buffer.ToArray();
    }

    private string MonthFolder() => clock.GetUtcNow().ToString("yyyyMM", System.Globalization.CultureInfo.InvariantCulture);

    private static string NewName(string ext) => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)) + ext;

    /// <summary>Extensión del nombre original solo si es segura (letras y números); se guarda para descargar con el tipo correcto.</summary>
    private static string SafeExtension(string? fileName)
    {
        var ext = Path.GetExtension(CleanName(fileName) ?? "").ToLowerInvariant();
        return ext.Length is > 1 and <= 11 && ext[1..].All(char.IsAsciiLetterOrDigit) ? ext : "";
    }

    private void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "No se pudo borrar el archivo {File}.", path);
        }
    }

    private static Result<StoredOrderFile> Invalid(string message) => Result<StoredOrderFile>.Failure(BusinessErrorCode.InvalidData, message, message);
}
