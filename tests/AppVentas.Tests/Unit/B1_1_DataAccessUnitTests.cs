using AppVentas.Web.Data;
using AppVentas.Web.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace AppVentas.Tests.Unit;

// F1/B1.1 · Pruebas sin BD: configuración de la fábrica y tipo Result.
public class B1_1_DataAccessUnitTests
{
    [Fact]
    public async Task OpenAsync_SinCadenaDeConexion_LanzaConMensajeClaroAlAbrir()
    {
        var config = new ConfigurationBuilder().Build();
        var factory = new SqlConnectionFactory(config); // Crear la fábrica no falla (corrección B1.1).

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => factory.OpenAsync(CancellationToken.None));

        Assert.Contains("ConnectionStrings:AppVentas", ex.Message);
    }

    [Fact]
    public async Task CheckAsync_SinCadenaDeConexion_ReportaNoSaludableSinLanzar()
    {
        var factory = new SqlConnectionFactory(new ConfigurationBuilder().Build());
        var health = new AppVentas.Web.Services.DatabaseHealthService(
            new AppVentas.Web.Data.Repositories.SystemRepository(factory),
            factory,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AppVentas.Web.Services.DatabaseHealthService>.Instance);

        var report = await health.CheckAsync(CancellationToken.None);

        Assert.False(report.IsHealthy);
        Assert.Contains("Falta la cadena de conexión", report.Message);
    }

    [Theory]
    [InlineData(50001, true)]
    [InlineData(50005, true)]
    [InlineData(50000, false)]
    [InlineData(50006, false)]
    [InlineData(2627, false)]
    public void IsBusinessCode_Numero_IdentificaRango50001a50005(int number, bool expected)
    {
        Assert.Equal(expected, BusinessErrors.IsBusinessCode(number));
    }

    [Fact]
    public void Failure_SinMensaje_UsaMensajeEnEspanolPorDefecto()
    {
        var result = Result<int>.Failure(BusinessErrorCode.NotFound);

        Assert.True(result.IsFailure);
        Assert.Equal("No encontramos lo que buscas.", result.Message);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}

// Corrección B1.1 (en B1.2): diagnóstico del destino de la conexión, sin credenciales.
public class B1_1_ConnectionTargetTests
{
    private static SqlConnectionFactory Factory(string? connectionString) =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:AppVentas"] = connectionString })
            .Build());

    [Fact]
    public void DescribeTarget_CadenaConUsuarioYClave_MuestraSoloServidorYBd()
    {
        var text = Factory(@"Server=.\SQLEXPRESS;Database=AppVentas;User ID=u;Password=secreta;").DescribeTarget();

        Assert.Equal(@"servidor .\SQLEXPRESS · BD AppVentas", text);
        Assert.DoesNotContain("secreta", text);
    }

    [Fact]
    public void DescribeTarget_SinDatabase_AvisaQueUsaLaBdPorDefecto()
    {
        var text = Factory(@"Server=.\SQLEXPRESS;Trusted_Connection=True;").DescribeTarget();

        Assert.Contains("sin Database", text);
    }

    [Fact]
    public void DescribeTarget_SinCadena_LoIndica()
    {
        Assert.Equal("sin cadena de conexión", Factory("").DescribeTarget());
    }
}
