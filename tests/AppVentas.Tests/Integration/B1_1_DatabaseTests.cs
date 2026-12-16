using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.DevChecks;

namespace AppVentas.Tests.Integration;

// F1/B1.1 · Conexión, SPs de sistema, SchemaVersions, traducción de errores de negocio y checks.
[Collection(DatabaseCollection.Name)]
public class B1_1_DatabaseTests(TestDatabaseFixture db)
{
    [Fact]
    public async Task OpenAsync_CadenaDePruebas_AbreConexionAAppVentasTest()
    {
        await using var connection = await db.ConnectionFactory.OpenAsync(CancellationToken.None);

        Assert.Equal(System.Data.ConnectionState.Open, connection.State);
        Assert.Equal(TestDatabaseFixture.ExpectedDatabaseName, connection.Database);
    }

    [Fact]
    public async Task PingAsync_BdDePruebas_DevuelveNombreYVersion2025()
    {
        var result = await db.CreateSystemRepository().PingAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        var ping = Assert.IsType<AppVentas.Web.Models.Dtos.DatabasePingDto>(result.Value);
        Assert.Equal(TestDatabaseFixture.ExpectedDatabaseName, ping.DatabaseName);
        Assert.StartsWith("17.", ping.ServerVersion);
        Assert.Equal(170, ping.CompatibilityLevel);
        Assert.InRange(ping.ServerUtcNow, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddMinutes(5));
    }

    [Fact]
    public async Task GetLatestSchemaVersionsAsync_BdRecreada_IncluyeScriptBaseInicial()
    {
        var result = await db.CreateSystemRepository().GetLatestSchemaVersionsAsync(100, CancellationToken.None); // B3.2: con más de 10 versiones, la 001 quedaba fuera

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value, r => r.Id == "2026-12-06_001_F1-B1.1_base_inicial");
        Assert.Equal("B1.1", row.Block);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task GetLatestSchemaVersionsAsync_TopFueraDeRango_DevuelveErrorDatosInvalidos(int top)
    {
        var result = await db.CreateSystemRepository().GetLatestSchemaVersionsAsync(top, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(BusinessErrorCode.InvalidData, result.Code);
        Assert.Equal(BusinessErrors.DefaultMessage(BusinessErrorCode.InvalidData), result.Message);
        Assert.Contains("@Top", result.Detail);
    }

    [Fact]
    public async Task CheckAsync_BdDisponible_ReportaSaludable()
    {
        var report = await db.CreateHealthService().CheckAsync(CancellationToken.None);

        Assert.True(report.IsHealthy, report.Message);
        Assert.NotNull(report.Ping);
    }

    [Fact]
    public async Task RunAsync_ChecksDeB11_TodosEnOk()
    {
        IDevCheck[] checks =
        [
            new DatabaseConnectionCheck(db.CreateHealthService()),
            new SqlServerVersionCheck(db.CreateHealthService()),
            new SchemaVersionsCheck(db.CreateSystemRepository()),
        ];

        foreach (var check in checks)
        {
            var result = await check.RunAsync(CancellationToken.None);
            Assert.True(result.Status == DevCheckStatus.Ok, $"{check.Name}: {result.Status} · {result.Message}");
            Assert.Equal("B1.1", check.Block);
        }
    }
}
