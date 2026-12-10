using AppVentas.Web.Infrastructure.Design;
using AppVentas.Web.Infrastructure.DevChecks;

namespace AppVentas.Tests.Unit;

// F1/B1.4 · Contraste WCAG, catálogo de estados y validación del layout.
public class B1_4_DesignUnitTests
{
    [Theory]
    [InlineData("#FFFFFF", "#000000", 21.0)]
    [InlineData("#000000", "#FFFFFF", 21.0)]
    [InlineData("#FFFFFF", "#FFFFFF", 1.0)]
    [InlineData("#FFFFFF", "#C8432F", 4.88)]
    [InlineData("#1D1D1F", "#FF6F61", 6.17)]
    [InlineData("#FFF", "#000", 21.0)]
    public void Contrast_Ratio_CoincideConWcag(string fg, string bg, double expected)
    {
        Assert.Equal(expected, Contrast.Ratio(fg, bg), 2);
    }

    [Theory]
    [InlineData("coral")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    public void Contrast_ColorInvalido_LanzaFormatException(string hex)
    {
        Assert.Throws<FormatException>(() => Contrast.Ratio(hex, "#FFFFFF"));
    }

    [Fact]
    public void ContrastPairs_TodosCumplenAA()
    {
        Assert.All(DesignCatalog.ContrastPairs, p => Assert.True(p.Passes, $"{p.Name} ({p.Theme}): {p.Ratio}:1"));
        Assert.Equal(13 + 7 * 2, DesignCatalog.ContrastPairs.Count);
    }

    [Fact]
    public void CoralClaroSobreBlanco_NoSeUsaComoTexto_PeroElCoralOscuroSi()
    {
        // §1.4: #FF6F61 sobre blanco no llega a 4.5 → nunca es texto en modo claro.
        Assert.True(Contrast.Ratio("#FF6F61", "#FFFFFF") < 4.5);
        Assert.DoesNotContain(DesignCatalog.ContrastPairs, p => p.Foreground == "#FF6F61" && p.Background == "#FFFFFF");
    }

    [Fact]
    public void OrderStatuses_SonLosSieteEstadosConCodigosEIconosUnicos()
    {
        var statuses = DesignCatalog.OrderStatuses;

        Assert.Equal(
            ["Pendiente de pago", "Comprobante recibido", "Por realizar", "Enviada", "Terminada", "Rechazada", "Cancelada"],
            statuses.Select(s => s.Label));
        Assert.Equal(7, statuses.Select(s => s.Code).Distinct().Count());
        Assert.Equal(7, statuses.Select(s => s.Modifier).Distinct().Count());
        Assert.Equal(7, statuses.Select(s => s.Icon).Distinct().Count());
        Assert.All(statuses, s => Assert.StartsWith("av-status av-status--", s.CssClass));
    }

    [Theory]
    [InlineData("Sent", "Enviada")]
    [InlineData("sent", "Enviada")]
    [InlineData("PENDINGPAYMENT", "Pendiente de pago")]
    public void FindStatus_IgnoraMayusculas(string code, string label)
    {
        Assert.Equal(label, DesignCatalog.FindStatus(code)?.Label);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    public void FindStatus_CodigoDesconocido_DevuelveNull(string? code)
    {
        Assert.Null(DesignCatalog.FindStatus(code));
    }

    // ----- Validación del layout (check «Layout y script de tema») -----

    private const string GoodHtml = """
        <html><head>
        <script data-av-theme-script>var s = localStorage.getItem('av-theme');</script>
        <link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css" />
        <link rel="stylesheet" href="/css/tokens.css?v=abc" />
        <link rel="stylesheet" href="/css/bootstrap-overrides.css?v=abc" />
        <link rel="stylesheet" href="/css/components.css?v=abc" />
        <link rel="stylesheet" href="/AppVentas.Web.styles.css?v=abc" />
        </head><body>
        <header data-av-nav><div data-av-theme-menu></div><a data-av-cart></a></header>
        <aside data-av-aside></aside><footer class="av-footer"></footer>
        </body></html>
        """;

    private static bool AllExist(string _) => true;

    [Fact]
    public void ValidateLayout_HtmlCorrecto_SinProblemas()
    {
        Assert.Empty(LayoutThemeScriptCheck.Validate(GoodHtml, AllExist));
    }

    [Fact]
    public void ValidateLayout_ScriptDespuesDeLosCss_Falla()
    {
        var html = GoodHtml.Replace("<script data-av-theme-script>var s = localStorage.getItem('av-theme');</script>", "")
            .Replace("</head>", "<script data-av-theme-script>localStorage.getItem('av-theme')</script></head>");

        Assert.Contains(LayoutThemeScriptCheck.Validate(html, AllExist), p => p.Contains("parpadeo"));
    }

    [Fact]
    public void ValidateLayout_SinScriptDeTema_Falla()
    {
        var html = GoodHtml.Replace("data-av-theme-script", "data-otro");

        Assert.Contains(LayoutThemeScriptCheck.Validate(html, AllExist), p => p.Contains("Falta el script de tema"));
    }

    [Fact]
    public void ValidateLayout_OrdenDeCssIncorrecto_Falla()
    {
        var html = GoodHtml
            .Replace("/css/tokens.css?v=abc", "/css/TEMP")
            .Replace("/css/components.css?v=abc", "/css/tokens.css")
            .Replace("/css/TEMP", "/css/components.css");

        Assert.Contains(LayoutThemeScriptCheck.Validate(html, AllExist), p => p.Contains("orden"));
    }

    [Fact]
    public void ValidateLayout_FaltanAsideYCss_ReportaCadaUno()
    {
        var html = GoodHtml.Replace("data-av-aside", "").Replace("""<link rel="stylesheet" href="/css/components.css?v=abc" />""", "");

        var problems = LayoutThemeScriptCheck.Validate(html, AllExist);

        Assert.Contains(problems, p => p.Contains("components.css"));
        Assert.Contains(problems, p => p.Contains("aside"));
    }

    [Fact]
    public void ValidateLayout_CssEnlazadoQueNoExiste_Falla()
    {
        var problems = LayoutThemeScriptCheck.Validate(GoodHtml, path => path != "/css/components.css");

        var problem = Assert.Single(problems);
        Assert.Contains("/css/components.css", problem);
    }
}
