using AppVentas.Web.Data;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Services;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AppVentas.Tests.Integration;

/// <summary>
/// Acceso a AppVentas_Test para las pruebas de integración (F1/B1.1).
/// La BD se recrea antes de cada ronda con herramientas/recrear-bd.ps1 (decisión B1.1).
/// Cadena: appsettings.Test.json, sobrescribible con la variable APPVENTAS_ConnectionStrings__AppVentas.
/// </summary>
public sealed class TestDatabaseFixture : IAsyncLifetime
{
    public const string ExpectedDatabaseName = "AppVentas_Test";

    public TestDatabaseFixture()
    {
        Configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.Test.json", optional: false)
            .AddEnvironmentVariables(prefix: "APPVENTAS_")
            .Build();

        ConnectionFactory = new SqlConnectionFactory(Configuration);
    }

    public IConfiguration Configuration { get; }
    public ISqlConnectionFactory ConnectionFactory { get; }

    public ISystemRepository CreateSystemRepository() => new SystemRepository(ConnectionFactory);

    public ILogRepository CreateLogRepository() => new LogRepository(ConnectionFactory);

    public IDatabaseHealthService CreateHealthService() =>
        new DatabaseHealthService(CreateSystemRepository(), ConnectionFactory, NullLogger<DatabaseHealthService>.Instance);

    public async Task InitializeAsync()
    {
        try
        {
            await using var connection = await ConnectionFactory.OpenAsync(CancellationToken.None);
        }
        catch (SqlException ex) when (ex.Number == 4060)
        {
            throw new InvalidOperationException(
                $"No existe la BD {ExpectedDatabaseName}. Ejecuta antes: " +
                "powershell -ExecutionPolicy Bypass -File herramientas/recrear-bd.ps1 -Base AppVentas_Test", ex);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabaseFixture>
{
    public const string Name = "Base de datos de pruebas";
}
