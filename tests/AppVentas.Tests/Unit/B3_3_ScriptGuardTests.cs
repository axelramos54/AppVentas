using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace AppVentas.Tests.Unit;

// F3/B3.3 · La protección de versión de los consolidados 01–03 debe nombrar el último incremental de scripts_db/historial/
// (si no, una BD al día se tomaría por vieja, o una vieja pasaría como al día).
public partial class B3_3_ScriptGuardTests
{
    [GeneratedRegex(@"WHERE Id = N'([^']+)'")]
    private static partial Regex GuardIdRegex();

    /// <summary>Desde la ruta de este archivo fuente: no depende de dónde se compilen las pruebas.</summary>
    private static string ScriptsFolder([CallerFilePath] string source = "")
    {
        var dir = new FileInfo(source).Directory;
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AppVentas.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "scripts_db");
    }

    [Theory]
    [InlineData("01_base_de_datos.sql")]
    [InlineData("02_procedimientos.sql")]
    [InlineData("03_datos_iniciales.sql")]
    public void Proteccion_NombraElUltimoIncrementalYSeApagaAlFinal(string script)
    {
        var folder = ScriptsFolder();
        var latest = Directory.GetFiles(Path.Combine(folder, "historial"), "*.sql").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal).Last();
        var text = File.ReadAllText(Path.Combine(folder, script));
        var guard = text[..text.IndexOf("SET NOEXEC ON;", StringComparison.Ordinal)];
        var ending = text[text.LastIndexOf("SET NOEXEC OFF;", StringComparison.Ordinal)..];

        Assert.Contains("Protección de versión", guard);
        Assert.Equal([latest], GuardIdRegex().Matches(guard).Select(m => m.Groups[1].Value));
        Assert.Equal([latest], GuardIdRegex().Matches(ending).Select(m => m.Groups[1].Value));
        Assert.Equal(1, Regex.Count(text, "SET NOEXEC ON;"));
    }
}
