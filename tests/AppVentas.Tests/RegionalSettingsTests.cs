using System.Globalization;

namespace AppVentas.Tests;

// F0/B0.3 · Verifica que el entorno resuelve la cultura y la zona horaria del proyecto.
public class RegionalSettingsTests
{
    [Fact]
    public void FindSystemTimeZoneById_MexicoCity_SeResuelve()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");

        Assert.NotNull(zone);
    }

    [Fact]
    public void ToString_MonedaEsMx_FormateaConSignoYComas()
    {
        var culture = new CultureInfo("es-MX");

        var text = 1234m.ToString("C", culture);

        Assert.Equal("$1,234.00", text);
    }
}
