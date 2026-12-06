using AppVentas.Web.Data;
using AppVentas.Web.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace AppVentas.Tests.Unit;

// F1/B1.1 · Pruebas sin BD: configuración de la fábrica y tipo Result.
public class B1_1_DataAccessUnitTests
{
    [Fact]
    public void SqlConnectionFactory_SinCadenaDeConexion_LanzaConMensajeClaro()
    {
        var config = new ConfigurationBuilder().Build();

        var ex = Assert.Throws<InvalidOperationException>(() => new SqlConnectionFactory(config));

        Assert.Contains("ConnectionStrings:AppVentas", ex.Message);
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
