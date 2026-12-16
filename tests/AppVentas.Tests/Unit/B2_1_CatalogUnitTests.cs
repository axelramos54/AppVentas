using System.Text;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace AppVentas.Tests.Unit;

// F2/B2.1 · Reglas del catálogo sin BD: slugs, configuración de botones e imágenes (SkiaSharp).
public class B2_1_CatalogUnitTests
{
    [Theory]
    [InlineData("Sombras de Ámbar", "sombras-de-ambar")]
    [InlineData("  Música  ", "musica")]
    [InlineData("Año Ñandú 2026!", "ano-nandu-2026")]
    [InlineData("C# & .NET -- Pro", "c-net-pro")]
    [InlineData("¿?", "")]
    public void Slug_From_GeneraMinusculasSinAcentosConGuiones(string text, string expected) =>
        Assert.Equal(expected, Slug.From(text));

    [Theory]
    [InlineData("ok-slug-1", true)]
    [InlineData("Mayus", false)]
    [InlineData("-inicio", false)]
    [InlineData("con espacio", false)]
    [InlineData("", false)]
    public void Slug_IsValid(string slug, bool expected) => Assert.Equal(expected, Slug.IsValid(slug));

    private static readonly CategoryAttributeDto[] Attributes =
    [
        new() { Key = "director", Label = "Director", DataType = "Text", IsFilterable = true, IsActive = true },
        new() { Key = "notes", Label = "Notas", DataType = "Text", IsFilterable = false, IsActive = true },
        new() { Key = "year", Label = "Año", DataType = "Year", IsActive = true },
    ];

    [Theory]
    [InlineData("Creator", "{\"attribute\":\"director\"}", true)]
    [InlineData("Creator", "{\"attribute\":\"notes\"}", false)]     // no filtrable
    [InlineData("Creator", null, false)]                             // falta el atributo
    [InlineData("Genre", "{\"attribute\":\"nope\"}", false)]
    [InlineData("New", null, true)]                                  // fecha de alta
    [InlineData("New", "{\"attribute\":\"year\"}", true)]
    [InlineData("New", "{\"attribute\":\"director\"}", false)]       // no es año ni número
    [InlineData("Recommend", "{\"count\":5}", true)]
    [InlineData("Recommend", "{\"count\":50}", false)]
    [InlineData("Popular", null, true)]
    [InlineData("Popular", "{\"count\":2}", false)]                  // no lleva configuración
    [InlineData("Collections", "{\"otra\":1}", false)]               // propiedad desconocida
    [InlineData("Format", "no es json", false)]
    public void ActionConfig_Validate_PorTipo(string type, string? json, bool valid) =>
        Assert.Equal(valid, ActionConfig.Validate(type, json, Attributes).Count == 0);

    [Fact]
    public void CatalogCodes_TienenLosNueveTipos() =>
        Assert.Equal(9, CatalogCodes.ActionTypes.All.Distinct().Count());

    [Fact]
    public void ItemPage_HasMore()
    {
        Assert.True(new ItemPage([], 1, 24, 48).HasMore);
        Assert.False(new ItemPage([], 2, 24, 48).HasMore);
    }

    /* ===== Imágenes ===== */

    private static CatalogImageService Images(Action<CatalogImageOptions>? configure = null)
    {
        var options = new CatalogOptions();
        configure?.Invoke(options.Images);
        var root = Path.Combine(Path.GetTempPath(), "AppVentas.Tests", Guid.NewGuid().ToString("N"));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:RootPath"] = root }).Build();
        return new CatalogImageService(Options.Create(options), configuration, new TestEnvironment(), NullLogger<CatalogImageService>.Instance);
    }

    [Fact]
    public void Process_Png_GeneraWebPEnDosAnchos()
    {
        var result = Images().Process(CatalogImageCheck.SamplePng(1600, 900));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("PNG", result.Value.SourceFormat);
        Assert.Equal([480, 1200], result.Value.Variants.Select(v => v.Width));
        Assert.Equal([270, 675], result.Value.Variants.Select(v => v.Height));
        Assert.All(result.Value.Variants, v => Assert.Equal("WebP", CatalogImageService.DetectFormat(v.Bytes)));
    }

    [Fact]
    public void Process_ImagenChica_NoSeAgranda()
    {
        var result = Images().Process(CatalogImageCheck.SamplePng(300, 200));

        Assert.True(result.IsSuccess, result.Message);
        Assert.All(result.Value.Variants, v => Assert.Equal(300, v.Width));
    }

    [Fact]
    public void Process_Jpeg_SeDecodificaReducido()
    {
        using var bitmap = new SKBitmap(3000, 2000);
        bitmap.Erase(new SKColor(0x40, 0x60, 0x80));
        using var image = SKImage.FromBitmap(bitmap);
        var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 85).ToArray();

        var result = Images().Process(jpeg);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("JPEG", result.Value.SourceFormat);
        Assert.Equal(1200, result.Value.Variants[^1].Width);
        Assert.Equal(800, result.Value.Variants[^1].Height);
    }

    [Theory]
    [InlineData("texto")]          // no es imagen
    [InlineData("GIF89a")]         // formato no admitido
    public void Process_RechazaLoQueNoEsJpgPngWebP(string content)
    {
        var result = Images().Process(Encoding.ASCII.GetBytes(content + new string('x', 64)));

        Assert.True(result.IsFailure);
        Assert.Equal(BusinessErrorCode.InvalidData, result.Code);
    }

    [Fact]
    public void Process_CabeceraJpegConContenidoRoto_SeRechaza()
    {
        var bytes = new byte[512];
        bytes[0] = 0xFF; bytes[1] = 0xD8; bytes[2] = 0xFF;

        Assert.True(Images().Process(bytes).IsFailure);
    }

    [Fact]
    public void Process_RespetaTamanoYPixelesMaximos()
    {
        var png = CatalogImageCheck.SamplePng(1600, 900);

        Assert.True(Images(o => o.MaxBytes = png.Length - 1).Process(png).IsFailure);
        Assert.True(Images(o => o.MaxPixels = 1_000_000).Process(png).IsFailure);
    }

    [Theory]
    [InlineData("elementos/12-ab12cd34", 480, true)]
    [InlineData("elementos/12-ab12cd34", 999, false)]          // ancho no configurado
    [InlineData("../secretos/12-ab12cd34", 480, false)]
    [InlineData("elementos/12-AB12CD34", 480, false)]
    [InlineData("otros/12-ab12cd34", 480, false)]
    public void PhysicalPath_SoloRutasValidas(string path, int width, bool valid) =>
        Assert.Equal(valid, Images().PhysicalPath(path, width) is not null);

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "AppVentas.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Development";
    }
}
